using UnityEngine;

namespace Ricoseu
{
    /// <summary>
    /// A box drones hide behind: either artificial (a crate, barrier or pillar the game adds)
    /// or real furniture (a detected tabletop extruded down to the floor). Either way it blocks
    /// direct shots and is a valid bounce surface.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public class CoverPiece : MonoBehaviour
    {
        public bool artificial;
        public float floorY;

        BoxCollider box;

        public BoxCollider Box => box != null ? box : box = GetComponent<BoxCollider>();
        public Vector3 Center => Box.bounds.center;
        public float TopY => Box.bounds.max.y;
        public float Height => TopY - floorY;

        /// <summary>A point tucked behind the cover, on the side away from the player.</summary>
        public Vector3 GetHidePoint(Vector3 eye, float droneRadius, float lateralOffset)
        {
            var center = Center;
            var away = center - eye;
            away.y = 0f;
            if (away.sqrMagnitude < 1e-4f) away = transform.forward;
            away.Normalize();

            // Distance from the box centre to its side along 'away', in the box's own frame.
            var half = Vector3.Scale(Box.size, transform.lossyScale) * 0.5f;
            var local = transform.InverseTransformDirection(away);
            var tx = Mathf.Abs(local.x) > 1e-4f ? half.x / Mathf.Abs(local.x) : float.MaxValue;
            var tz = Mathf.Abs(local.z) > 1e-4f ? half.z / Mathf.Abs(local.z) : float.MaxValue;
            var toSide = Mathf.Min(tx, tz);

            var side = Vector3.Cross(Vector3.up, away);
            var point = center + away * (toSide + droneRadius + 0.12f) + side * lateralOffset;
            var hoverHeight = Mathf.Max(droneRadius + 0.08f, Mathf.Min(Height * 0.45f, Height - droneRadius - 0.05f));
            point.y = floorY + hoverHeight;
            return point;
        }

        /// <summary>
        /// Where a drone comes out to shoot from: it slides out past one side of the cover at its
        /// hiding height (sideSign picks the side). If both sides are blocked it pops up above.
        /// </summary>
        public Vector3 GetPeekPoint(Vector3 hidePoint, Vector3 eye, float droneRadius, float sideSign)
        {
            var away = Center - eye;
            away.y = 0f;
            if (away.sqrMagnitude < 1e-4f) away = transform.forward;
            away.Normalize();
            var side = Vector3.Cross(Vector3.up, away);

            // Half the box's width as seen along 'side'.
            var half = Vector3.Scale(Box.size, transform.lossyScale) * 0.5f;
            var halfWidth = Mathf.Abs(Vector3.Dot(side, transform.right)) * half.x +
                            Mathf.Abs(Vector3.Dot(side, transform.forward)) * half.z;
            var stepOut = halfWidth + droneRadius + 0.2f;

            foreach (var sign in new[] { sideSign, -sideSign })
            {
                var candidate = Center + side * (sign * stepOut);
                candidate.y = hidePoint.y;
                // Pull back toward the player's side a little so the drone clears the cover's edge.
                candidate -= away * 0.1f;
                if (!Physics.CheckSphere(candidate, droneRadius + 0.05f, RicochetTracer.SurfaceMask, QueryTriggerInteraction.Ignore))
                    return candidate;
            }
            return new Vector3(hidePoint.x, TopY + droneRadius + 0.35f, hidePoint.z);
        }
    }
}
