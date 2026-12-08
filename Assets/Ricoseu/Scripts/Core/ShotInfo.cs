using UnityEngine;

namespace Ricoseu
{
    /// <summary>Everything a target needs to decide what a shot does to it.</summary>
    public struct ShotInfo
    {
        public bool fromPlayer;
        /// <summary>Bounces that count toward damage (bounces off shielded surfaces are void).</summary>
        public int validBounces;
        public int totalBounces;
        /// <summary>Where the shot was fired from (the shooter's eye).</summary>
        public Vector3 origin;
        public Vector3 point;
    }
}
