namespace Snake3D
{
    /// <summary>
    /// Ayrık çalışma zamanı servis kayıt defteri (Service Locator).
    /// Alt sistemlerin GameManager'a sıkı bağımlılık olmadan güvenli ve sıfır-tahsisli
    /// erişmesini sağlar; sahne kapanışında/hot-reload sırasında güvenle temizlenir.
    /// </summary>
    public static class RuntimeServices
    {
        public static int WorldSeed { get; private set; } = 2026;
        public static bool IsInitialized { get; private set; }

        public static ArenaBuilder Arena { get; private set; }
        public static SnakeController Snake { get; private set; }
        public static EnvironmentManager Environment { get; private set; }
        public static AudioSynth Audio { get; private set; }
        public static ParticleFX FX { get; private set; }
        public static FieldJournal Journal { get; private set; }
        public static TerritoryDenSystem Den { get; private set; }
        public static EcosystemEvents Events { get; private set; }
        public static ApexBossAI Boss { get; private set; }
        public static BroodSystem Brood { get; private set; }
        public static HighlightReplay Replay { get; private set; }

        public static void Register(
            ArenaBuilder arena,
            SnakeController snake,
            EnvironmentManager env,
            AudioSynth audio,
            ParticleFX fx,
            FieldJournal journal,
            TerritoryDenSystem den,
            EcosystemEvents events,
            ApexBossAI boss,
            BroodSystem brood,
            HighlightReplay replay,
            int worldSeed = 2026)
        {
            WorldSeed = worldSeed;
            Arena = arena;
            Snake = snake;
            Environment = env;
            Audio = audio;
            FX = fx;
            Journal = journal;
            Den = den;
            Events = events;
            Boss = boss;
            Brood = brood;
            Replay = replay;
            IsInitialized = true;
        }

        public static void Clear()
        {
            Arena = null;
            Snake = null;
            Environment = null;
            Audio = null;
            FX = null;
            Journal = null;
            Den = null;
            Events = null;
            Boss = null;
            Brood = null;
            Replay = null;
            IsInitialized = false;
        }
    }
}
