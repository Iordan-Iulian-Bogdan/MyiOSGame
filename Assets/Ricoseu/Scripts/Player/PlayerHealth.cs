using UnityEngine;

namespace Ricoseu
{
    /// <summary>
    /// The player's hitbox, riding on the camera. Same rule as the drones: an enemy shot only
    /// hurts if it ricocheted at least once, so real and virtual cover protects the player.
    /// </summary>
    [RequireComponent(typeof(SphereCollider))]
    public class PlayerHealth : MonoBehaviour, IShotTarget
    {
        public int maxHealth = 5;

        public int Health { get; private set; }
        public bool IsDead => Health <= 0;

        void Awake() => ResetHealth();

        public void ResetHealth() => Health = maxHealth;

        public void OnShot(ShotInfo info)
        {
            if (info.fromPlayer || IsDead) return;

            if (info.validBounces < 1)
            {
                Hud.ShowToast("ENEMY DIRECT SHOT - DEFLECTED", RicoseuColors.Deflect);
                return;
            }

            Health--;
            Hud.FlashDamage();
            Haptics.Pulse();
            Hud.ShowToast(info.validBounces > 1 ? $"HIT BY x{info.validBounces} RICOCHET" : "HIT BY RICOCHET", RicoseuColors.Enemy);
            if (IsDead && GameManager.Instance != null) GameManager.Instance.OnPlayerDied();
        }
    }
}
