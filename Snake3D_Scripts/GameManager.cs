using System.Collections.Generic;
using UnityEngine;

namespace Snake3D
{
    public enum GameState { Ready, Playing, Paused, ChoosingPerk, Journal, PhotoMode, Settings, GameOver }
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
        public GameObject ibexModelPrefab;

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
        public TerritoryDenSystem Den { get { return den; } }
        public EcosystemEvents EcoEvents { get { return ecoEvents; } }
        public ApexBossAI Boss { get { return boss; } }
        public FieldJournal Journal { get { return journal; } }
        public BroodSystem Brood { get { return brood; } }
        public HighlightReplay Replay { get { return replay; } }
        public AudioSynth Sound { get { return sound; } }
        public SensorySenseSystem Sensory { get { return sensory; } }
        public TunnelNetwork Tunnels { get { return tunnels; } }
        public float PhotoExposureOffset { get; set; }
        public ChaseCamera ChaseCam { get { return chase; } }
        public void CloseOverlayToPlay() { if (State == GameState.Settings || State == GameState.Journal) State = GameState.Playing; }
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
        private TerritoryDenSystem den;
        private EcosystemEvents ecoEvents;
        private ApexBossAI boss;
        private FieldJournal journal;
        private BroodSystem brood;
        private HighlightReplay replay;
        private SensorySenseSystem sensory;
        private TunnelNetwork tunnels;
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
            GameSettings.Current.Load();
            journal = new FieldJournal();
            journal.Load();
            replay = new HighlightReplay();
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
            sensory = NewChild<SensorySenseSystem>("SensorySense");
            sensory.Init(Arena);

            tunnels = NewChild<TunnelNetwork>("TunnelNetwork");
            tunnels.Init(Arena);

            food.Init(Arena, Snake, fx.PreyDust, fx.PreyScent, sound.PreyAlert, fx.GrassLeafBurst, rabbitModelPrefab, deerModelPrefab, boarModelPrefab, goldenStagModelPrefab, fx.WaterRipple, frogModelPrefab, pos => fx.PreyScent(pos, false, true), fx.InjuryDrop, ibexModelPrefab, pos => sensory.EmitThermalFootprint(pos, 9f * (1f + Snake.PerkStealthLevel * 0.6f)), (pos, urgent) => sensory.EmitVibration(pos, urgent ? 13f : 7.5f, urgent, false));

            predators = NewChild<PredatorSpawner>("Predators");
            predators.Init(Arena, Snake, food.Spawner, fx.PreyDust, sound.PredatorGrowl, wolfModelPrefab, cougarModelPrefab, bearModelPrefab);

            skyFlock = NewChild<SkyFlock>("SkyFlock");
            skyFlock.Init(Arena);

            den = NewChild<TerritoryDenSystem>("TerritoryDen");
            den.Init(Arena);

            ecoEvents = NewChild<EcosystemEvents>("EcosystemEvents");
            ecoEvents.Init(
                Arena,
                (start, end) => { if (food != null) food.SpawnMigrationWave(start, end); },
                msg =>
                {
                    LastCatchLabel = msg;
                    LastCatchTimer = 2.8f;
                    if (sound != null) sound.PushSubtitlePlain(msg, 2.8f);
                },
                () => { if (sound != null) sound.WorldEventCue(); });

            boss = NewChild<ApexBossAI>("ApexBoss");
            boss.Init(Arena, () =>
            {
                if (sound != null)
                {
                    sound.BossRoar();
                    if (Snake != null && Snake.Head != null)
                        sound.PushSubtitle(boss.ActiveName + " kükredi!", boss.Position, Snake.Head.position, Snake.Forward, 3.0f);
                }
            }, fx.PreyDust);

            brood = NewChild<BroodSystem>("BroodSystem");
            brood.Init(Arena);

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

            RuntimeServices.Register(Arena, Snake, env, sound, fx, journal, den, ecoEvents, boss, brood, replay);

            Restart();
            State = GameState.Ready;
        }

        private void OnDestroy()
        {
            RuntimeServices.Clear();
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
            if (den != null) den.ResetDen();
            if (ecoEvents != null) ecoEvents.ResetEvents();
            if (boss != null) boss.ResetBoss();
            if (brood != null) brood.ResetBrood();
            if (sensory != null) sensory.ResetAll();
            if (tunnels != null) tunnels.ResetNetwork();
            if (sound != null) sound.SetCaveMuffle(false);
            PhotoExposureOffset = 0f;
            if (replay != null) replay.Reset();
            if (journal != null) journal.BeginRun();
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
            if (InputReader.WorldEventTogglePressed() && ecoEvents != null) ecoEvents.CycleWorldEvent();
            if (InputReader.SkinTogglePressed() && Snake != null) Snake.CycleSkin();
            if (InputReader.MutePressed()) ToggleMute();

            if (InputReader.JournalTogglePressed())
            {
                if (State == GameState.Playing) State = GameState.Journal;
                else if (State == GameState.Journal) State = GameState.Playing;
                return;
            }
            if (InputReader.SettingsTogglePressed())
            {
                if (State == GameState.Playing || State == GameState.Paused) State = GameState.Settings;
                else if (State == GameState.Settings) State = GameState.Playing;
                return;
            }
            if (InputReader.PhotoModePressed())
            {
                if (State == GameState.Playing)
                {
                    chase.TogglePhotoMode();
                    State = GameState.PhotoMode;
                    return;
                }
                if (State == GameState.PhotoMode)
                {
                    chase.TogglePhotoMode();
                    State = GameState.Playing;
                    return;
                }
            }

            bool playing = State == GameState.Playing;
            if (playing && InputReader.ViperVisionPressed()) Snake.ToggleViperVision();
            if (playing && InputReader.VenomModeTogglePressed()) Snake.ToggleHuntingStyle();
            if (playing && InputReader.PerchTogglePressed()) Snake.TogglePerch();
            if (playing && InputReader.TunnelTransitPressed() && tunnels != null && !tunnels.InTunnel)
            {
                int shIdx = Arena != null ? Arena.FindNearestRockyShelterIndex(Snake.Head.position, 8.5f) : -1;
                if (shIdx >= 0 && tunnels.TryBeginTransit(shIdx, Snake.Head.position))
                {
                    if (Snake.IsConstricting) Snake.AbortConstriction(true);
                    if (sound != null) { sound.TunnelRumble(); sound.SetCaveMuffle(true); }
                    LastCatchLabel = "YERALTI TÜNELİNE GİRİLDİ...";
                    LastCatchTimer = 1.6f;
                }
            }
            if (playing && InputReader.BroodTogglePressed() && brood != null)
            {
                bool atDen = den != null && den.HasClaimedDen && (Snake.Head.position - den.DenPosition).sqrMagnitude < 10f * 10f;
                if (atDen && Snake.Length >= 10 && brood.ActiveCount < BroodSystem.MaxBroodlings && brood.TryHatch(den.DenPosition))
                {
                    LastCatchLabel = "★ YAVRU YILAN ÇIKTI! (" + brood.ActiveCount + "/" + BroodSystem.MaxBroodlings + ")";
                    LastCatchTimer = 2.4f;
                    if (sound != null) sound.DenPing();
                }
                else if (brood.ActiveCount > 0)
                {
                    LastCatchLabel = brood.ToggleMode();
                    LastCatchTimer = 1.8f;
                }
                else
                {
                    LastCatchLabel = "Yavru için Boy >= 10 ile Ana Yuva'da [B]";
                    LastCatchTimer = 2.0f;
                }
            }
            if (playing && InputReader.InteractPressed())
            {
                int shelterIdx = Arena != null ? Arena.FindNearestRockyShelterIndex(Snake.Head.position, 8.0f) : -1;
                if (Snake.SheddingReady && shelterIdx >= 0)
                {
                    if (den != null && !den.HasClaimedDen) den.ClaimDenAt(shelterIdx);
                    if (Snake.IsConstricting) Snake.AbortConstriction(true);
                    State = GameState.ChoosingPerk;
                    return;
                }
                if (shelterIdx >= 0 && den != null)
                {
                    den.ClaimDenAt(shelterIdx);
                    if (sound != null) sound.DenPing();
                    LastCatchLabel = "ANA YUVA KURULDU!";
                    LastCatchTimer = 2.0f;
                }
                else if (den != null && den.HasClaimedDen)
                {
                    LastCatchLabel = den.PingDen(Snake.Head.position);
                    LastCatchTimer = 2.2f;
                    if (sound != null) sound.DenPing();
                }
            }
            if (sound != null) sound.Tick(Time.unscaledDeltaTime, playing && Snake.Boosting, playing ? InputReader.Turn() : 0f);
            if (sound != null && env != null)
            {
                float waterNear = Snake.InWater ? 1f : (WorldZones.IsNearRiverBank(Snake.Head.position, Arena.HalfSize, 12f) ? 0.65f : 0f);
                float windStr = ecoEvents != null ? ecoEvents.EventWindStrength : 0f;
                sound.TickAtmosphere(Time.unscaledDeltaTime, env.RainIntensity, env.IsNight, playing && predators != null ? predators.NearestThreatTension : 0f, waterNear, windStr);
            }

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
                Arena.Tick(Snake.Head.position, ecoEvents != null ? ecoEvents.EventWindStrength : 0f);
                if (env != null) Arena.SetRainWetness(env.RainIntensity);
            }
            if (env != null)
            {
                env.SetThermalOverride(thermal);
                if (ecoEvents != null) env.SetWorldEventModifiers(ecoEvents.EventFogMultiplier, ecoEvents.EventHeatFactor);
                env.Tick(dt);
            }
            if (postFx != null) postFx.Tick(dt, playing && Snake.Boosting, playing && Snake.StrikeActive, thermal, State == GameState.PhotoMode, tunnels != null && tunnels.InTunnel, PhotoExposureOffset);
            if (sensory != null && State != GameState.Paused && State != GameState.ChoosingPerk && State != GameState.Journal && State != GameState.Settings)
                sensory.Tick(dt, thermal > 0.5f);
            if (State != GameState.Paused && State != GameState.ChoosingPerk && State != GameState.Journal && State != GameState.Settings && State != GameState.PhotoMode && fx != null && Snake != null && Snake.Head != null)
            {
                float rainAmt = env != null ? env.RainIntensity : 0f;
                fx.SetSensoryState(thermal > 0.5f ? 1f : Mathf.Clamp01(scentRevealTimer), rainAmt);
                fx.EmitRain(Snake.Head.position, dt, rainAmt);
                fx.Tick(dt, Snake.Head.position);
            }
            if (State != GameState.Paused && State != GameState.ChoosingPerk && State != GameState.Journal && State != GameState.Settings && State != GameState.PhotoMode && skyFlock != null && Snake != null && Snake.Head != null)
                skyFlock.Tick(dt, Snake.Head.position, ecoEvents != null ? ecoEvents.NearestCarcassPos : Vector3.zero, ecoEvents != null && ecoEvents.HasActiveCarcass);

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
                case GameState.Journal:
                case GameState.Settings:
                    if (InputReader.PausePressed()) State = GameState.Playing;
                    break;
                case GameState.PhotoMode:
                    float zoom = 0f;
                    if (InputReader.ViperVisionPressed()) zoom = 0.5f;
                    if (chase != null) chase.TickPhotoMode(Time.unscaledDeltaTime, InputReader.Turn(), InputReader.VerticalAxis(), InputReader.Boost() ? 1f : zoom);
                    if (InputReader.PausePressed()) { chase.TogglePhotoMode(); State = GameState.Playing; }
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
            if (tunnels != null && tunnels.InTunnel)
            {
                bool justExited;
                tunnels.Tick(dt, Snake, out justExited);
                if (justExited)
                {
                    if (sound != null) sound.SetCaveMuffle(false);
                    LastCatchLabel = "MAĞARADAN ÇIKTIN — PUSU HAZIR!";
                    LastCatchTimer = 2.0f;
                }
                return;
            }

            float rainAmt = env != null ? env.RainIntensity : 0f;
            float heatMul = ecoEvents != null ? (1f + ecoEvents.EventHeatFactor * 0.45f) : 1f;
            string bKey = Levels != null ? Levels.CurrentBiomeKey : "forest";
            if (!Snake.Tick(dt, InputReader.Turn(), InputReader.Boost(), rainAmt, heatMul, bKey))
            {
                EndGame(Snake.Starved ? DeathReason.Starved : DeathReason.Collision);
                return;
            }
            Snake.TickMetabolism(dt, NearRockyShelter, IsNight, rainAmt, ecoEvents != null ? ecoEvents.EventHeatFactor : 0f, bKey);
            if (Snake.Wetness > 0.35f && !Snake.InWater) fx.EmitWetTrail(Snake.TailPosition, dt);
            if (replay != null && journal != null)
                replay.Record(dt, journal.RunDuration, Snake.Head.position, food.NearestFoodPosition, true);

            if (journal != null)
            {
                journal.RecordTrailSample(Snake.Head.position, Arena.HalfSize, dt, Snake.Length);
                journal.UpdateDominance(den != null && den.HasClaimedDen, boss != null ? boss.BossesDefeatedThisRun : 0, brood != null ? brood.ActiveCount : 0, PreyHunted);
            }
            if (brood != null)
                brood.Tick(dt, Snake.Head.position, Snake.Forward, den != null ? den.DenPosition : Vector3.zero, den != null && den.HasClaimedDen, ActivePrey, ActivePredators, msg => { LastCatchLabel = msg; LastCatchTimer = 2.2f; });
            if (den != null)
                den.Tick(dt, Snake.Head.position, Snake, msg => { LastCatchLabel = msg; LastCatchTimer = 2.4f; }, () => { if (sound != null) sound.DenPing(); }, brood != null ? brood.GetDenTheftSlowdown() : 1f);
            if (ecoEvents != null)
            {
                ecoEvents.Tick(dt, Snake.Head.position, den != null ? den.DenPosition : Vector3.zero, den != null && den.HasClaimedDen);
                Arena.SetWaterLevelOffset(ecoEvents.EventWaterOffset);
                if (ecoEvents.EventWindStrength > 0.25f) fx.EmitWindStreak(Snake.Head.position, Vector3.right, dt);

                float cHunger;
                int cScore;
                if (ecoEvents.TryConsumeCarcass(Snake.Head.position, 1.8f + Snake.headRadius, out cHunger, out cScore))
                {
                    Snake.RestoreHunger(cHunger);
                    if (cScore == 10) Snake.TriggerNausea(10f); // Eski/talan edilmiş leş mide bulantısı yapar!
                    Score += cScore;
                    Snake.PlayEatWave(0.45f);
                    if (sound != null) sound.Eat();
                    LastCatchLabel = cScore == 10 ? "ESKİ LEŞ — BULANTI! +" + cScore : "LEŞ TÜKETİLDİ +" + cScore;
                    LastCatchTimer = 1.6f;
                }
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
                if (sensory != null) sensory.EmitVibration(Snake.Head.position, 10f, false, true);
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
                predators.Tick(
                    dt,
                    out hit,
                    playerWeak,
                    Snake.IsConstricting,
                    stealthMult,
                    thermalAmt,
                    ecoEvents != null ? ecoEvents.NearestCarcassPos : Vector3.zero,
                    ecoEvents != null && ecoEvents.HasActiveCarcass,
                    GameSettings.Current.PredatorSpeedMult,
                    fx.InjuryDrop);
                if (journal != null)
                {
                    var activePreds = predators.ActivePredators;
                    for (int pi = 0; pi < activePreds.Count; pi++)
                    {
                        if (!activePreds[pi].Active) continue;
                        if (activePreds[pi].IsDangerous)
                        {
                            journal.RecordPredatorEncounter(activePreds[pi].Archetype);
                            if (sensory != null && activePreds[pi].CurrentState == PredatorAI.State.Pounce)
                            {
                                sensory.EmitVibration(activePreds[pi].Position, 14f, true, false);
                                journal.RecordSensorySample(activePreds[pi].Position, Arena.HalfSize);
                            }
                        }
                    }
                }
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

            // Çoklu Bölge Bossu aktivasyonu ve çatışması (1: Kaya Pençe, 2: Kara Gölge Kaya Pitonu)
            if (boss != null)
            {
                if (!boss.Spawned && !boss.AllBossesDefeated)
                {
                    if (boss.BossesDefeatedThisRun == 0 && (PreyHunted >= 5 || Score >= 350 || Snake.Length >= 14))
                    {
                        boss.ActivateBoss(ApexBossAI.BossKind.RidgeBear);
                        if (journal != null) journal.AddTimelineEvent("1. Boss: Kaya Pençe");
                        LastCatchLabel = "⚠ KADİM BOSS UYANDI: KAYA PENÇE!";
                        LastCatchTimer = 3.2f;
                    }
                    else if (boss.BossesDefeatedThisRun == 1 && (PreyHunted >= 10 || Score >= 900))
                    {
                        boss.ActivateBoss(ApexBossAI.BossKind.ColossalPython);
                        if (journal != null) journal.AddTimelineEvent("2. Boss: Kara Gölge");
                        LastCatchLabel = "⚠ 2. BOSS UYANDI: KARA GÖLGE (KAYA PİTONU)!";
                        LastCatchTimer = 3.4f;
                    }
                }
                if (boss.Spawned && !boss.Defeated)
                {
                    boss.SetThermalHighlight(thermalAmt);
                    Vector3 bKnock;
                    int bRes = boss.Tick(dt, Snake, out bKnock);
                    if (bRes == 1)
                    {
                        if (Snake.IsConstricting) Snake.AbortConstriction(true);
                        Snake.RestoreStamina(-0.45f);
                        Snake.ApplyKnockback(bKnock * 16f);
                        bool survived = Snake.LoseSegments(4);
                        if (sound != null) sound.PlayerHit();
                        if (postFx != null) postFx.FlashCrash();
                        if (chase != null) { chase.Punch(20f); chase.Shake(0.42f, 0.34f); }
                        if (journal != null) journal.RecordBossEncounter(false);
                        if (!survived) { EndGame(DeathReason.Predator); return; }
                        LastCatchLabel = "⚠ " + boss.ActiveName + " DARBESİ! -4 SEGMENT";
                        LastCatchTimer = 1.8f;
                    }
                    else if (bRes == 2)
                    {
                        Score += 150;
                        hitstopTimer = 0.06f;
                        if (sound != null) sound.Bonus();
                        if (postFx != null) postFx.TriggerImpactFlash(0.9f);
                        if (chase != null) { chase.Punch(16f); chase.Shake(0.30f, 0.24f); }
                        fx.StrikeBurst(boss.Position + Vector3.up * 1.4f, Snake.Forward);
                        if (journal != null) journal.RecordBossEncounter(false);
                        LastCatchLabel = "BOSS ZIRHI KIRILDI! +150";
                        LastCatchTimer = 2.0f;
                    }
                    else if (bRes == 3)
                    {
                        bool isSecond = boss.ActiveKind == ApexBossAI.BossKind.ColossalPython;
                        int reward = isSecond ? 750 : 600;
                        string shortName = isSecond ? "KARA GÖLGE" : "KAYA PENÇE";
                        Score += reward;
                        if (Score > HighScore) { HighScore = Score; PlayerPrefs.SetInt(HighScoreKey, HighScore); }
                        Snake.AddSheddingProgress(1f);
                        if (sound != null) sound.ShedComplete();
                        if (postFx != null) postFx.TriggerImpactFlash(1.0f);
                        if (chase != null) { chase.Punch(24f); chase.Shake(0.48f, 0.42f); }
                        fx.Golden(boss.Position + Vector3.up * 1.6f);
                        if (ecoEvents != null) ecoEvents.SpawnCarcass(boss.Position, 1.35f);
                        if (journal != null) { journal.RecordBossEncounter(true); journal.AddTimelineEvent(shortName + " Yenildi!"); }
                        if (replay != null) replay.CommitHighlightIfBetter(reward, shortName + " Zaferi!");
                        LastCatchLabel = "★ " + shortName + " YENİLDİ! +" + reward;
                        LastCatchTimer = 3.8f;
                    }
                }
            }
        }

        private void CollectPrey(PreySpawner.CaptureResult capture, bool wasScavenged = false, bool triggerWave = true)
        {
            PreyHunted++;
            if (comboTimer > 0f) Combo = Mathf.Min(maxCombo, Combo + 1);
            if (capture.isGolden) Combo = Mathf.Min(maxCombo, Combo + 1);
            comboTimer = comboWindow;

            if (Snake.Hunger >= 0.80f && den != null) den.AddCarriedRation();
            Snake.RestoreHunger(capture.hungerRestore);
            if (capture.staminaRestore > 0f) Snake.RestoreStamina(capture.staminaRestore);
            if (capture.bonusBoostSeconds > 0f) Snake.GiveBonusBoost(capture.bonusBoostSeconds);
            Snake.Grow(capture.growth);
            Snake.AddSheddingProgress(0.25f);
            if (triggerWave) Snake.PlayEatWave(EcologyRules.GetBolusStrength(capture.archetype));

            Levels.OnFood(Snake.Head.position);
            if (journal != null)
            {
                int biomeIdx = Mathf.Clamp((Levels.CurrentLevelNumber - 1) % 4, 0, 3);
                journal.RecordPreyKill(capture.archetype, wasScavenged, !triggerWave, biomeIdx, capture.position, Arena.HalfSize);
            }
            if (ecoEvents != null && !wasScavenged && PreyHunted % 2 == 0)
                ecoEvents.SpawnCarcass(capture.position, capture.archetype == PreyArchetype.Boar ? 1.25f : 0.9f);

            bool ambush = (Snake.AmbushReady || (tunnels != null && tunnels.ExitAmbushActive)) && Snake.StrikeActive;
            bool downhill = Snake.DownhillMomentum;
            int raw = capture.score * Combo + (wasScavenged ? 15 : 0);
            float mult = (ambush ? 1.35f : 1f) * (downhill ? 1.40f : 1f);
            int gained = Mathf.RoundToInt(raw * mult);
            Score += gained;
            if (Score > HighScore)
            {
                HighScore = Score;
                PlayerPrefs.SetInt(HighScoreKey, HighScore);
            }

            string prefix = wasScavenged ? "LEŞ KAPILDI! +" : (downhill ? "YAMAÇ PUSU! +" : (ambush ? "PUSU! +" : "+"));
            LastCatchLabel = prefix + gained + "  " + capture.label;
            LastCatchTimer = 1.55f;
            if (replay != null) replay.CommitHighlightIfBetter(gained, capture.label + " Avı (+" + gained + ")");
            if (capture.isGolden && journal != null) journal.AddTimelineEvent("Altın Geyik Avlandı!");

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
            if (journal != null) journal.FinishRun(Snake.Length);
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
