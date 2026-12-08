using UnityEngine;

namespace Ricoseu
{
    /// <summary>Small helpers shared by runtime-built visuals.</summary>
    public static class Fx
    {
        public static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        public static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        static MaterialPropertyBlock block;

        public static void SetColor(Renderer renderer, int propertyId, Color color)
        {
            block ??= new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block);
            block.SetColor(propertyId, color);
            renderer.SetPropertyBlock(block);
        }

        /// <summary>A primitive mesh with no collider, so it never takes part in ricochet traces.</summary>
        public static GameObject VisualPrimitive(PrimitiveType type, string name, Transform parent, Material material)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.layer = 2; // Ignore Raycast until the collider is gone at end of frame
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        public static LineRenderer NewLine(string name, Transform parent, float width)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.widthMultiplier = width;
            line.numCapVertices = 2;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.sharedMaterial = FxLibrary.Instance.lineMaterial;
            line.positionCount = 0;
            return line;
        }
    }
}
