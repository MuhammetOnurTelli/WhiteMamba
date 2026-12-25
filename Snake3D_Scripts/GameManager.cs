using UnityEngine;

namespace Snake3D
{
    public enum GameState { Ready, Playing, Paused, GameOver }

    /// <summary>
    /// Gerçekçi PBR Snake3D sahnesini kurar: arena, HDRI ortam, URP post-processing,
    /// organik yılan, taranmış meyveler, tehlikeler, parçacıklar, ses ve modern HUD.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        [Header("Arena")]
        public float arenaHalfSize = 20f;
        public bool obstacles = true;

        [Header("Skor")]
        public float comboWindow = 4f;
        public int maxCombo = 5;

        [Header("İsteğe bağlı özel 3D modeller (+Z ileri, Collider'sız)")]
        public GameObject headModelPrefab;
        public GameObject foodModelPrefab;
        public GameObject goldenModelPrefab;
        public GameObject rockModelPrefab;
        public GameObject hazardModelPrefab;

        private const string HighScoreKey = "Snake3D.HighScore";

        public GameState State { get; private set; }
        public SnakeController Snake { get; private set; }
        public Levels Levels { get; private set; }
        public int Score { get; private set; }
        public int HighScore { get; private set; }
        public int Combo { get; private set; }
        public bool Muted { get { return sound != null && sound.Muted; } }
        public void ToggleMute() { if (sound != null) sound.ToggleMute(); }

        private FoodSpawner food;
        private ChaseCamera chase;
        private EnvironmentManager env;
        private PostProcessSetup postFx;
        private ParticleFX fx;
        private AudioSynth sound;
        private float comboTimer;
        private float overTime;

        public void TogglePause()
        {
            if (State == GameState.Playing) State = GameState.Paused;
            else if (State == GameState.Paused) State = GameState.Playing;
        }

        private void Awake()
        {
            HighScore = PlayerPrefs.GetInt(HighScoreKey, 0);

            var arena = NewChild<ArenaBuilder>("Arena");
            arena.Build(arenaHalfSize, obstacles, rockModelPrefab);

            env = NewChild<EnvironmentManager>("Environment");
            env.Init(null);

            Snake = NewChild<SnakeController>("Snake");
            Snake.Init(arena, headModelPrefab);

            food = NewChild<FoodSpawner>("Food");
            food.Init(arena, Snake, foodModelPrefab, goldenModelPrefab);

            Camera cam = Camera.main;
            if (cam == null)
            {
                var go = new GameObject("Main Camera") { tag = "MainCamera" };
                cam = go.AddComponent<Camera>();
            }
            chase = cam.GetComponent<ChaseCamera>();
            if (chase == null) chase = cam.gameObject.AddComponent<ChaseCamera>();
            chase.Init(Snake, arena);

            postFx = NewChild<PostProcessSetup>("PostProcessing");
            postFx.Init(cam);

            if (FindAnyObjectByType<AudioListener>(FindObjectsInactive.Exclude) == null)
                cam.gameObject.AddComponent<AudioListener>();

            sound = NewChild<AudioSynth>("Audio");
            sound.Init();

            fx = NewChild<ParticleFX>("FX");
            fx.Init(arenaHalfSize);

            Levels = NewChild<Levels>("Levels");
            Levels.Init(arena, env, fx, hazardModelPrefab);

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
            comboTimer = 0f;
            Snake.ResetSnake();
            food.ResetFood();
            chase.Snap();
            fx.Clear();
            Levels.ResetLevels();
            State = GameState.Playing;
        }

        private void Update()
        {
            if (InputReader.CameraTogglePressed()) chase.Toggle();
            if (InputReader.MutePressed()) ToggleMute();

            bool playing = State == GameState.Playing;
            sound.Tick(Time.unscaledDeltaTime, playing && Snake.Boosting, playing ? InputReader.Turn() : 0f);

            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            env.Tick(dt);
            postFx.Tick(dt, playing && Snake.Boosting);
            if (State != GameState.Paused) fx.Tick(dt);

            switch (State)
            {
                case GameState.Ready:
                    Snake.UpdateMouthForFood(food.NearestFoodPosition);
                    if (InputReader.ConfirmPressed()) State = GameState.Playing;
                    break;
                case GameState.Paused:
                    if (InputReader.PausePressed()) State = GameState.Playing;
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
            if (!Snake.Tick(dt, InputReader.Turn(), InputReader.Boost()))
            {
                EndGame();
                return;
            }

            if (Snake.Boosting) fx.EmitBoostDust(Snake.TailPosition, dt);
            Snake.UpdateMouthForFood(food.NearestFoodPosition);

            if (Levels.Tick(dt, Snake.Head.position))
            {
                EndGame();
                return;
            }

            if (comboTimer > 0f)
            {
                comboTimer -= dt;
                if (comboTimer <= 0f) Combo = 1;
            }

            bool ateFood, ateGolden;
            food.Tick(dt, out ateFood, out ateGolden);
            if (ateFood) Collect(10, 2, false);
            if (ateGolden) Collect(50, 3, true);
        }

        private void Collect(int points, int growth, bool isGolden)
        {
            if (comboTimer > 0f) Combo = Mathf.Min(maxCombo, Combo + 1);
            if (isGolden)
            {
                Combo = Mathf.Min(maxCombo, Combo + 1);
                Snake.GiveBonusBoost(3f);
            }
            comboTimer = comboWindow;
            Levels.OnFood(Snake.Head.position);
            Score += points * Combo;
            if (Score > HighScore)
            {
                HighScore = Score;
                PlayerPrefs.SetInt(HighScoreKey, HighScore);
            }
            if (isGolden) fx.Golden(Snake.Head.position);
            else fx.Food(Snake.Head.position);
            Snake.Grow(growth);
            Snake.PlayEatWave();
            chase.Punch(isGolden ? 14f : 7f);
            if (isGolden) sound.Bonus();
            else sound.Eat();
        }

        private void EndGame()
        {
            State = GameState.GameOver;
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
