using System;
using System.Collections.Generic;
using Game.Core.Common;
using Game.Core.Intent;
using Game.Core.Run;
using Game.Gameplay.Contacts;
using UnityEngine;

namespace Game.Gameplay.Vehicle
{
    /// <summary>Turns gated intent into forces. Steer moves a rider round the tube; thrust pushes
    /// the raft directly away from that rider. The raft itself never turns. It takes one intent
    /// for each rider, so four riders need no new motor. The run ticker calls Apply once per
    /// tick, before the physics step. Until Construct is called it does nothing.</summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class RaftMotor : MonoBehaviour
    {
        /// <summary>How fast a rider goes round the tube at full steer, in radians a second.</summary>
        public const float RiderSpeed = 4.8f;
        /// <summary>How quickly a turn dies away: the share lost each second is about this.</summary>
        public const float SpinDrag = 1.2f;

        /// <summary>Used when no level gives its own; leaving the bounds is a fault.</summary>
        public static readonly Bounds DefaultBounds = new Bounds(new Vector3(0f, 0f, 85f), new Vector3(40f, 4f, 230f));

        /// <summary>Whether thrust was applied this tick. Effects read this, not the touch.</summary>
        public bool GrantedThrust { get; private set; }
        /// <summary>The steer of the player's own rider in the last step, -1 to 1.</summary>
        public float AppliedSteer { get; private set; }
        /// <summary>How much of the first rider's push each other rider gives. 1 unless the run says less.</summary>
        public float CrewShare { get; set; } = 1f;
        /// <summary>How fast the raft is turning after a hit, radians a second, and how far it has
        /// turned. The body never turns: the tube is drawn turned and riders are carried round.</summary>
        public float Spin { get; private set; }
        public float SpinAngle { get; private set; }

        /// <summary>Where the first rider is round the tube: 0 is the back, a quarter turn the right.</summary>
        public float RiderAngle => AngleOf(0);
        public int RiderCount => _riders.Length;
        public Vector3 Velocity => _body != null ? _body.linearVelocity : Vector3.zero;
        public bool IsConstructed => _definition != null;
        public Vector3 Position => _body != null ? _body.position : transform.position;
        /// <summary>Which way is down the course for the raft. Only a teleport turns it.</summary>
        public Vector3 Forward => (_body != null ? _body.rotation : transform.rotation) * Vector3.forward;

        Rigidbody _body;
        RaftDefinition _definition;
        ILog _log;
        IContactSink _contacts;
        Bounds _bounds;
        Vector3 _startPosition;
        float _startYaw;
        float[] _startAngles = { 0f };
        float[] _riders = { 0f };
        /// <summary>What the velocity was going into the physics step, so a hit can be measured after it.</summary>
        Vector3 _before;

        public void Construct(RaftDefinition definition, Vector3 start, ILog log, IContactSink contacts = null,
            Bounds? bounds = null, float[] riderAngles = null, float yaw = 0f)
        {
            if (definition == null || !(definition.Mass > 0f) || !(definition.MaxSpeed > 0f))
                throw new ArgumentException("The raft definition is missing or has no mass or speed.");
            _definition = definition;
            _log = log;
            _contacts = contacts;
            _bounds = bounds ?? DefaultBounds;
            _startPosition = start;
            _startYaw = yaw;
            _startAngles = riderAngles != null && riderAngles.Length > 0 ? (float[])riderAngles.Clone() : new[] { 0f };
            _body = GetComponent<Rigidbody>();
            _body.mass = definition.Mass;
            _body.useGravity = false;
            _body.linearDamping = 0f;
            _body.angularDamping = 0f;
            _body.constraints = RigidbodyConstraints.FreezePositionY | RigidbodyConstraints.FreezeRotation;
            _body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            _body.interpolation = RigidbodyInterpolation.Interpolate;
            _body.sleepThreshold = 0f;
            Respawn();
        }

        public float AngleOf(int rider) => _riders[rider];
        public void SetRiderAngle(int rider, float angle) => _riders[rider] = Wrap(angle);

        public void Apply(RaftIntent intent, float deltaSeconds) => Apply(new[] { intent }, deltaSeconds);

        public void Apply(IReadOnlyList<RaftIntent> intents, float deltaSeconds)
        {
            if (_definition == null) return;
            var position = _body.position;
            var velocity = _body.linearVelocity;
            if (!(Finite(position) && Finite(velocity) && _bounds.Contains(position)))
            {
                // made safe at once; what leaving the world costs is the referee's business
                _log?.Failure(LogCategory.Physics, "raft", "left the world, returned to the start");
                Respawn();
                _contacts?.Report(new ContactReport(ContactKind.OutOfBounds));
                return;
            }
            // a push from anywhere else is held to the cap too
            velocity = Vector3.ClampMagnitude(velocity, _definition.MaxSpeed);
            _body.linearVelocity = velocity;

            SpinAngle = Wrap(SpinAngle + Spin * deltaSeconds);
            var pushed = Vector3.zero;
            GrantedThrust = false;
            AppliedSteer = intents.Count > 0 ? intents[0].Steer : 0f;
            for (var index = 0; index < _riders.Length; index++)
            {
                var intent = index < intents.Count ? intents[index] : default;
                _riders[index] = Wrap(_riders[index] + Spin * deltaSeconds + intent.Steer * RiderSpeed * deltaSeconds);
                if (!intent.Thrust) continue;
                GrantedThrust = true;
                pushed += PushDirection(index) * (_definition.ThrustForce * (index == 0 ? 1f : CrewShare));
            }
            Spin *= Mathf.Exp(-SpinDrag * deltaSeconds);

            // the same in every direction, since the raft is pushed every way
            var force = pushed - velocity * (GrantedThrust ? _definition.Drag : _definition.CoastDrag);
            // trimmed so that this step cannot carry the raft past the cap
            var next = velocity + force / _definition.Mass * deltaSeconds;
            if (next.magnitude > _definition.MaxSpeed)
                force = (Vector3.ClampMagnitude(next, _definition.MaxSpeed) - velocity) * (_definition.Mass / deltaSeconds);
            _body.AddForce(force, ForceMode.Force);
            _before = velocity + force / _definition.Mass * deltaSeconds;
        }

        /// <summary>Away from a rider, flat on the water.</summary>
        public Vector3 PushDirection(int rider = 0)
        {
            var angle = _riders[rider];
            var turn = _body != null ? _body.rotation : transform.rotation;
            return turn * new Vector3(-Mathf.Sin(angle), 0f, Mathf.Cos(angle));
        }

        public void ApplyBurst()
        {
            if (_definition == null) return;
            _body.linearVelocity = Vector3.ClampMagnitude(
                _body.linearVelocity + PushDirection() * (_definition.MaxSpeed * 0.5f), _definition.MaxSpeed);
        }

        /// <summary>Back to where it was constructed.</summary>
        public void Respawn() => Teleport(_startPosition, Vector3.zero, _startAngles, _startYaw);

        /// <summary>Places the raft. For the start and for recovery, never for ordinary movement.</summary>
        public void Teleport(Vector3 position, Vector3 velocity = default, float[] riderAngles = null, float yaw = 0f)
        {
            var rotation = Quaternion.Euler(0f, yaw, 0f);
            transform.SetPositionAndRotation(position, rotation);
            _body.position = position;
            _body.rotation = rotation;
            _body.linearVelocity = velocity;
            _body.angularVelocity = Vector3.zero;
            GrantedThrust = false;
            var from = riderAngles ?? _startAngles;
            _riders = (float[])from.Clone();
            Spin = 0f;
            SpinAngle = 0f;
            _before = velocity;
        }

        public void Stop()
        {
            if (_body != null) _body.linearVelocity = Vector3.zero;
            _before = Vector3.zero;
        }

        void OnTriggerEnter(Collider other)
        {
            if (_definition == null) return;
            var zone = other.GetComponentInParent<ContactZone>();
            if (zone != null && zone.EntityId != 0) _contacts?.Report(zone.MakeReport());
        }

        void OnCollisionEnter(Collision collision) => Hit(collision);
        void OnCollisionStay(Collision collision) => Hit(collision);

        void Hit(Collision collision)
        {
            if (_definition == null) return;
            for (var index = 0; index < collision.contactCount; index++)
            {
                var outward = collision.GetContact(index).normal; // towards the raft
                outward.y = 0f;
                if (outward.sqrMagnitude <= 0.01f) continue;
                var spin = Spin;
                _body.linearVelocity = RaftBounce.Resolve(outward.normalized, _body.linearVelocity, ref _before, ref spin);
                Spin = spin;
            }
        }

        static float Wrap(float angle) => Mathf.Repeat(angle + Mathf.PI, Mathf.PI * 2f) - Mathf.PI;

        static bool Finite(Vector3 v) => float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z);
    }
}
