using UnityEngine;

namespace Ricoseu
{
    /// <summary>
    /// Scene-wide holder for the materials runtime-built objects use. Materials are assets
    /// referenced here (not Shader.Find) so their shaders are guaranteed to be in the build.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public class FxLibrary : MonoBehaviour
    {
        public static FxLibrary Instance { get; private set; }

        [Tooltip("Transparent URP Unlit; tinted per-renderer through _BaseColor.")]
        public Material lineMaterial;
        public Material droneBodyMaterial;
        [Tooltip("Emissive URP Lit; recolored per-renderer through _EmissionColor.")]
        public Material droneEyeMaterial;
        public Material coverMaterial;
        [Tooltip("Brushed metal for deflector panels that stand in for undetected walls.")]
        public Material deflectorMaterial;
        [Tooltip("Depth-only material: hides virtual objects behind real furniture.")]
        public Material occlusionMaterial;

        void Awake() => Instance = this;
    }
}
