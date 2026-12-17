using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Serialization;

namespace Game.Gameplay.Level
{
    /// <summary>One piece of the river's surroundings, looks only. Either a mesh of its own, or one
    /// model drawn at many places. Past its range from the camera it is not drawn.</summary>
    public sealed class SceneryPiece : MonoBehaviour
    {
        const int Batch = 500;

        [SerializeField, FormerlySerializedAs("range")] float _range;
        [SerializeField, FormerlySerializedAs("solid")] Renderer _solid;
        [SerializeField, FormerlySerializedAs("mesh")] Mesh _mesh;
        [SerializeField, FormerlySerializedAs("material")] Material _material;
        [SerializeField, FormerlySerializedAs("places")] Matrix4x4[] _places = new Matrix4x4[0];
        [SerializeField] int _submesh;
        [SerializeField] float _phase;

        /// <summary>Metres from the camera; 0 draws it at any distance.</summary>
        public float Range => _range;
        /// <summary>Set for a mesh of its own.</summary>
        public Renderer Solid => _solid;
        /// <summary>Set, with the places, for a model drawn many times.</summary>
        public Mesh Mesh => _mesh;
        public Material Material => _material;
        public IReadOnlyList<Matrix4x4> Places => _places;
        /// <summary>Which part of the mesh is drawn; 0 for every piece made before models with several parts.</summary>
        public int Submesh => _submesh;

        /// <summary>For the importer: a mesh of its own, or a model drawn at many places.</summary>
        public void Define(float range, Renderer solid, Mesh mesh, Material material, Matrix4x4[] places)
        {
            _range = range;
            _solid = solid;
            _mesh = mesh;
            _material = material;
            _places = places ?? new Matrix4x4[0];
        }

        /// <summary>The same, drawing one part of a model that has several. The phase (0 to 1) moves where thinning starts, so
        /// that small groups lose about the share asked and not all of them.</summary>
        public void Define(float range, Mesh mesh, int submesh, Material material, Matrix4x4[] places, float phase = 0f)
        {
            Define(range, null, mesh, material, places);
            _submesh = submesh;
            _phase = Mathf.Repeat(phase, 1f);
        }

        Transform _eye;
        Matrix4x4[] _world;
        RenderParams _params;

        /// <summary>What the distance is measured from, given by whoever builds the run.</summary>
        public void Watch(Transform eye, float density = 1f)
        {
            _eye = eye;
            _density = Mathf.Clamp01(density);
            _world = null; // Start may have run already; rebuild with the share
            Build();
        }

        float _density = 1f;

        public bool Near(Vector3 eye) =>
            _range <= 0f || (eye - transform.position).sqrMagnitude < _range * _range;

        void Start()
        {
            if (_world == null) Build();
        }

        void Build()
        {
            if (_mesh == null || _places.Length == 0) return;
            var kept = new List<Matrix4x4>(_places.Length);
            for (var index = 0; index < _places.Length; index++)
                if (Mathf.FloorToInt((index + 1) * _density + _phase) > Mathf.FloorToInt(index * _density + _phase))
                    kept.Add(transform.localToWorldMatrix * _places[index]);
            if (kept.Count == 0) return;
            _world = kept.ToArray();
            var bounds = new Bounds(transform.position, Vector3.zero);
            foreach (var one in _world) bounds.Encapsulate((Vector3)one.GetColumn(3));
            bounds.Expand(20f); // the models stand around their places
            _params = new RenderParams(_material)
            {
                worldBounds = bounds,
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false,
                lightProbeUsage = LightProbeUsage.Off,
                reflectionProbeUsage = ReflectionProbeUsage.Off,
                layer = gameObject.layer,
            };
        }

        void LateUpdate()
        {
            if (_eye == null) return;
            var near = Near(_eye.position);
            if (_solid != null) _solid.enabled = near;
            if (!near || _world == null) return;
            for (var from = 0; from < _world.Length; from += Batch)
                Graphics.RenderMeshInstanced(_params, _mesh, _submesh, _world, Mathf.Min(Batch, _world.Length - from), from);
        }
    }
}
