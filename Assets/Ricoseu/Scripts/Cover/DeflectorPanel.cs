using UnityEngine;

namespace Ricoseu
{
    /// <summary>
    /// A free-standing metal plate that stands in for a wall that should be behind a hiding
    /// drone but was not detected. Bullets bank off it like a wall. It is not cover: drones
    /// never hide behind it.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public class DeflectorPanel : MonoBehaviour
    {
        public const float Width = 1.4f;
        public const float Height = 1.8f;
        public const float Thickness = 0.04f;
    }
}
