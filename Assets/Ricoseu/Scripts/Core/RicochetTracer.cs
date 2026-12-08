using System.Collections.Generic;
using UnityEngine;

namespace Ricoseu
{
    public struct TraceResult
    {
        public int validBounces;
        public int totalBounces;
        /// <summary>Bit i set = bounce i hit a shielded surface and does not count.</summary>
        public int voidBounceMask;
        public IShotTarget target;
        public Collider hitCollider;
        public Vector3 endPoint;
        public Vector3 endNormal;
        /// <summary>True when the trace ended on a surface (out of bounces) rather than a target or open air.</summary>
        public bool endedOnSurface;
    }

    /// <summary>
    /// Hitscan ricochet: a ray that reflects off every collider it meets (angle of incidence =
    /// angle of reflection) until it reaches a target, runs out of bounces, or runs out of range.
    /// Player shots, the aim preview and enemy shots all use this, so the preview is exact.
    /// </summary>
    public static class RicochetTracer
    {
        // Ignore Raycast (2), UI (5) and the XR Simulation environment (30) are never surfaces.
        public static readonly int SurfaceMask = ~((1 << 2) | (1 << 5) | (1 << 30));

        static readonly RaycastHit[] Hits = new RaycastHit[32];

        public static TraceResult Trace(Vector3 origin, Vector3 direction, int maxBounces, float maxDistance,
            Collider ignore, List<Vector3> points)
        {
            Physics.SyncTransforms();
            points?.Clear();
            points?.Add(origin);

            var result = new TraceResult();
            var pos = origin;
            var dir = direction.normalized;
            var remaining = maxDistance;

            while (true)
            {
                if (!Nearest(pos, dir, remaining, ignore, out var hit))
                {
                    result.endPoint = pos + dir * remaining;
                    points?.Add(result.endPoint);
                    return result;
                }

                points?.Add(hit.point);
                result.hitCollider = hit.collider;
                result.endPoint = hit.point;
                result.endNormal = hit.normal;

                var target = hit.collider.GetComponentInParent<IShotTarget>();
                if (target != null)
                {
                    result.target = target;
                    return result;
                }

                if (result.totalBounces >= maxBounces)
                {
                    result.endedOnSurface = true;
                    return result;
                }

                var shield = hit.collider.GetComponentInParent<ShieldedSurface>();
                if (shield != null && shield.isActiveAndEnabled)
                    result.voidBounceMask |= 1 << result.totalBounces;
                else
                    result.validBounces++;
                result.totalBounces++;

                remaining -= hit.distance;
                if (remaining <= 0.01f)
                {
                    result.endedOnSurface = true;
                    return result;
                }

                var normal = Vector3.Dot(hit.normal, dir) > 0f ? -hit.normal : hit.normal;
                dir = Vector3.Reflect(dir, normal);
                pos = hit.point + normal * 0.002f;
            }
        }

        static bool Nearest(Vector3 pos, Vector3 dir, float distance, Collider ignore, out RaycastHit nearest)
        {
            var count = Physics.RaycastNonAlloc(pos, dir, Hits, distance, SurfaceMask, QueryTriggerInteraction.Ignore);
            nearest = default;
            var best = float.MaxValue;
            for (var i = 0; i < count; i++)
            {
                if (Hits[i].collider == ignore || Hits[i].distance >= best) continue;
                best = Hits[i].distance;
                nearest = Hits[i];
            }
            return best < float.MaxValue;
        }

        /// <summary>True when nothing but the given colliders lies between the two points.</summary>
        public static bool IsBlocked(Vector3 from, Vector3 to, Collider ignoreA, Collider ignoreB)
        {
            var delta = to - from;
            var count = Physics.RaycastNonAlloc(from, delta.normalized, Hits, delta.magnitude, SurfaceMask,
                QueryTriggerInteraction.Ignore);
            for (var i = 0; i < count; i++)
            {
                var c = Hits[i].collider;
                if (c != ignoreA && c != ignoreB) return true;
            }
            return false;
        }
    }
}
