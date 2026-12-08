using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ricoseu
{
    /// <summary>
    /// The phone is the gun: it fires from the camera through the central crosshair. A tap
    /// (or left click / Space in the Editor) fires. The preview line shows the path up to the
    /// first bounce and where the shot goes next.
    /// </summary>
    public class PlayerGun : MonoBehaviour
    {
        [Header("Ballistics")]
        public int maxBounces = 4;
        public float maxDistance = 20f;
        [Tooltip("Bounces shown by the aim preview. 1 = first bounce and the segment after it.")]
        public int previewBounces = 1;

        [Header("Ammo")]
        public int magazineSize = 6;
        public float reloadTime = 1.5f;
        public float fireCooldown = 0.3f;

        [Tooltip("The player's own hitbox, ignored by the player's shots.")]
        public Collider ownHitbox;

        public int Ammo { get; private set; }
        public bool IsReloading => reloadTimer > 0f;
        /// <summary>The drone the aim preview currently ends on, if any.</summary>
        public Drone AimedDrone { get; private set; }

        bool inputEnabled;
        int enabledFromFrame;
        float reloadTimer;
        float cooldownTimer;

        readonly List<Vector3> points = new();
        LineRenderer preview;
        Transform bounceMarker;
        Transform impactMarker;
        Renderer impactRenderer;

        Vector3 VisualMuzzle => transform.position - transform.up * 0.06f + transform.forward * 0.15f;

        void Start()
        {
            preview = Fx.NewLine("Aim Preview", transform, 0.006f);
            Fx.SetColor(preview, Fx.BaseColorId, new Color(RicoseuColors.Player.r, RicoseuColors.Player.g, RicoseuColors.Player.b, 0.7f));
            bounceMarker = Fx.VisualPrimitive(PrimitiveType.Sphere, "Aim Bounce", null, FxLibrary.Instance.lineMaterial).transform;
            bounceMarker.localScale = Vector3.one * 0.03f;
            Fx.SetColor(bounceMarker.GetComponent<Renderer>(), Fx.BaseColorId, RicoseuColors.Ricochet);
            impactMarker = Fx.VisualPrimitive(PrimitiveType.Sphere, "Aim Impact", null, FxLibrary.Instance.lineMaterial).transform;
            impactMarker.localScale = Vector3.one * 0.025f;
            impactRenderer = impactMarker.GetComponent<Renderer>();
            ResetAmmo();
            SetPreviewVisible(false);
        }

        public void SetInputEnabled(bool enabled)
        {
            inputEnabled = enabled;
            // Never fire on the same tap that started the game or a wave.
            enabledFromFrame = Time.frameCount + 1;
            SetPreviewVisible(enabled);
        }

        public void ResetAmmo()
        {
            Ammo = magazineSize;
            reloadTimer = 0f;
        }

        void Update()
        {
            if (!inputEnabled)
            {
                AimedDrone = null;
                return;
            }

            UpdatePreview();

            cooldownTimer -= Time.deltaTime;
            if (reloadTimer > 0f)
            {
                reloadTimer -= Time.deltaTime;
                if (reloadTimer <= 0f) Ammo = magazineSize;
            }

            if (Time.frameCount >= enabledFromFrame && FirePressed() && cooldownTimer <= 0f && !IsReloading && Ammo > 0)
                Fire();
        }

        static bool FirePressed()
        {
            var pointer = Pointer.current;
            if (pointer != null && pointer.press.wasPressedThisFrame) return true;
            var keyboard = Keyboard.current;
            return keyboard != null && keyboard.spaceKey.wasPressedThisFrame;
        }

        void UpdatePreview()
        {
            var result = RicochetTracer.Trace(transform.position, transform.forward, previewBounces, maxDistance, ownHitbox, points);
            preview.positionCount = points.Count;
            for (var i = 0; i < points.Count; i++) preview.SetPosition(i, points[i]);
            preview.SetPosition(0, VisualMuzzle);

            bounceMarker.gameObject.SetActive(points.Count > 2);
            if (points.Count > 2) bounceMarker.position = points[1];

            AimedDrone = result.target as Drone;
            var hitsSomething = result.target != null || result.endedOnSurface;
            impactMarker.gameObject.SetActive(hitsSomething);
            impactMarker.position = points[^1];
            Fx.SetColor(impactRenderer, Fx.BaseColorId, AimedDrone != null ? RicoseuColors.Enemy : RicoseuColors.Player);
        }

        void SetPreviewVisible(bool visible)
        {
            if (preview == null) return;
            preview.enabled = visible;
            bounceMarker.gameObject.SetActive(visible);
            impactMarker.gameObject.SetActive(visible);
        }

        void Fire()
        {
            Ammo--;
            cooldownTimer = fireCooldown;
            if (Ammo <= 0) reloadTimer = reloadTime;

            var result = RicochetTracer.Trace(transform.position, transform.forward, maxBounces, maxDistance, ownHitbox, points);
            ShotTracer.Spawn(points, VisualMuzzle, RicoseuColors.Player, result.voidBounceMask);

            if (result.target != null)
            {
                result.target.OnShot(new ShotInfo
                {
                    fromPlayer = true,
                    validBounces = result.validBounces,
                    totalBounces = result.totalBounces,
                    origin = transform.position,
                    point = result.endPoint,
                });
            }
            else if (result.endedOnSurface)
            {
                ImpactFlash.Spawn(result.endPoint, RicoseuColors.Player, 0.06f, 0.25f);
            }
        }
    }
}
