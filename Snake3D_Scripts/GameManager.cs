using System.Collections.Generic;
using UnityEngine;

namespace Snake3D
{
    public enum GameState { Ready, Playing, Paused, ChoosingPerk, GameOver }
    public enum DeathReason { None, Collision, Starved, Predator }

    /// <summary>
    /// Geniş haritalı 3D av oyunu yöneticisi: 120x120m dünya, açlık/stamina/atılma döngüsü,
    /// yaban hayatı AI havuzu, hitstop vuruş hissi, pusula/minimap veri köprüsü.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        [Header("1000x1000m Doğal Vahşi Doğa Haritası")]
        public float arenaHalfSize = 500f;
        public bool enforceMinimumWildernessSize = true;
        public bool obstacles = true;

        [Header("Skor")]
        public float comboWindow = 6f;
        public int maxCombo = 6;

        [Header("İsteğe bağlı özel 3D modeller (+Z ileri, Collider'sız)")]
        public GameObject headModelPrefab;
        public GameObject rockModelPrefab;
        public GameObject hazardModelPrefab;

        [Header("İsteğe bağlı av modelleri (.fbx/.glb prefab)")]
        public GameObject rabbitModelPrefab;
        public GameObject deerModelPrefab;
        public GameObject boarModelPrefab;
        public GameObject goldenStagModelPrefab;
        public GameObject frogModelPrefab;

        [Header("İsteğe bağlı rakip yırtıcı modelleri (.fbx/.glb prefab)")]
        public GameObject wolfModelPrefab;
        public GameObject cougarModelPrefab;
        public GameObject bearModelPrefab;

        private const string HighScoreKey = "Snake3D.HighScore";

        public GameState State { get; private set; }
        public DeathReason LastDeathReason { get; private set; }
        public SnakeController Snake { get; private set; }
        public ArenaBuilder Arena { get; private set; }
        public Levels Levels { get; private set; }
        public int Score { get; private set; }
        public int HighScore { get; private set; }
        public int Combo { get; private set; }
        public int PreyHunted { get; private set; }
        public float DistanceTraveled { get; private set; }
        public bool FrenzyActive { get { return Combo >= 4; } }
        public string TimeOfDayLabel { get { return env != null ? env.CurrentTimeLabel : "Altın Saat"; } }
        public string WeatherLabel { get { return env != null ? env.WeatherLabel : "Açık"; } }
        public bool IsNight { get { return env != null && env.IsNight; } }
        public bool NearRockyShelter { get { return Arena != null && Snake != null && Snake.Head != null && Arena.IsNearRockyShelter(Snake.Head.position); } }
        public bool SheddingReady { get { return Snake != null && Snake.SheddingReady; } }
        public string LastCatchLabel { get; private set; }
        public float LastCatchTimer { get; private set; }
        public float BoundaryWarning { get; private set; }
        public string CurrentZoneName { get; private set; }
        public IReadOnlyList<PreyAI> ActivePrey { get { return food != null ? food.ActivePrey : System.Array.Empty<PreyAI>(); } }
        public IReadOnlyList<PredatorAI> ActivePredators { get { return predators != null ? predators.ActivePredators : System.Array.Empty<PredatorAI>(); } }
        public string UrgentThreatLabel { get { return predators != null ? predators.UrgentThreatLabel : string.Empty; } }
        public Color UrgentThreatColor { get { return predators != null ? predators.UrgentThreatColor : Color.red; } }
        public string LastEcoBanner { get { return predators != null ? predators.LastEcoBanner : string.Empty; } }
        public float LastEcoBannerTimer { get { return predators != null ? predators.LastEcoBannerTimer : 0f; } }
        public Vector3 NearestPreyPosition { get { return food != null ? food.NearestFoodPosition : Vector3.zero; } }
        public PreyAI GoldenPrey { get { return food != null ? food.GoldenPrey : null; } }
        public bool Muted { get { return sound != null && sound.Muted; } }
        public void ToggleMute() { if (sound != null) sound.ToggleMute(); }

        private FoodSpawner food;
        private PredatorSpawner predators;
        private ChaseCamera chase;
        private EnvironmentManager env;
        private PostProcessSetup postFx;
        private ParticleFX fx;
        private SkyFlock skyFlock;
        private AudioSynth sound;
        private float comboTimer;
        private float overTime;
        private float hitstopTimer;
        private float scentRevealTimer;
        private bool wasInWater;
        private Vector3 lastHeadPos;

        public void SelectPerk(SnakePerk perk)
        {
            if (State != GameState.ChoosingPerk || Snake == null) return;
            Snake.CompleteShedding(perk);
            if (sound != null) sound.ShedComplete();
            if (fx != null) fx.ShedBurst(Snake.Head.position);
            if (postFx != null) postFx.TriggerImpactFlash(0.65f);
            LastCatchLabel = "DERİ DEĞİŞTİRİLDİ! YENİLENDİN";
            LastCatchTimer = 1.9f;
            State = GameState.Playing;
        }

        public void TogglePause()
        {
            if (State == GameState.Playing) State = GameState.Paused;
            else if (State == GameState.Paused) State = GameState.Playing;
        }

        private void Awake()
        {
            // Reload Domain kapalıyken eski statik UI köşesi kalmasın.
            InputReader.BlockedCorner = Vector2.zero;
            HighScore = PlayerPrefs.GetInt(HighScoreKey, 0);
            if (enforceMinimumWildernessSize && arenaHalfSize < 400f)
                arenaHalfSize = 500f;

            Arena = NewChild<ArenaBuilder>("Arena");
            Arena.Build(arenaHalfSize, obstacles, rockModelPrefab);

            env = NewChild<EnvironmentManager>("Environment");
            env.Init(null);

            Snake = NewChild<SnakeController>("Snake");
            Snake.Init(Arena, headModelPrefab);

            fx = NewChild<ParticleFX>("FX");
            fx.Init(Arena);

            sound = NewChild<AudioSynth>("Audio");
            sound.Init();

            food = NewChild<FoodSpawner>("Wildlife");
            food.Init(Arena, Snake, fx.PreyDust, fx.PreyScent, sound.PreyAlert, fx.GrassLeafBurst, rabbitModelPrefab, deerModelPrefab, boarModelPrefab, goldenStagModelPrefab, fx.WaterRipple, frogModelPrefab, pos => fx.PreyScent(pos, false, true));

            predators = NewChild<PredatorSpawner>("Predators");
            predators.Init(Arena, Snake, food.Spawner, fx.PreyDust, sound.PredatorGrowl, wolfModelPrefab, cougarModelPrefab, bearModelPrefab);

            skyFlock = NewChild<SkyFlock>("SkyFlock");
            skyFlock.Init(Arena);

            Camera cam = Camera.main;
            if (cam == null)
            {
                var go = new GameObject("Main Camera") { tag = "MainCamera" };
                cam = go.AddComponent<Camera>();
            }
            chase = cam.GetComponent<ChaseCamera>();
            if (chase == null) chase = cam.gameObject.AddComponent<ChaseCamera>();
            chase.Init(Snake, Arena);

            postFx = NewChild<PostProcessSetup>("PostProcessing");
            postFx.Init(cam);

            if (FindAnyObjectByType<AudioListener>(FindObjectsInactive.Exclude) == null)
                cam.gameObject.AddComponent<AudioListener>();

            Levels = NewChild<Levels>("Levels");
            Levels.Init(Arena, env, fx, hazardModelPrefab);

            NewChild<HudUI>("HUD").Init(this);

            Restart();
            State = GameState.Ready;
        }

        private T NewChild<T>(string childName) where T : Component
        {
            var go = new GameObject(childName);
            go.transform.SetParent(transform, false);
            return go.AddComponent<T>();
        }

        private void Restart()
        {
            Score = 0;
            Combo = 1;
            PreyHunted = 0;
            DistanceTraveled = 0f;
            comboTimer = 0f;
            hitstopTimer = 0f;
            scentRevealTimer = 0f;
            LastCatchTimer = 0f;
            LastCatchLabel = null;
            LastDeathReason = DeathReason.None;
            BoundaryWarning = 0f;
            wasInWater = false;
            Snake.ResetSnake();
            Snake.SetFrenzy(false);
            lastHeadPos = Snake.Head.position;
            food.ResetFood();
            if (predators != null) predators.ResetPredators();
            chase.Snap();
            fx.Clear();
            Levels.ResetLevels();
            CurrentZoneName = WorldZones.GetZoneName(Arena.GetZoneAt(Snake.Head.position));
            State = GameState.Playing;
        }

        private void Update()
        {
            // Play Mode sırasında hot-reload gerçekleşirse null referans yağmurunu önle.
            if (Snake == null || Arena == null || fx == null || Snake.Head == null) return;

            if (InputReader.CameraTogglePressed()) chase.Toggle();
            if (InputReader.TimeOfDayTogglePressed() && env != null) env.CycleLightingMode();
            if (InputReader.WeatherTogglePressed() && env != null) env.CycleWeather();
            if (InputReader.SkinTogglePressed() && Snake != null) Snake.CycleSkin();
            if (InputReader.MutePressed()) ToggleMute();

            bool playing = State == GameState.Playing;
            if (playing && InputReader.ViperVisionPressed()) Snake.ToggleViperVision();
            if (playing && InputReader.VenomModeTogglePressed()) Snake.ToggleHuntingStyle();
            if (playing && Snake.SheddingReady && NearRockyShelter && InputReader.InteractPressed())
            {
                if (Snake.IsConstricting) Snake.AbortConstriction(true);
                State = GameState.ChoosingPerk;
                return;
            }
            if (sound != null) sound.Tick(Time.unscaledDeltaTime, playing && Snake.Boosting, playing ? InputReader.Turn() : 0f);
            if (sound != null && env != null)
                sound.TickAtmosphere(Time.unscaledDeltaTime, env.RainIntensity, env.IsNight, playing && predators != null ? predators.NearestThreatTension : 0f);

            if (LastCatchTimer > 0f) LastCatchTimer = Mathf.Max(0f, LastCatchTimer - Time.unscaledDeltaTime);
            if (scentRevealTimer > 0f) scentRevealTimer = Mathf.Max(0f, scentRevealTimer - Time.unscaledDeltaTime);

            // Kısa darbe dondurması (hitstop): av yakalama hissini keskinleştirir.
            if (hitstopTimer > 0f)
            {
                hitstopTimer = Mathf.Max(0f, hitstopTimer - Time.unscaledDeltaTime);
                return;
            }

            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            float thermal = playing && Snake.ViperVisionActive ? 1f : 0f;
            if (Arena != null && Snake != null && Snake.Head != null)
            {
                Arena.Tick(Snake.Head.position);
                if (env != null) Arena.SetRainWetness(env.RainIntensity);
            }
            if (env != null)
            {
                env.SetThermalOverride(thermal);
                env.Tick(dt);
            }
            if (postFx != null) postFx.Tick(dt, playing && Snake.Boosting, playing && Snake.StrikeActive, thermal);
            if (State != GameState.Paused && State != GameState.ChoosingPerk && fx != null && Snake != null && Snake.Head != null)
            {
                float rainAmt = env != null ? env.RainIntensity : 0f;
                fx.SetSensoryState(thermal > 0.5f ? 1f : Mathf.Clamp01(scentRevealTimer), rainAmt);
                fx.EmitRain(Snake.Head.position, dt, rainAmt);
                fx.Tick(dt, Snake.Head.position);
            }
            if (State != GameState.Paused && State != GameState.ChoosingPerk && skyFlock != null && Snake != null && Snake.Head != null) skyFlock.Tick(dt, Snake.Head.position);

            switch (State)
            {
                case GameState.Ready:
                    Snake.TickIdle(dt);
                    Snake.UpdateMouthForFood(food.NearestFoodPosition);
                    if (InputReader.ConfirmPressed()) State = GameState.Playing;
                    break;
                case GameState.Paused:
                    if (InputReader.PausePressed()) State = GameState.Playing;
                    break;
                case GameState.ChoosingPerk:
                    int pick = InputReader.PerkChoicePressed();
                    if (pick >= 1 && pick <= 4) SelectPerk((SnakePerk)(pick - 1));
                    break;
                case GameState.GameOver:
                    if (Time.unscaledTime - overTime > 0.5f && InputReader.ConfirmPressed()) Restart();
                    break;
                case GameState.Playing:
                    if (InputReader.PausePressed()) State = GameState.Paused;
                    else Step(dt);
                    break;
            }
        }

        private void Step(float dt)
        {
            float rainAmt = env != null ? env.RainIntensity : 0f;
            if (!Snake.Tick(dt, InputReader.Turn(), InputReader.Boost(), rainAmt))
            {
                EndGame(Snake.Starved ? DeathReason.Starved : DeathReason.Collision);
                return;
            }

            if (Snake.JustTongueFlicked)
            {
                scentRevealTimer = 1.65f;
                if (sound != null) sound.TongueFlick();
            }

            if (Snake.InWater)
            {
                if (!wasInWater && sound != null) sound.WaterSplash();
                fx.EmitWaterSplash(Snake.Head.position, dt);
            }
            wasInWater = Snake.InWater;

            if (Snake.IsConstricting && Snake.Boosting)
            {
                if (sound != null) sound.CoilSqueeze();
                if (!Snake.InWater) fx.EmitBoostDust(Snake.ConstrictionAnchor, dt);
            }
            if (Snake.JustSwallowed)
            {
                if (sound != null) sound.Swallow();
                CollectPrey(Snake.PendingCapture, false, false);
            }
            if (Snake.JustEscapedPrey)
            {
                LastCatchLabel = "AV KURTULDU!";
                LastCatchTimer = 1.3f;
                if (chase != null) chase.Shake(0.22f, 0.20f);
                fx.PreyDust(Snake.ConstrictionAnchor);
            }

            if (Snake.JustStruck)
            {
                fx.StrikeBurst(Snake.Head.position, Snake.Forward);
                if (!Snake.InWater) fx.GrassLeafBurst(Snake.Head.position);
                if (sound != null) sound.Strike();
                if (chase != null) chase.Punch(6.5f);
                if (postFx != null) postFx.SetStrikePulse(1f);
            }
            else if (Snake.Boosting)
            {
                fx.EmitWindStreak(Snake.Head.position, Snake.Forward, dt);
                if (!Snake.InWater) fx.EmitBoostDust(Snake.TailPosition, dt);
            }

            BoundaryWarning = Arena.GetBoundaryProximity(Snake.Head.position);
            CurrentZoneName = WorldZones.GetZoneName(Arena.GetZoneAt(Snake.Head.position));

            if (Levels.Tick(dt, Snake.Head.position))
            {
                EndGame(DeathReason.Collision);
                return;
            }

            if (comboTimer > 0f)
            {
                comboTimer -= dt;
                if (comboTimer <= 0f) Combo = 1;
            }
            Snake.SetFrenzy(FrenzyActive);

            float stepDist = Vector2.Distance(
                new Vector2(Snake.Head.position.x, Snake.Head.position.z),
                new Vector2(lastHeadPos.x, lastHeadPos.z));
            if (stepDist < 12f) DistanceTraveled += stepDist;
            lastHeadPos = Snake.Head.position;

            PreySpawner.CaptureResult capture;
            bool snakeBusy = Snake.IsConstricting || Snake.IsSwallowing;
            float stealthMult = Snake.GetStealthDetectionMultiplier();
            float thermalAmt = Snake.ViperVisionActive ? 1f : 0f;
            food.TickHunt(
                dt,
                Snake.CurrentCaptureBonus,
                out capture,
                snakeBusy,
                ActivePredators,
                stealthMult,
                IsNight,
                Snake.InWater,
                thermalAmt,
                Snake.Style == HuntingStyle.VenomBite);
            if (!snakeBusy) Snake.UpdateMouthForFood(food.NearestFoodPosition);
            if (capture.captured)
            {
                if (capture.appliedVenom && capture.caughtPrey != null)
                {
                    capture.caughtPrey.ApplyVenom(1f + Snake.PerkVenomLevel * 0.45f);
                    fx.VenomBurst(capture.position);
                    if (sound != null) sound.VenomBite();
                    hitstopTimer = 0.04f;
                    if (chase != null) chase.Punch(9f);
                    if (postFx != null) postFx.TriggerImpactFlash(0.50f);
                    LastCatchLabel = "ZEHİR ENJEKTE EDİLDİ — İZİNİ SÜR!";
                    LastCatchTimer = 1.8f;
                }
                else if (capture.needsConstriction)
                {
                    Snake.BeginConstriction(capture);
                    hitstopTimer = 0.042f;
                    if (chase != null) chase.Punch(10f);
                    if (sound != null) sound.Strike();
                    fx.StrikeBurst(capture.position, Snake.Forward);
                    if (postFx != null) postFx.TriggerImpactFlash(0.45f);
                }
                else
                {
                    CollectPrey(capture, capture.wasScavenged, true);
                }
            }

            if (predators != null)
            {
                PredatorSpawner.HitEvent hit;
                bool playerWeak = Snake.Length < 14 || Snake.Hunger < 0.45f || Snake.Stamina < 0.35f;
                predators.Tick(dt, out hit, playerWeak, Snake.IsConstricting, stealthMult, thermalAmt);
                if (hit.counterStrike)
                {
                    Score += 60;
                    if (Score > HighScore)
                    {
                        HighScore = Score;
                        PlayerPrefs.SetInt(HighScoreKey, HighScore);
                    }
                    LastCatchLabel = "KARŞI HAMLE! +60";
                    LastCatchTimer = 1.6f;
                    hitstopTimer = 0.055f;
                    fx.StrikeBurst(hit.position, Snake.Forward);
                    if (postFx != null) postFx.TriggerImpactFlash(0.85f);
                    if (chase != null)
                    {
                        chase.Punch(14f);
                        chase.Shake(0.24f, 0.20f);
                    }
                    if (sound != null) sound.Bonus();
                }
                else if (hit.hitPlayer)
                {
                    if (Snake.IsConstricting) Snake.AbortConstriction(true);
                    Snake.RestoreStamina(-hit.staminaDrain);
                    Snake.ApplyKnockback(hit.knockbackDir * hit.knockbackForce);
                    bool survived = Snake.LoseSegments(hit.segmentDamage);
                    if (sound != null) sound.PlayerHit();
                    if (postFx != null) postFx.FlashCrash();
                    if (chase != null)
                    {
                        chase.Punch(18f);
                        chase.Shake(0.38f, 0.28f);
                    }
                    fx.StrikeBurst(hit.position, -hit.knockbackDir);
                    if (!survived)
                    {
                        EndGame(DeathReason.Predator);
                        return;
                    }
                    LastCatchLabel = "⚠ -" + hit.segmentDamage + " SEGMENT!";
                    LastCatchTimer = 1.5f;
                }
            }
        }

        private void CollectPrey(PreySpawner.CaptureResult capture, bool wasScavenged = false, bool triggerWave = true)
        {
            PreyHunted++;
            if (comboTimer > 0f) Combo = Mathf.Min(maxCombo, Combo + 1);
            if (capture.isGolden) Combo = Mathf.Min(maxCombo, Combo + 1);
            comboTimer = comboWindow;

            Snake.RestoreHunger(capture.hungerRestore);
            if (capture.staminaRestore > 0f) Snake.RestoreStamina(capture.staminaRestore);
            if (capture.bonusBoostSeconds > 0f) Snake.GiveBonusBoost(capture.bonusBoostSeconds);
            Snake.Grow(capture.growth);
            Snake.AddSheddingProgress(0.25f);
            if (triggerWave) Snake.PlayEatWave(EcologyRules.GetBolusStrength(capture.archetype));

            Levels.OnFood(Snake.Head.position);
            bool ambush = Snake.AmbushReady && Snake.StrikeActive;
            int raw = capture.score * Combo + (wasScavenged ? 15 : 0);
            int gained = ambush ? Mathf.RoundToInt(raw * 1.35f) : raw;
            Score += gained;
            if (Score > HighScore)
            {
                HighScore = Score;
                PlayerPrefs.SetInt(HighScoreKey, HighScore);
            }

            string prefix = wasScavenged ? "LEŞ KAPILDI! +" : (ambush ? "PUSU! +" : "+");
            LastCatchLabel = prefix + gained + "  " + capture.label;
            LastCatchTimer = 1.55f;

            fx.PreyCatch(capture.position, capture.archetype);
            if (!Snake.InWater) fx.GrassLeafBurst(capture.position);
            bool heavy = capture.isGolden || capture.archetype == PreyArchetype.Boar;
            hitstopTimer = heavy ? 0.068f : 0.042f;
            if (postFx != null) postFx.TriggerImpactFlash(heavy ? 1.0f : 0.55f);
            chase.Punch(heavy ? 15f : 9f);
            chase.Shake(heavy ? 0.28f : 0.14f, 0.18f);

            if (capture.isGolden) sound.Bonus();
            else sound.Eat();
        }

        private void EndGame(DeathReason reason)
        {
            State = GameState.GameOver;
            LastDeathReason = reason;
            overTime = Time.unscaledTime;
            PlayerPrefs.Save();
            chase.Punch(22f);
            chase.Shake(0.45f, 0.35f);
            postFx.FlashCrash();
            fx.Crash(Snake.Head.position);
            sound.GameOver();
        }

        private void OnApplicationFocus(bool focus)
        {
            if (!focus && State == GameState.Playing) State = GameState.Paused;
        }
    }
}
