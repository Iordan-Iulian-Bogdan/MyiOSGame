using UnityEngine;

namespace Ricoseu
{
    /// <summary>A short glowing sphere that grows and fades: impacts, bounces, explosions.</summary>
    public class ImpactFlash : MonoBehaviour
    {
        Renderer sphere;
        Color color;
        float size;
        float duration;
        float age;

        public static void Spawn(Vector3 position, Color color, float size, float duration)
        {
            var flash = new GameObject("Impact Flash").AddComponent<ImpactFlash>();
            flash.transform.position = position;
            flash.color = color;
            flash.size = size;
            flash.duration = duration;
            flash.sphere = Fx.VisualPrimitive(PrimitiveType.Sphere, "Sphere", flash.transform,
                FxLibrary.Instance.lineMaterial).GetComponent<Renderer>();
            flash.Apply(0f);
        }

        void Update()
        {
            age += Time.deltaTime;
            var t = age / duration;
            if (t >= 1f)
            {
                Destroy(gameObject);
                return;
            }
            Apply(t);
        }

        void Apply(float t)
        {
            sphere.transform.localScale = Vector3.one * Mathf.Lerp(size * 0.3f, size, Mathf.Sqrt(t));
            Fx.SetColor(sphere, Fx.BaseColorId, new Color(color.r, color.g, color.b, 1f - t));
        }
    }
}
