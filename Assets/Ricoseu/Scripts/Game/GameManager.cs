using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ricoseu
{
    public enum GamePhase { Scanning, ReadyToStart, Playing, WaveCleared, GameOver }

    /// <summary>
    /// Game loop from the design doc: scan the room -> drones appear and hide -> bank shots
    /// off surfaces -> clear the wave -> score and next wave.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        public Camera PlayerCamera;
        public CoverManager Covers;
        public PlayerGun Gun;
        public PlayerHealth Player;

        [Tooltip("Surfaces to detect before play can start (the doc asks for 5-6; lower for testing).")]
        public int requiredPlanes = 3;
        public float waveBreak = 3f;

        public GamePhase Phase { get; private set; }
        public int Score { get; private set; }
        public int Wave { get; private set; }
        public IReadOnlyList<Drone> Drones => drones;

        readonly List<Drone> drones = new();
        float phaseTimer;
        int acceptTapFromFrame;
        int spawnedThisWave;

        void Awake() => Instance = this;

        void Start() => SetPhase(GamePhase.Scanning);

        void Update()
        {
            switch (Phase)
            {
                case GamePhase.Scanning:
                    Hud.SetCenter($"SCAN YOUR ROOM\nMove the phone slowly over the floor, walls and furniture\n\nSurfaces {Covers.PlaneCount}/{requiredPlanes}" +
                                  (Covers.HasFloor ? "" : "  -  floor not found yet"));
                    if (Covers.HasFloor && Covers.PlaneCount >= requiredPlanes) SetPhase(GamePhase.ReadyToStart);
                    break;

                case GamePhase.ReadyToStart:
                    Hud.SetCenter("ROOM READY\n\nOnly ricochets hurt drones.\nTap to start");
                    if (Tapped()) StartGame();
                    break;

                case GamePhase.Playing:
                    if (spawnedThisWave == 0)
                    {
                        // No cover could be placed yet (floor barely scanned): keep trying.
                        Hud.SetCenter("Looking for space to place cover...\nKeep scanning the floor");
                        phaseTimer -= Time.deltaTime;
                        if (phaseTimer <= 0f)
                        {
                            phaseTimer = 1f;
                            Covers.SpawnArtificialCover(PlayerCamera.transform);
                            SpawnDrones(DroneCountFor(Wave));
                            if (spawnedThisWave > 0) Hud.SetCenter("");
                        }
                    }
                    else if (drones.Count == 0) SetPhase(GamePhase.WaveCleared);
                    break;

                case GamePhase.WaveCleared:
                    Hud.SetCenter($"WAVE {Wave} CLEARED\n\nScore {Score}");
                    phaseTimer -= Time.deltaTime;
                    if (phaseTimer <= 0f) NextWave();
                    break;

                case GamePhase.GameOver:
                    Hud.SetCenter($"GAME OVER\n\nWave {Wave}  -  Score {Score}\nTap to play again");
                    if (Tapped()) StartGame();
                    break;
            }
        }

        bool Tapped()
        {
            if (Time.frameCount < acceptTapFromFrame) return false;
            var pointer = Pointer.current;
            if (pointer != null && pointer.press.wasPressedThisFrame) return true;
            var keyboard = Keyboard.current;
            return keyboard != null && keyboard.spaceKey.wasPressedThisFrame;
        }

        void SetPhase(GamePhase phase)
        {
            Phase = phase;
            acceptTapFromFrame = Time.frameCount + 1;
            Gun.SetInputEnabled(phase == GamePhase.Playing || phase == GamePhase.WaveCleared);
            if (phase == GamePhase.Playing) Hud.SetCenter("");
            if (phase == GamePhase.WaveCleared) phaseTimer = waveBreak;
        }

        void StartGame()
        {
            ClearDrones();
            Score = 0;
            Wave = 0;
            Player.ResetHealth();
            Gun.ResetAmmo();
            NextWave();
        }

        void NextWave()
        {
            Wave++;
            Covers.SpawnArtificialCover(PlayerCamera.transform);
            SpawnDrones(DroneCountFor(Wave));
            SetPhase(GamePhase.Playing);
            Hud.ShowToast($"WAVE {Wave}", RicoseuColors.Player);
        }

        /// <summary>Prototype ramp: 1, 2, then 3 drones. The doc targets 3-5 per wave.</summary>
        static int DroneCountFor(int wave) => Mathf.Min(wave, 3);

        void SpawnDrones(int count)
        {
            spawnedThisWave = 0;
            var covers = new List<CoverPiece>(Covers.Covers);
            if (covers.Count == 0) return;
            for (var i = covers.Count - 1; i > 0; i--)
            {
                var j = Random.Range(0, i + 1);
                (covers[i], covers[j]) = (covers[j], covers[i]);
            }

            for (var i = 0; i < count; i++)
            {
                var cover = covers[i % covers.Count];
                var lateral = (i / covers.Count) * 0.35f;
                var drone = DroneFactory.Create(cover, lateral, transform);
                drone.Died += d => drones.Remove(d);
                drones.Add(drone);
                spawnedThisWave++;
            }
        }

        void ClearDrones()
        {
            foreach (var drone in drones)
                if (drone != null) drone.Despawn();
            drones.Clear();
        }

        public void AddScore(int points) => Score += points;

        public void OnPlayerDied()
        {
            ClearDrones();
            SetPhase(GamePhase.GameOver);
        }
    }
}
