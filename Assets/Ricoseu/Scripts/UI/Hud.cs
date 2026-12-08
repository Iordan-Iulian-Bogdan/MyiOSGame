using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Ricoseu
{
    /// <summary>
    /// uGUI + TextMeshPro HUD, built at runtime: crosshair, HP, wave, score, ammo, surfaces,
    /// drone markers, toasts and a damage flash. Thin cyan lines, no clutter (design doc 9).
    /// </summary>
    public class Hud : MonoBehaviour
    {
        static Hud instance;

        TMP_Text hpText, scoreText, ammoText, surfacesText, centerText, toastText;
        Image damageOverlay;
        readonly List<Image> crosshair = new();
        RectTransform markerRoot;
        readonly List<TMP_Text> markers = new();
        float toastTimer;
        float damageAlpha;
        Canvas canvas;

        void Awake()
        {
            instance = this;
            Build();
        }

        public static void ShowToast(string text, Color color)
        {
            if (instance == null) return;
            instance.toastText.text = text;
            instance.toastText.color = color;
            instance.toastTimer = 1.6f;
        }

        public static void SetCenter(string text)
        {
            if (instance != null && instance.centerText.text != text) instance.centerText.text = text;
        }

        public static void FlashDamage()
        {
            if (instance != null) instance.damageAlpha = 0.45f;
        }

        void Update()
        {
            var game = GameManager.Instance;
            if (game == null) return;
            var playing = game.Phase == GamePhase.Playing || game.Phase == GamePhase.WaveCleared;

            var hp = game.Player;
            hpText.text = !playing ? "" : hp.maxHealth <= 10
                ? $"HP {new string('|', Mathf.Max(0, hp.Health))}{new string('.', Mathf.Max(0, hp.maxHealth - hp.Health))}"
                : $"HP {hp.Health}/{hp.maxHealth}";
            hpText.color = game.Player.Health <= 1 ? RicoseuColors.Enemy : RicoseuColors.Player;
            scoreText.text = playing ? $"WAVE {game.Wave}\n{game.Score}" : "";
            ammoText.text = !playing ? "" : game.Gun.IsReloading ? "RELOADING" : $"AMMO {game.Gun.Ammo}/{game.Gun.magazineSize}";
            surfacesText.text = $"SURFACES {game.Covers.PlaneCount}";

            var crosshairColor = game.Gun.AimedDrone != null ? RicoseuColors.Enemy : RicoseuColors.Player;
            foreach (var bar in crosshair)
            {
                bar.enabled = playing;
                bar.color = crosshairColor;
            }

            toastTimer -= Time.deltaTime;
            var toastAlpha = Mathf.Clamp01(toastTimer / 0.4f);
            toastText.alpha = toastAlpha;

            damageAlpha = Mathf.MoveTowards(damageAlpha, 0f, Time.deltaTime * 0.9f);
            damageOverlay.color = new Color(RicoseuColors.Enemy.r, 0f, 0f, damageAlpha);

            UpdateMarkers(game);
        }

        /// <summary>Red brackets over every drone; dim while it is hidden, bright when exposed.</summary>
        void UpdateMarkers(GameManager game)
        {
            var cam = game.PlayerCamera;
            var drones = game.Drones;
            while (markers.Count < drones.Count) markers.Add(NewText("Marker", markerRoot, 44, TextAlignmentOptions.Center));
            for (var i = 0; i < markers.Count; i++)
            {
                var marker = markers[i];
                if (i >= drones.Count || drones[i] == null)
                {
                    marker.enabled = false;
                    continue;
                }
                var screen = cam.WorldToScreenPoint(drones[i].transform.position);
                marker.enabled = screen.z > 0f;
                if (!marker.enabled) continue;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(markerRoot, screen, null, out var local);
                marker.rectTransform.anchoredPosition = local;
                marker.text = "[   ]";
                var c = RicoseuColors.Enemy;
                marker.color = new Color(c.r, c.g, c.b, drones[i].IsExposed ? 1f : 0.45f);
            }
        }

        void Build()
        {
            canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1170, 2532);
            scaler.matchWidthOrHeight = 0.5f;

            var root = (RectTransform)transform;

            damageOverlay = NewImage("Damage", root, Vector2.zero, new Color(1, 0, 0, 0));
            Stretch(damageOverlay.rectTransform);

            markerRoot = new GameObject("Markers", typeof(RectTransform)).GetComponent<RectTransform>();
            markerRoot.SetParent(root, false);
            Stretch(markerRoot);

            // Crosshair: four thin bars around the centre.
            foreach (var (pos, size) in new[]
                     {
                         (new Vector2(0, 26), new Vector2(4, 26)), (new Vector2(0, -26), new Vector2(4, 26)),
                         (new Vector2(26, 0), new Vector2(26, 4)), (new Vector2(-26, 0), new Vector2(26, 4)),
                     })
            {
                var bar = NewImage("Crosshair", root, size, RicoseuColors.Player);
                bar.rectTransform.anchoredPosition = pos;
                crosshair.Add(bar);
            }

            hpText = NewText("HP", root, 52, TextAlignmentOptions.TopLeft);
            Anchor(hpText.rectTransform, new Vector2(0, 1), new Vector2(60, -150), new Vector2(500, 120));

            scoreText = NewText("Score", root, 52, TextAlignmentOptions.TopRight);
            Anchor(scoreText.rectTransform, new Vector2(1, 1), new Vector2(-60, -150), new Vector2(500, 160));

            surfacesText = NewText("Surfaces", root, 34, TextAlignmentOptions.TopLeft);
            Anchor(surfacesText.rectTransform, new Vector2(0, 1), new Vector2(60, -230), new Vector2(500, 60));
            surfacesText.color = new Color(RicoseuColors.Player.r, RicoseuColors.Player.g, RicoseuColors.Player.b, 0.6f);

            ammoText = NewText("Ammo", root, 48, TextAlignmentOptions.Bottom);
            Anchor(ammoText.rectTransform, new Vector2(0.5f, 0), new Vector2(0, 140), new Vector2(800, 80));

            toastText = NewText("Toast", root, 56, TextAlignmentOptions.Center);
            Anchor(toastText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, -260), new Vector2(1100, 100));
            toastText.alpha = 0f;

            centerText = NewText("Center", root, 50, TextAlignmentOptions.Center);
            Anchor(centerText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 360), new Vector2(1050, 600));
        }

        TMP_Text NewText(string name, RectTransform parent, float size, TextAlignmentOptions alignment)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var text = go.AddComponent<TextMeshProUGUI>();
            text.fontSize = size;
            text.alignment = alignment;
            text.color = RicoseuColors.Player;
            text.raycastTarget = false;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.outlineWidth = 0.15f;
            text.outlineColor = new Color32(0, 0, 0, 160);
            ((RectTransform)go.transform).sizeDelta = new Vector2(400, 100);
            return text;
        }

        static Image NewImage(string name, RectTransform parent, Vector2 size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var image = go.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            image.rectTransform.sizeDelta = size;
            return image;
        }

        static void Anchor(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
    }
}
