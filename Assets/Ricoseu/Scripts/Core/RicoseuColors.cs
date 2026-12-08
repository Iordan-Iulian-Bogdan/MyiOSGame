using UnityEngine;

namespace Ricoseu
{
    /// <summary>Palette from the design doc: cyan player, red enemy, amber ricochet.</summary>
    public static class RicoseuColors
    {
        public static readonly Color Player = new(0.25f, 0.9f, 1f, 1f);
        public static readonly Color Enemy = new(1f, 0.22f, 0.2f, 1f);
        public static readonly Color Ricochet = new(1f, 0.68f, 0.12f, 1f);
        public static readonly Color Deflect = new(0.78f, 0.8f, 0.84f, 1f);
    }
}
