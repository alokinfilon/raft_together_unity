using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Gameplay.Level
{
    /// <summary>One piece of the river's surroundings, looks only. Either a mesh of its own, or one
    /// model drawn at many places. Past its range from the camera it is not drawn.</summary>
    public sealed class SceneryPiece : MonoBehaviour
    {
        const int Batch = 500;

        /// <summary>Metres from the camera; 0 draws it at any distance.</summary>
        public float range;
        /// <summary>Set for a mesh of its own.</summary>
        public Renderer solid;
        /// <summary>Set, with the places, for a model drawn many times.</summary>
        public Mesh mesh;
        public Material material;
        public Matrix4x4[] places = new Matrix4x4[0];

        Matrix4x4[] _world;
        RenderParams _params;

        public bool Near(Vector3 eye) =>
            range <= 0f || (eye - transform.position).sqrMagnitude < range * range;

        void Start()
        {
            if (mesh == null || places.Length == 0) return;
            _world = new Matrix4x4[places.Length];
            var bounds = new Bounds(transform.position, Vector3.zero);
            for (var index = 0; index < places.Length; index++)
            {
                _world[index] = transform.localToWorldMatrix * places[index];
                bounds.Encapsulate((Vector3)_world[index].GetColumn(3));
            }
            bounds.Expand(20f); // the models stand around their places
            _params = new RenderParams(material)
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
            var eye = Camera.main;
            if (eye == null) return;
            var near = Near(eye.transform.position);
            if (solid != null) solid.enabled = near;
            if (!near || _world == null) return;
            for (var from = 0; from < _world.Length; from += Batch)
                Graphics.RenderMeshInstanced(_params, mesh, 0, _world, Mathf.Min(Batch, _world.Length - from), from);
        }
    }
}
