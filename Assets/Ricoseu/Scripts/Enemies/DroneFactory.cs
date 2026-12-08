using UnityEngine;

namespace Ricoseu
{
    /// <summary>
    /// Builds a placeholder drone from primitives: a pearlescent body, a ring and one glowing
    /// optic. Swap for a modelled prefab once the art exists.
    /// </summary>
    public static class DroneFactory
    {
        public static Drone Create(CoverPiece cover, float lateralOffset, Transform parent)
        {
            var lib = FxLibrary.Instance;
            var root = new GameObject("Drone");
            root.transform.SetParent(parent, false);
            root.AddComponent<SphereCollider>();
            var drone = root.AddComponent<Drone>();

            var visual = new GameObject("Visual").transform;
            visual.SetParent(root.transform, false);

            var shell = Fx.VisualPrimitive(PrimitiveType.Sphere, "Body", visual, lib.droneBodyMaterial).transform;
            shell.localScale = new Vector3(0.24f, 0.17f, 0.24f);

            var ring = Fx.VisualPrimitive(PrimitiveType.Cylinder, "Ring", visual, lib.droneBodyMaterial).transform;
            ring.localScale = new Vector3(0.34f, 0.008f, 0.34f);

            foreach (var x in new[] { -1f, 1f })
            {
                var fin = Fx.VisualPrimitive(PrimitiveType.Cube, "Fin", visual, lib.droneBodyMaterial).transform;
                fin.localPosition = new Vector3(0.16f * x, 0f, -0.02f);
                fin.localScale = new Vector3(0.07f, 0.02f, 0.12f);
            }

            var eye = Fx.VisualPrimitive(PrimitiveType.Sphere, "Eye", visual, lib.droneEyeMaterial);
            eye.transform.localPosition = new Vector3(0f, 0f, 0.105f);
            eye.transform.localScale = Vector3.one * 0.065f;

            drone.Init(cover, lateralOffset, visual, eye.GetComponent<Renderer>());
            return drone;
        }
    }
}
