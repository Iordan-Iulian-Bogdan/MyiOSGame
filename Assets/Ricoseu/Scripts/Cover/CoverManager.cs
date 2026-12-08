using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace Ricoseu
{
    /// <summary>
    /// Turns the scanned room into a level. Without LiDAR, ARKit sees tabletops but not the
    /// sides of furniture, so each raised horizontal plane is extruded down to the floor as an
    /// invisible (depth-only) box that blocks shots and hides drones behind the real object.
    /// The game also always places a few artificial cover pieces, so even a bare room works.
    /// </summary>
    public class CoverManager : MonoBehaviour
    {
        public ARPlaneManager planeManager;

        [Header("Furniture from planes")]
        [Tooltip("Raised surfaces lower than this above the floor are ignored (rugs, steps).")]
        public float minFurnitureHeight = 0.3f;
        [Tooltip("Raised surfaces higher than this are ignored (shelves, counters at eye level).")]
        public float maxFurnitureHeight = 1.3f;
        public float minFurnitureArea = 0.06f;

        [Header("Artificial cover")]
        public int artificialCount = 3;
        public Vector2 placementDistance = new(1.0f, 3.0f);
        public float placementHalfAngle = 75f;
        public float minSpacing = 1.0f;

        [Header("Walls behind hiding drones")]
        [Tooltip("A detected wall farther than this behind a hiding drone doesn't count.")]
        public float maxBackstopDistance = 2.5f;
        [Tooltip("How far behind the drone's hiding spot a deflector panel is placed.")]
        public float backstopDistance = 0.55f;

        static readonly Vector3[] ArtificialSizes =
        {
            new(0.55f, 0.55f, 0.55f), // crate
            new(1.1f, 0.7f, 0.3f),    // barrier
            new(0.4f, 1.1f, 0.4f),    // pillar
        };

        public bool HasFloor { get; private set; }
        public float FloorY { get; private set; }
        public ARPlane FloorPlane { get; private set; }
        public int PlaneCount { get; private set; }
        public readonly List<CoverPiece> Covers = new();

        BoxCollider floorSlab;
        readonly Dictionary<CoverPiece, DeflectorPanel> deflectors = new();
        readonly Dictionary<TrackableId, CoverPiece> furniture = new();
        readonly HashSet<TrackableId> seen = new();
        readonly List<TrackableId> stale = new();
        float nextSync;

        void Update()
        {
            if (Time.time < nextSync) return;
            nextSync = Time.time + 0.5f;
            SyncWithPlanes();
        }

        void SyncWithPlanes()
        {
            var count = 0;
            ARPlane floor = null;
            foreach (var plane in planeManager.trackables)
            {
                if (plane.subsumedBy != null) continue;
                count++;
                if (plane.alignment == PlaneAlignment.HorizontalUp && (floor == null || plane.center.y < floor.center.y))
                    floor = plane;
            }
            PlaneCount = count;
            if (floor == null) return;

            FloorPlane = floor;
            FloorY = floor.center.y;
            HasFloor = true;
            UpdateFloorSlab();

            seen.Clear();
            foreach (var plane in planeManager.trackables)
            {
                if (plane.subsumedBy != null || plane.alignment != PlaneAlignment.HorizontalUp) continue;
                var height = plane.center.y - FloorY;
                var area = plane.extents.x * plane.extents.y * 4f;
                if (height < minFurnitureHeight || height > maxFurnitureHeight || area < minFurnitureArea) continue;

                seen.Add(plane.trackableId);
                if (!furniture.TryGetValue(plane.trackableId, out var piece))
                {
                    piece = CreatePiece("Cover (furniture)", FxLibrary.Instance.occlusionMaterial, false);
                    furniture.Add(plane.trackableId, piece);
                }
                var c = plane.center;
                piece.floorY = FloorY;
                piece.transform.SetPositionAndRotation(
                    new Vector3(c.x, (FloorY + c.y) * 0.5f, c.z),
                    Quaternion.Euler(0f, plane.transform.eulerAngles.y, 0f));
                piece.transform.localScale = new Vector3(plane.extents.x * 2f, height, plane.extents.y * 2f);
            }

            stale.Clear();
            foreach (var id in furniture.Keys)
                if (!seen.Contains(id)) stale.Add(id);
            foreach (var id in stale)
            {
                if (deflectors.TryGetValue(furniture[id], out var panel))
                {
                    if (panel != null) Destroy(panel.gameObject);
                    deflectors.Remove(furniture[id]);
                }
                Covers.Remove(furniture[id]);
                Destroy(furniture[id].gameObject);
                furniture.Remove(id);
            }
        }

        /// <summary>Tops up artificial cover in front of the player. Safe to call every wave.</summary>
        public void SpawnArtificialCover(Transform player)
        {
            if (!HasFloor) return;
            var existing = 0;
            foreach (var cover in Covers)
                if (cover.artificial) existing++;

            var forward = player.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 1e-4f) forward = Vector3.forward;
            forward.Normalize();

            for (var attempt = 0; attempt < 400 && existing < artificialCount; attempt++)
            {
                var dir = Quaternion.Euler(0f, Random.Range(-placementHalfAngle, placementHalfAngle), 0f) * forward;
                var p = player.position + dir * Random.Range(placementDistance.x, placementDistance.y);
                p.y = FloorY;
                // Early in a scan the floor plane is often a small patch. Prefer points on it, then
                // accept any floor-height point in front of the player that no wall separates us from.
                var strict = attempt < 200;
                if (TooClose(p) || (strict ? !IsOnFloor(p) : BehindWall(player.position, p))) continue;

                var size = ArtificialSizes[existing % ArtificialSizes.Length];
                var facing = player.position - p;
                facing.y = 0f;
                var rotation = Quaternion.LookRotation(facing.sqrMagnitude > 1e-4f ? facing : Vector3.forward);
                var probeCenter = p + Vector3.up * (size.y * 0.5f + 0.05f);
                var probeHalf = new Vector3(size.x * 0.5f + 0.25f, size.y * 0.5f - 0.03f, size.z * 0.5f + 0.25f);
                if (Physics.CheckBox(probeCenter, probeHalf, rotation, RicochetTracer.SurfaceMask, QueryTriggerInteraction.Ignore))
                    continue;

                var piece = CreatePiece("Cover (artificial)", FxLibrary.Instance.coverMaterial, true);
                piece.floorY = FloorY;
                piece.transform.SetPositionAndRotation(p + Vector3.up * (size.y * 0.5f), rotation);
                piece.transform.localScale = size;
                existing++;
            }
        }

        public CoverPiece NearestCover(Vector3 position)
        {
            CoverPiece best = null;
            var bestDistance = float.MaxValue;
            foreach (var cover in Covers)
            {
                var d = (cover.Center - position).sqrMagnitude;
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = cover;
                }
            }
            return best;
        }

        /// <summary>
        /// Surfaces an enemy can bank a shot off: every tracked plane and the faces of every
        /// cover piece, as (point on surface, outward normal).
        /// </summary>
        public void CollectReflectors(List<(Vector3 point, Vector3 normal)> reflectors)
        {
            reflectors.Clear();
            foreach (var plane in planeManager.trackables)
                if (plane.subsumedBy == null) reflectors.Add((plane.center, plane.normal));

            foreach (var cover in Covers)
            {
                var t = cover.transform;
                var half = t.lossyScale * 0.5f;
                var c = cover.Center;
                reflectors.Add((c + t.up * half.y, t.up));
                reflectors.Add((c + t.right * half.x, t.right));
                reflectors.Add((c - t.right * half.x, -t.right));
                reflectors.Add((c + t.forward * half.z, t.forward));
                reflectors.Add((c - t.forward * half.z, -t.forward));
            }

            foreach (var panel in deflectors.Values)
            {
                if (panel == null) continue;
                var t = panel.transform;
                var offset = t.forward * (DeflectorPanel.Thickness * 0.5f);
                reflectors.Add((t.position + offset, t.forward));
                reflectors.Add((t.position - offset, -t.forward));
            }
        }

        CoverPiece CreatePiece(string name, Material material, bool artificial)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube); // keeps its BoxCollider
            go.name = name;
            go.transform.SetParent(transform, false);
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = artificial
                ? UnityEngine.Rendering.ShadowCastingMode.On
                : UnityEngine.Rendering.ShadowCastingMode.Off;
            var piece = go.AddComponent<CoverPiece>();
            piece.artificial = artificial;
            Covers.Add(piece);
            return piece;
        }

        bool IsOnFloor(Vector3 worldPoint)
        {
            var plane = FloorPlane;
            var local = plane.transform.InverseTransformPoint(worldPoint);
            var q = new Vector2(local.x, local.z);
            var boundary = plane.boundary;
            if (boundary.Length < 3)
            {
                var offset = q - plane.centerInPlaneSpace;
                return Mathf.Abs(offset.x) <= plane.extents.x && Mathf.Abs(offset.y) <= plane.extents.y;
            }

            var inside = false;
            for (int i = 0, j = boundary.Length - 1; i < boundary.Length; j = i++)
            {
                var a = boundary[i];
                var b = boundary[j];
                if ((a.y > q.y) != (b.y > q.y) && q.x < (b.x - a.x) * (q.y - a.y) / (b.y - a.y) + a.x)
                    inside = !inside;
            }
            return inside;
        }

        /// <summary>
        /// Makes sure there is a wall behind a hiding drone, so a shot banked off it can reach the
        /// drone from above its cover. Real rooms always have walls; if none was detected in that
        /// direction, a deflector panel stands in for it (Docs/DESIGN_DECISIONS.md).
        /// </summary>
        public void EnsureBackstop(CoverPiece cover, Vector3 hidePoint, Vector3 eye)
        {
            if (cover == null || !HasFloor) return;
            var away = hidePoint - eye;
            away.y = 0f;
            if (away.sqrMagnitude < 1e-4f) return;
            away.Normalize();
            if (HasBackstop(cover, hidePoint, away)) return;

            if (!deflectors.TryGetValue(cover, out var panel) || panel == null)
            {
                panel = CreateDeflector();
                deflectors[cover] = panel;
            }
            var position = hidePoint + away * backstopDistance;
            position.y = FloorY + DeflectorPanel.Height * 0.5f;
            panel.transform.SetPositionAndRotation(position, Quaternion.LookRotation(-away));
        }

        bool HasBackstop(CoverPiece cover, Vector3 hidePoint, Vector3 away)
        {
            foreach (var lift in new[] { 0.3f, 0.7f })
            {
                var origin = new Vector3(hidePoint.x, cover.TopY + lift, hidePoint.z);
                if (!Physics.Raycast(origin, away, out var hit, maxBackstopDistance, RicochetTracer.SurfaceMask,
                        QueryTriggerInteraction.Ignore)) continue;
                if (hit.collider.GetComponentInParent<DeflectorPanel>() != null) return true;
                var plane = hit.collider.GetComponentInParent<ARPlane>();
                if (plane != null && plane.alignment == PlaneAlignment.Vertical) return true;
            }
            return false;
        }

        DeflectorPanel CreateDeflector()
        {
            var lib = FxLibrary.Instance;
            var go = new GameObject("Deflector Panel");
            go.transform.SetParent(transform, false);
            var box = go.AddComponent<BoxCollider>();
            box.size = new Vector3(DeflectorPanel.Width, DeflectorPanel.Height, DeflectorPanel.Thickness);
            var panel = go.AddComponent<DeflectorPanel>();

            var plate = Fx.VisualPrimitive(PrimitiveType.Cube, "Plate", go.transform, lib.deflectorMaterial);
            plate.transform.localScale = box.size;
            plate.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;

            // Thin cyan edges mark it as an AR element, per the art direction.
            foreach (var y in new[] { 0.5f, -0.5f })
            {
                var edge = Fx.VisualPrimitive(PrimitiveType.Cube, "Edge", go.transform, lib.lineMaterial);
                edge.transform.localPosition = new Vector3(0f, y * DeflectorPanel.Height, 0f);
                edge.transform.localScale = new Vector3(DeflectorPanel.Width, 0.015f, DeflectorPanel.Thickness + 0.01f);
                Fx.SetColor(edge.GetComponent<Renderer>(), Fx.BaseColorId, RicoseuColors.Player);
            }
            return panel;
        }

        /// <summary>
        /// The detected floor is a patchwork of small planes early on, but the real floor runs under
        /// the whole room. An invisible slab at floor height makes every floor bounce work.
        /// </summary>
        void UpdateFloorSlab()
        {
            if (floorSlab == null)
            {
                floorSlab = new GameObject("Floor Slab").AddComponent<BoxCollider>();
                floorSlab.transform.SetParent(transform, false);
                floorSlab.size = new Vector3(40f, 0.1f, 40f);
            }
            floorSlab.transform.position = new Vector3(0f, FloorY - 0.05f, 0f);
        }

        bool BehindWall(Vector3 eye, Vector3 floorPoint)
        {
            var knee = floorPoint + Vector3.up * 0.4f;
            foreach (var plane in planeManager.trackables)
            {
                if (plane.subsumedBy != null || plane.alignment != PlaneAlignment.Vertical) continue;
                var n = plane.normal;
                var eyeSide = Vector3.Dot(eye - plane.center, n);
                var pointSide = Vector3.Dot(knee - plane.center, n);
                if (eyeSide * pointSide < 0f || Mathf.Abs(pointSide) < 0.4f) return true;
            }
            return false;
        }

        bool TooClose(Vector3 p)
        {
            foreach (var cover in Covers)
            {
                if (!cover.artificial) continue;
                var d = cover.Center - p;
                d.y = 0f;
                if (d.magnitude < minSpacing) return true;
            }
            return false;
        }
    }
}
