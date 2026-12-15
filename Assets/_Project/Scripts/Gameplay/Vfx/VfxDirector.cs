using System.Collections.Generic;
using Game.Core.Run;
using Game.Gameplay.Cameras;
using Game.Gameplay.Contacts;
using Game.Gameplay.Run;
using Game.Gameplay.Vehicle;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Game.Gameplay.Vfx
{
    /// <summary>Looks only: bursts for hits, pickups, checkpoints, blasts and the finish, the
    /// puff behind a pushing rider, the wake, the rings on the water and the camera shake. It
    /// reads the run and writes nothing back, apart from holding a blown-up raft a moment.</summary>
    public sealed class VfxDirector : MonoBehaviour
    {
        const float BlastGoneSeconds = 0.85f;
        const float WakeSpeed = 1.5f;
        const float FlashSeconds = 0.25f;
        const int Ripples = 12;
        const float RippleHeight = 0.08f;
        const float RiderOut = 2.05f;

        sealed class Ripple
        {
            public MeshRenderer Renderer;
            public float Age, Seconds, From, To, Solid;
        }

        /// <summary>Most particles alive at once over all the effects, and most effects.</summary>
        public const int ParticleBudget = 600;
        public const int SystemBudget = 20;
        /// <summary>The room each effect gets: splash, sparkle, checkpoint, confetti, blast, smoke, puff, wake.</summary>
        public static readonly int[] Caps = { 40, 40, 40, 60, 128, 64, 64, 64 };

        /// <summary>Share of each burst that is made: a weak phone gets less, and low memory halves it.</summary>
        public float ParticleScale { get; set; } = 1f;

        /// <summary>Under memory pressure the effects thin out for the rest of the run.</summary>
        public void Lighten() => ParticleScale = Mathf.Min(ParticleScale, 0.5f);

        RunScope _run;
        Transform _visual;
        ParticleSystem _splash, _sparkle, _ring, _confetti, _blast, _smoke, _puff, _wake;
        readonly List<Ripple> _ripples = new List<Ripple>();
        MaterialPropertyBlock _block;
        Material _particles, _rippleMaterial;
        int _nextRipple;
        float _flashLeft, _goneLeft, _raftWait, _riderWait, _riderWas, _puffDue, _wakeDue;

        /// <summary>The materials may be empty, as in a test; the effects then use the engine's default.</summary>
        public void Construct(RunScope run, FollowCamera follow, Material particles = null, Material ripple = null)
        {
            _run = run;
            _rippleMaterial = ripple;
            _visual = run.Motor.transform.Find("Visual");
            _particles = particles;
            _block = new MaterialPropertyBlock();
            _splash = System("splash", -14f, 0);
            _sparkle = System("sparkle", -4f, 1);
            _ring = System("checkpoint", -5f, 2);
            _confetti = System("confetti", -9.8f, 3);
            _blast = System("blast", -10f, 4);
            _smoke = System("smoke", 1.5f, 5);
            _puff = System("puff", 1.8f, 6);
            _wake = System("wake", -2f, 7);
            BuildRipples();

            run.Bag.Add(run.Events.HazardHit.Subscribe(hit =>
            {
                if (follow != null) follow.AddShake(0.5f, 0.35f);
                var here = run.Motor.Position;
                if (run.Entity(hit.EntityId) is HazardZone zone && zone.Definition.Blasts)
                {
                    run.Ticker.HoldTicks = RunComposer.BlastHoldTicks;
                    Burst(_blast, 90, here + Vector3.up * 0.8f, 130f, 6f, 15f, 0.7f, 0.7f, 2f, new Color(1f, 0.62f, 0.08f));
                    Burst(_smoke, 24, here + Vector3.up * 0.8f, 90f, 1.5f, 5f, 1f, 1.5f, 3.2f, new Color(0.3f, 0.28f, 0.28f, 0.9f));
                    Vanish(BlastGoneSeconds);
                    return;
                }
                Burst(_splash, 16, here + Vector3.up * 0.4f, 65f, 4.5f, 8f, 0.55f, 1f, 1f, new Color(1f, 0.45f, 0.2f, 0.95f));
                _flashLeft = FlashSeconds;
            }));
            run.Bag.Add(run.Events.PickupCollected.Subscribe(_ =>
                Burst(_sparkle, 14, run.Motor.Position + Vector3.up, 55f, 3.5f, 6.5f, 0.5f, 0.7f, 1f, new Color(0.35f, 1f, 0.55f, 0.95f))));
            run.Bag.Add(run.Events.CheckpointReached.Subscribe(_ =>
                Burst(_ring, 18, run.Motor.Position + Vector3.up * 0.6f, 75f, 4f, 7.5f, 0.65f, 1f, 1f, new Color(0.4f, 0.9f, 1f, 0.95f))));
            run.Bag.Add(run.Events.PhaseChanged.Subscribe(change =>
            {
                if (change.To == RunPhase.Won)
                    Burst(_confetti, 28, run.Motor.Position + Vector3.up, 80f, 6f, 11f, 1.1f, 1f, 1f, new Color(1f, 0.85f, 0.25f));
            }));
        }

        ParticleSystem System(string called, float gravity, int cap)
        {
            var made = new GameObject(called).AddComponent<ParticleSystem>();
            made.transform.SetParent(transform, false);
            made.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = made.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = Caps[cap];
            main.playOnAwake = false;
            var emission = made.emission;
            emission.enabled = false;
            var shape = made.shape;
            shape.enabled = false;
            var force = made.forceOverLifetime;
            force.enabled = true;
            force.space = ParticleSystemSimulationSpace.World;
            force.y = gravity;
            made.GetComponent<ParticleSystemRenderer>().sharedMaterial = _particles;
            made.Play();
            return made;
        }

        void Burst(ParticleSystem into, int amount, Vector3 at, float spread, float slow, float fast,
            float lifetime, float smallest, float largest, Color colour, Vector3? direction = null)
        {
            var way = Quaternion.FromToRotation(Vector3.up, direction ?? Vector3.up);
            var count = amount <= 0 ? 0 : Mathf.Max(1, Mathf.RoundToInt(amount * ParticleScale));
            for (var index = 0; index < count; index++)
            {
                var tilt = Random.Range(0f, spread);
                var turn = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Quaternion.Euler(tilt, 0f, 0f);
                into.Emit(new ParticleSystem.EmitParams
                {
                    position = at,
                    velocity = way * turn * Vector3.up * Random.Range(slow, fast),
                    startLifetime = lifetime,
                    startSize = 0.36f * Random.Range(smallest, largest),
                    startColor = colour,
                }, 1);
            }
        }

        /// <summary>The raft is not there to be seen for this long.</summary>
        void Vanish(float seconds)
        {
            _goneLeft = seconds;
            if (_visual != null) _visual.gameObject.SetActive(false);
        }

        void Update()
        {
            if (_run == null || _run.IsDisposed || _run.Motor == null) return;
            var delta = Time.deltaTime;
            if (_goneLeft > 0f)
            {
                _goneLeft -= delta;
                if (_goneLeft <= 0f && _visual != null) _visual.gameObject.SetActive(true);
            }
            var motor = _run.Motor;
            var at = motor.transform.position;
            var velocity = motor.Velocity;
            velocity.y = 0f;
            // the puff comes out behind the rider, on whichever side that is
            var angle = motor.RiderAngle;
            var side = motor.transform.rotation * new Vector3(Mathf.Sin(angle), 0f, -Mathf.Cos(angle));
            if (_run.Phase == RunPhase.Active && motor.GrantedThrust && _goneLeft <= 0f)
                Stream(_puff, ref _puffDue, 14f / 0.45f, delta, at + side * 2.4f + Vector3.up * 0.35f,
                    side + Vector3.up * 0.2f, 28f, 3.5f, 6f, 0.45f, 0.44f, new Color(0.55f, 0.95f, 0.35f, 0.85f));
            if (velocity.magnitude > WakeSpeed)
            {
                var behind = -velocity.normalized;
                Stream(_wake, ref _wakeDue, 16f / 0.55f, delta, at + behind * 1.85f + Vector3.up * 0.05f,
                    behind + Vector3.up * 0.15f, 45f, 1.5f, 3f, 0.55f, 0.44f, new Color(0.85f, 0.95f, 1f, 0.7f));
            }
            if (_flashLeft > 0f && _visual != null)
            {
                _flashLeft = Mathf.Max(0f, _flashLeft - delta);
                var pulse = 1f + 0.12f * Mathf.Sin(_flashLeft / FlashSeconds * Mathf.PI * 4f);
                _visual.localScale = _flashLeft <= 0f ? Vector3.one : new Vector3(pulse, 1f / pulse, pulse);
            }
            Rings(motor, at, side, velocity.magnitude > WakeSpeed, delta);
        }

        void Stream(ParticleSystem into, ref float due, float perSecond, float delta, Vector3 at,
            Vector3 direction, float spread, float slow, float fast, float lifetime, float size, Color colour)
        {
            due += delta * perSecond;
            var amount = (int)due;
            due -= amount;
            Burst(into, amount, at, spread, slow, fast, lifetime, size / 0.36f, size / 0.36f, colour, direction.normalized);
        }

        void BuildRipples()
        {
            var mesh = RingMesh();
            var material = _rippleMaterial;
            for (var index = 0; index < Ripples; index++)
            {
                var node = new GameObject("ripple");
                node.transform.SetParent(transform, false);
                node.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = node.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.enabled = false;
                _ripples.Add(new Ripple { Renderer = renderer });
            }
        }

        /// <summary>A soft white ring of radius one: clear inside and out, solid between.</summary>
        static Mesh RingMesh()
        {
            const int steps = 24;
            var radii = new[] { 0.72f, 0.9f, 1f };
            var points = new List<Vector3>();
            var colours = new List<Color>();
            var indices = new List<int>();
            for (var step = 0; step < steps; step++)
                for (var ring = 0; ring < 3; ring++)
                {
                    var turn = Mathf.PI * 2f * step / steps;
                    points.Add(new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn)) * radii[ring]);
                    colours.Add(new Color(1f, 1f, 1f, ring == 1 ? 1f : 0f));
                }
            for (var step = 0; step < steps; step++)
                for (var band = 0; band < 2; band++)
                {
                    int a = step * 3 + band, b = (step + 1) % steps * 3 + band;
                    indices.AddRange(new[] { a, a + 1, b + 1, a, b + 1, b });
                }
            var mesh = new Mesh { name = "ripple" };
            mesh.SetVertices(points);
            mesh.SetColors(colours);
            mesh.SetTriangles(indices, 0);
            return mesh;
        }

        void Spread(Vector3 at, float seconds, float from, float to, float solid)
        {
            var one = _ripples[_nextRipple];
            _nextRipple = (_nextRipple + 1) % Ripples;
            one.Age = 0f;
            one.Seconds = seconds;
            one.From = from;
            one.To = to;
            one.Solid = solid;
            one.Renderer.transform.position = new Vector3(at.x, RippleHeight, at.z);
            one.Renderer.transform.localScale = new Vector3(from, 1f, from);
            one.Renderer.enabled = true;
        }

        /// <summary>A lazy ring now and then round a still raft, quicker and bigger ones as it
        /// moves, and small ones wherever the rider is paddling.</summary>
        void Rings(RaftMotor motor, Vector3 at, Vector3 side, bool moving, float delta)
        {
            foreach (var one in _ripples)
            {
                if (!one.Renderer.enabled) continue;
                one.Age += delta;
                var done = one.Age / one.Seconds;
                if (done >= 1f)
                {
                    one.Renderer.enabled = false;
                    continue;
                }
                var radius = Mathf.Lerp(one.From, one.To, 1f - (1f - done) * (1f - done));
                one.Renderer.transform.localScale = new Vector3(radius, 1f, radius);
                _block.SetFloat("_Solid", one.Solid * (1f - done));
                one.Renderer.SetPropertyBlock(_block);
            }
            if (_goneLeft > 0f) return;
            _raftWait -= delta;
            if (_raftWait <= 0f)
            {
                _raftWait = moving ? 0.28f : 1.1f;
                if (moving) Spread(at, 1.4f, 1.9f, 4.2f, 0.45f);
                else Spread(at, 2.2f, 2f, 3.4f, 0.3f);
            }
            var paddling = Mathf.Abs(Mathf.DeltaAngle(_riderWas * Mathf.Rad2Deg, motor.RiderAngle * Mathf.Rad2Deg))
                * Mathf.Deg2Rad > 0.3f * delta;
            _riderWas = motor.RiderAngle;
            _riderWait -= delta;
            if (_riderWait <= 0f)
            {
                _riderWait = paddling ? 0.16f : 0.8f;
                Spread(at + side * RiderOut, 0.9f, 0.35f, paddling ? 1.5f : 1f, paddling ? 0.6f : 0.35f);
            }
        }
    }
}
