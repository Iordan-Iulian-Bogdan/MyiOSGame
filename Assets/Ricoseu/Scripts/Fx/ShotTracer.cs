using System.Collections.Generic;
using UnityEngine;

namespace Ricoseu
{
    /// <summary>A fired shot's path: drawn once, then fades out. Bounce points flash amber.</summary>
    public class ShotTracer : MonoBehaviour
    {
        LineRenderer line;
        Color color;
        float duration;
        float age;

        public static void Spawn(IReadOnlyList<Vector3> points, Vector3 visualStart, Color color, int voidBounceMask)
        {
            if (points.Count < 2) return;
            var tracer = new GameObject("Shot Tracer").AddComponent<ShotTracer>();
            tracer.color = color;
            tracer.duration = 0.35f;
            tracer.line = Fx.NewLine("Line", tracer.transform, 0.012f);
            tracer.line.positionCount = points.Count;
            for (var i = 0; i < points.Count; i++) tracer.line.SetPosition(i, points[i]);
            tracer.line.SetPosition(0, visualStart);
            Fx.SetColor(tracer.line, Fx.BaseColorId, color);

            // Interior points are bounces; a void (shielded) bounce flashes grey instead of amber.
            for (var i = 1; i < points.Count - 1; i++)
            {
                var isVoid = (voidBounceMask & (1 << (i - 1))) != 0;
                ImpactFlash.Spawn(points[i], isVoid ? RicoseuColors.Deflect : RicoseuColors.Ricochet, 0.08f, 0.3f);
            }
        }

        void Update()
        {
            age += Time.deltaTime;
            var alpha = 1f - age / duration;
            if (alpha <= 0f)
            {
                Destroy(gameObject);
                return;
            }
            Fx.SetColor(line, Fx.BaseColorId, new Color(color.r, color.g, color.b, alpha));
        }
    }
}
