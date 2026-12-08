using System.Collections.Generic;
using UnityEngine;

namespace Ricoseu
{
    public enum DroneState { Hidden, Peeking, Telegraph, Returning, Dead }

    /// <summary>
    /// Assault drone. Hides behind cover, rises to shoot, shows a 0.7 s red warning of its
    /// shot's path, then fires a ricochet at the player.
    ///
    /// Damage rule (Docs/DESIGN_DECISIONS.md): a player shot hurts only if it bounced at least
    /// once AND the drone was hidden from the player when it was fired. Exposed drones (rising,
    /// aiming, firing, returning) are immune.
    /// </summary>
    [RequireComponent(typeof(SphereCollider))]
    public class Drone : MonoBehaviour, IShotTarget
    {
        public float radius = 0.13f;
        public int maxHealth = 1;
        public float hideSpeed = 0.5f;
        public float peekSpeed = 1.2f;
        public Vector2 hiddenTime = new(2.5f, 4.5f);
        public float telegraphTime = 0.7f;
        public float recoverTime = 0.35f;
        public int enemyMaxBounces = 2;
        public float range = 20f;

        public DroneState State { get; private set; }
        public bool IsExposed => State != DroneState.Hidden;
        public event System.Action<Drone> Died;

        CoverPiece cover;
        float lateralOffset;
        int health;
        float stateTimer;
        float repositionTimer;
        Vector3 hidePoint;
        Vector3 moveTarget;
        Vector3 fireDirection;

        SphereCollider body;
        Transform visual;
        Renderer eye;
        LineRenderer warningLine;
        readonly List<Vector3> path = new();
        readonly List<(Vector3 point, Vector3 normal)> reflectors = new();

        static GameManager Game => GameManager.Instance;
        Transform Player => Game.PlayerCamera.transform;

        public void Init(CoverPiece cover, float lateralOffset, Transform visual, Renderer eye)
        {
            this.cover = cover;
            this.lateralOffset = lateralOffset;
            this.visual = visual;
            this.eye = eye;
            body = GetComponent<SphereCollider>();
            body.radius = radius;
            health = maxHealth;
            warningLine = Fx.NewLine("Warning Path", transform, 0.007f);
            warningLine.enabled = false;
            SetEyeColor(RicoseuColors.Ricochet);

            hidePoint = cover.GetHidePoint(Player.position, radius, lateralOffset);
            transform.position = hidePoint;
            EnterHidden();
        }

        void Update()
        {
            if (State == DroneState.Dead) return;
            if (cover == null) cover = Game.Covers.NearestCover(transform.position);
            if (cover == null) return;

            // Hover bob and face the player.
            visual.localPosition = Vector3.up * (Mathf.Sin(Time.time * 2.3f + lateralOffset * 5f) * 0.015f);
            var look = Player.position - transform.position;
            if (look.sqrMagnitude > 1e-4f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look), Time.deltaTime * 6f);

            var speed = State == DroneState.Hidden ? hideSpeed : peekSpeed;
            transform.position = Vector3.MoveTowards(transform.position, moveTarget, speed * Time.deltaTime);
            var arrived = (transform.position - moveTarget).sqrMagnitude < 0.0004f;
            stateTimer -= Time.deltaTime;

            switch (State)
            {
                case DroneState.Hidden:
                    // Keep the cover between us and the player as they walk around.
                    repositionTimer -= Time.deltaTime;
                    if (repositionTimer <= 0f)
                    {
                        repositionTimer = 1f;
                        hidePoint = cover.GetHidePoint(Player.position, radius, lateralOffset);
                        moveTarget = hidePoint;
                        Game.Covers.EnsureBackstop(cover, hidePoint, Player.position);
                    }
                    if (stateTimer <= 0f && arrived)
                    {
                        State = DroneState.Peeking;
                        moveTarget = cover.GetPeekPoint(hidePoint, Player.position, radius, Random.value < 0.5f ? -1f : 1f);
                    }
                    break;

                case DroneState.Peeking:
                    if (arrived) BeginTelegraph();
                    break;

                case DroneState.Telegraph:
                    Fx.SetColor(warningLine, Fx.BaseColorId,
                        new Color(RicoseuColors.Enemy.r, RicoseuColors.Enemy.g, RicoseuColors.Enemy.b,
                            0.35f + 0.65f * Mathf.PingPong(Time.time * 6f, 1f)));
                    if (stateTimer <= 0f) Fire();
                    break;

                case DroneState.Returning:
                    if (stateTimer > 0f) break;
                    moveTarget = hidePoint;
                    if ((transform.position - hidePoint).sqrMagnitude < 0.0004f) EnterHidden();
                    break;
            }
        }

        void EnterHidden()
        {
            State = DroneState.Hidden;
            stateTimer = Random.Range(hiddenTime.x, hiddenTime.y);
            repositionTimer = 0f;
            moveTarget = hidePoint;
            SetEyeColor(RicoseuColors.Ricochet);
        }

        void BeginTelegraph()
        {
            State = DroneState.Telegraph;
            stateTimer = telegraphTime;
            fireDirection = FindRicochetShot();
            SetEyeColor(RicoseuColors.Enemy);

            // Show the whole predicted path in red so the player can read it and dodge.
            RicochetTracer.Trace(transform.position, fireDirection, enemyMaxBounces, range, body, path);
            warningLine.positionCount = path.Count;
            for (var i = 0; i < path.Count; i++) warningLine.SetPosition(i, path[i]);
            warningLine.enabled = true;
        }

        /// <summary>
        /// Mirror method: reflect the player across each known surface and aim at the mirror
        /// image; a straight line there is a one-bounce path off that surface. Keep the first
        /// that really reaches the player. Without one, fall back to a direct shot, which the
        /// player's deflection rule makes harmless.
        /// </summary>
        Vector3 FindRicochetShot()
        {
            var from = transform.position;
            var target = Player.position;
            Game.Covers.CollectReflectors(reflectors);

            var bestDirection = Vector3.zero;
            var bestLength = float.MaxValue;

            // One bounce: aim at the player's mirror image in surface A.
            foreach (var (point, normal) in reflectors)
            {
                if (!Mirror(target, point, normal, out var image)) continue;
                if (Vector3.Dot(from - point, normal.normalized) <= 0.02f) continue;
                TryAim(from, image, ref bestDirection, ref bestLength);
            }

            // Two bounces (only if no single bounce works): mirror the player in B, then that
            // image in A, and aim at the result: the shot goes A -> B -> player.
            if (bestDirection == Vector3.zero && enemyMaxBounces >= 2)
            {
                foreach (var (pointB, normalB) in reflectors)
                {
                    if (!Mirror(target, pointB, normalB, out var imageB)) continue;
                    foreach (var (pointA, normalA) in reflectors)
                    {
                        if (pointA == pointB) continue;
                        if (Vector3.Dot(from - pointA, normalA.normalized) <= 0.02f) continue;
                        var nA = normalA.normalized;
                        var imageAB = imageB - 2f * Vector3.Dot(imageB - pointA, nA) * nA;
                        TryAim(from, imageAB, ref bestDirection, ref bestLength);
                    }
                }
            }
            return bestDirection != Vector3.zero ? bestDirection : (target - from).normalized;
        }

        static bool Mirror(Vector3 target, Vector3 point, Vector3 normal, out Vector3 image)
        {
            var n = normal.normalized;
            var side = Vector3.Dot(target - point, n);
            image = target - 2f * side * n;
            return side > 0.02f; // the player must be in front of the surface
        }

        void TryAim(Vector3 from, Vector3 aimPoint, ref Vector3 bestDirection, ref float bestLength)
        {
            var direction = (aimPoint - from).normalized;
            var result = RicochetTracer.Trace(from, direction, enemyMaxBounces, range, body, null);
            if (!(result.target is PlayerHealth) || result.validBounces < 1) return;
            var length = (aimPoint - from).magnitude;
            if (length >= bestLength) return;
            bestLength = length;
            bestDirection = direction;
        }

        void Fire()
        {
            warningLine.enabled = false;
            var result = RicochetTracer.Trace(transform.position, fireDirection, enemyMaxBounces, range, body, path);
            ShotTracer.Spawn(path, transform.position, RicoseuColors.Enemy, result.voidBounceMask);
            if (result.target != null)
            {
                result.target.OnShot(new ShotInfo
                {
                    fromPlayer = false,
                    validBounces = result.validBounces,
                    totalBounces = result.totalBounces,
                    origin = transform.position,
                    point = result.endPoint,
                });
            }
            else if (result.endedOnSurface)
            {
                ImpactFlash.Spawn(result.endPoint, RicoseuColors.Enemy, 0.06f, 0.25f);
            }

            State = DroneState.Returning;
            stateTimer = recoverTime;
            SetEyeColor(RicoseuColors.Ricochet);
        }

        public void OnShot(ShotInfo info)
        {
            if (!info.fromPlayer || State == DroneState.Dead) return;

            if (info.validBounces < 1)
            {
                Deflect(info.point, "DIRECT HIT - NO DAMAGE");
                return;
            }
            if (State != DroneState.Hidden || !IsHiddenFrom(info.origin))
            {
                Deflect(info.point, "EXPOSED - IMMUNE");
                return;
            }

            health--;
            Haptics.Pulse();
            if (health > 0)
            {
                ImpactFlash.Spawn(info.point, RicoseuColors.Ricochet, 0.12f, 0.3f);
                return;
            }
            Die(info);
        }

        /// <summary>Hidden = no clear line from the eye to the drone's centre or its edges.</summary>
        public bool IsHiddenFrom(Vector3 eyePosition)
        {
            var toDrone = (transform.position - eyePosition).normalized;
            var side = Vector3.Cross(Vector3.up, toDrone).normalized;
            var r = radius * 0.8f;
            var hitbox = Game.Player != null ? Game.Player.GetComponent<Collider>() : null;
            return RicochetTracer.IsBlocked(eyePosition, transform.position, body, hitbox)
                && RicochetTracer.IsBlocked(eyePosition, transform.position + side * r, body, hitbox)
                && RicochetTracer.IsBlocked(eyePosition, transform.position - side * r, body, hitbox)
                && RicochetTracer.IsBlocked(eyePosition, transform.position + Vector3.up * r, body, hitbox);
        }

        void Deflect(Vector3 point, string message)
        {
            ImpactFlash.Spawn(point, RicoseuColors.Deflect, 0.1f, 0.2f);
            ImpactFlash.Spawn(transform.position, RicoseuColors.Deflect, radius * 3f, 0.25f); // shield shimmer
            Hud.ShowToast(message, RicoseuColors.Deflect);
        }

        void Die(ShotInfo info)
        {
            State = DroneState.Dead;
            var extra = Mathf.Max(0, info.validBounces - 1);
            var points = 100 + 50 * extra;
            Game.AddScore(points);
            Hud.ShowToast(info.validBounces > 1 ? $"+{points}  RICOCHET x{info.validBounces}" : $"+{points}  RICOCHET",
                RicoseuColors.Ricochet);
            ImpactFlash.Spawn(transform.position, RicoseuColors.Ricochet, 0.6f, 0.45f);
            ImpactFlash.Spawn(transform.position, Color.white, 0.25f, 0.2f);
            Died?.Invoke(this);
            Destroy(gameObject);
        }

        /// <summary>Removes the drone without scoring (wave reset, game over).</summary>
        public void Despawn()
        {
            State = DroneState.Dead;
            Destroy(gameObject);
        }

        void SetEyeColor(Color color)
        {
            if (eye != null) Fx.SetColor(eye, Fx.EmissionColorId, color * 4f);
        }
    }
}
