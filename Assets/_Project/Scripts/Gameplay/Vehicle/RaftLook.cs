using Game.Gameplay.Content;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Game.Gameplay.Vehicle
{
    /// <summary>How one raft is dressed for a run: the colour of the tube, of the player's rider and
    /// of a hat. Looks only: nothing here can change how the raft moves.</summary>
    public readonly struct RaftLook
    {
        public static readonly RaftLook Plain = new RaftLook(Color.white, Color.white, HatKind.None, Color.white);

        public readonly Color Tube, Fur, HatColour;
        public readonly HatKind Hat;

        public RaftLook(Color tube, Color fur, HatKind hat, Color hatColour)
        {
            Tube = tube;
            Fur = fur;
            Hat = hat;
            HatColour = hatColour;
        }

        /// <summary>The look made of what is worn; a missing piece is the plain one.</summary>
        public static RaftLook Of(CosmeticDefinition tube, CosmeticDefinition fur, CosmeticDefinition hat) =>
            new RaftLook(tube != null ? tube.tint : Color.white, fur != null ? fur.tint : Color.white,
                hat != null ? hat.hat : HatKind.None, hat != null ? hat.hatColour : Color.white);
    }

    /// <summary>Puts a look on a raft and dresses its crew. Colours go in a property block, so the
    /// shared materials are never changed.</summary>
    public static class RaftDresser
    {
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
        /// <summary>The crew mates' fur, one each, so they can be told apart.</summary>
        static readonly Color[] CrewFur =
        {
            new Color(0.78f, 0.88f, 1f), new Color(1f, 0.82f, 0.74f), new Color(0.82f, 1f, 0.8f),
        };

        public const string HatName = "Hat";

        public static void Apply(RaftMotor motor, RaftLook look)
        {
            var bob = motor.GetComponentInChildren<RaftBob>(true);
            if (bob != null && bob.tube != null) Tint(bob.tube, look.Tube);
            foreach (var rider in motor.GetComponentsInChildren<RiderMotion>(true))
            {
                Tint(rider.transform, rider.riderIndex == 0 ? look.Fur : CrewFur[Mathf.Clamp(rider.riderIndex - 1, 0, 2)]);
                if (rider.riderIndex == 0) Hat(rider.transform, look);
            }
        }

        static void Tint(Transform under, Color colour)
        {
            var block = new MaterialPropertyBlock();
            foreach (var renderer in under.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer.name == HatName || renderer.transform.parent != null && renderer.transform.parent.name == HatName) continue;
                renderer.GetPropertyBlock(block);
                block.SetColor(BaseColor, colour);
                renderer.SetPropertyBlock(block);
            }
        }

        static void Hat(Transform rider, RaftLook look)
        {
            var old = rider.Find(HatName);
            if (old != null) Object.Destroy(old.gameObject);
            if (look.Hat == HatKind.None) return;
            // sits on the top of the rider, wherever the model puts it
            var bounds = new Bounds();
            Material material = null;
            var first = true;
            foreach (var renderer in rider.GetComponentsInChildren<Renderer>())
            {
                if (first) { bounds = renderer.bounds; material = renderer.sharedMaterial; first = false; }
                else bounds.Encapsulate(renderer.bounds);
            }
            if (first) return;
            var hat = new GameObject(HatName).transform;
            hat.SetParent(rider, false);
            hat.position = new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);
            hat.rotation = rider.rotation;
            var width = Mathf.Max(0.3f, Mathf.Min(bounds.size.x, bounds.size.z) * 0.6f);
            Build(hat, look.Hat, width, look.HatColour, material);
        }

        static void Build(Transform hat, HatKind kind, float width, Color colour, Material model)
        {
            var paint = new MaterialPropertyBlock();
            paint.SetColor(BaseColor, colour);
            paint.SetTexture(BaseMap, Texture2D.whiteTexture); // plain, not the rider's picture
            switch (kind)
            {
                case HatKind.Cap:
                    Part(hat, PrimitiveType.Sphere, new Vector3(0f, 0f, 0f), new Vector3(width, width * 0.7f, width), colour, model, paint);
                    Part(hat, PrimitiveType.Cylinder, new Vector3(0f, -0.02f * width, width * 0.5f), new Vector3(width * 0.7f, width * 0.03f, width * 0.5f), colour, model, paint);
                    break;
                case HatKind.Cone:
                    Cone(hat, width * 0.9f, width * 1.4f, colour, model, paint);
                    break;
                case HatKind.TopHat:
                    Part(hat, PrimitiveType.Cylinder, new Vector3(0f, width * 0.4f, 0f), new Vector3(width * 0.7f, width * 0.4f, width * 0.7f), colour, model, paint);
                    Part(hat, PrimitiveType.Cylinder, new Vector3(0f, 0f, 0f), new Vector3(width * 1.2f, width * 0.03f, width * 1.2f), colour, model, paint);
                    break;
                case HatKind.Crown:
                    Part(hat, PrimitiveType.Cylinder, new Vector3(0f, width * 0.18f, 0f), new Vector3(width * 0.8f, width * 0.18f, width * 0.8f), colour, model, paint);
                    for (var point = 0; point < 5; point++)
                    {
                        var turn = point * Mathf.PI * 2f / 5f;
                        Part(hat, PrimitiveType.Sphere, new Vector3(Mathf.Sin(turn) * width * 0.36f, width * 0.42f, Mathf.Cos(turn) * width * 0.36f),
                            Vector3.one * width * 0.14f, colour, model, paint);
                    }
                    break;
            }
        }

        static void Part(Transform parent, PrimitiveType shape, Vector3 at, Vector3 size, Color colour, Material model, MaterialPropertyBlock paint)
        {
            var part = GameObject.CreatePrimitive(shape);
            Object.Destroy(part.GetComponent<Collider>());
            part.name = HatName + shape;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = at;
            part.transform.localScale = size;
            Finish(part.GetComponent<Renderer>(), model, paint);
        }

        static void Cone(Transform parent, float radius, float height, Color colour, Material model, MaterialPropertyBlock paint)
        {
            const int Sides = 16;
            var vertices = new Vector3[Sides + 2];
            var triangles = new int[Sides * 6];
            for (var side = 0; side < Sides; side++)
            {
                var turn = side * Mathf.PI * 2f / Sides;
                vertices[side] = new Vector3(Mathf.Sin(turn) * radius * 0.5f, 0f, Mathf.Cos(turn) * radius * 0.5f);
            }
            vertices[Sides] = new Vector3(0f, height, 0f);
            vertices[Sides + 1] = Vector3.zero;
            for (var side = 0; side < Sides; side++)
            {
                var next = (side + 1) % Sides;
                triangles[side * 6] = side; triangles[side * 6 + 1] = Sides; triangles[side * 6 + 2] = next;
                triangles[side * 6 + 3] = next; triangles[side * 6 + 4] = Sides + 1; triangles[side * 6 + 5] = side;
            }
            var mesh = new Mesh { name = "HatCone", vertices = vertices, triangles = triangles };
            mesh.RecalculateBounds();
            var part = new GameObject(HatName + "Cone");
            part.transform.SetParent(parent, false);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            Finish(part.AddComponent<MeshRenderer>(), model, paint);
        }

        static void Finish(Renderer renderer, Material model, MaterialPropertyBlock paint)
        {
            // the rider's own material, so the shader is one the build already holds
            if (model != null) renderer.sharedMaterial = model;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.SetPropertyBlock(paint);
        }
    }
}
