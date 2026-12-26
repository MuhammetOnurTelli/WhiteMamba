using System;
using System.Collections.Generic;
using UnityEngine;

namespace Snake3D
{
    /// <summary>
    /// Havuzlanmış yaban hayvanı yöneticisi: tavşan, geyik, yaban domuzu ve nadir altın geyik.
    /// Tüm nesneler tekrar kullanılır (sıfır runtime Instantiate/Destroy).
    /// </summary>
    public class PreySpawner : MonoBehaviour
    {
        public struct CaptureResult
        {
            public bool captured;
            public PreyArchetype archetype;
            public string label;
            public Vector3 position;
            public int score;
            public int growth;
            public float hungerRestore;
            public float bonusBoostSeconds;
            public bool isGolden;
            public Color color;
        }

        public int activeTarget = 16;
        public float goldenLifetime = 18f;
        public Vector2 goldenDelay = new Vector2(18f, 30f);

        public IReadOnlyList<PreyAI> ActivePrey { get { return activeList; } }
        public Vector3 NearestPreyPosition { get; private set; }
        public PreyAI GoldenPrey { get; private set; }

        private ArenaBuilder arena;
        private SnakeController snake;
        private Action<Vector3> dustCallback;

        private readonly List<PreyAI> rabbitPool = new List<PreyAI>();
        private readonly List<PreyAI> deerPool = new List<PreyAI>();
        private readonly List<PreyAI> boarPool = new List<PreyAI>();
        private PreyAI goldenInstance;
        private readonly List<PreyAI> activeList = new List<PreyAI>(24);

        private float goldenTimer;
        private float refillTimer;

        private static readonly PreySpec RabbitSpec = new PreySpec
        {
            archetype = PreyArchetype.Rabbit,
            label = "Tavşan",
            baseSpeed = 3.6f,
            fleeSpeed = 7.4f,
            detectRadius = 11.5f,
            captureRadius = 0.72f,
            turnRate = 6.5f,
            scale = 0.95f,
            score = 15,
            growth = 1,
            hungerRestore = 0.22f,
            bonusBoostSeconds = 0f,
            isGolden = false,
            canCharge = false,
            primaryColor = new Color(0.76f, 0.70f, 0.62f),
            accentColor = new Color(0.95f, 0.90f, 0.86f),
            blipColor = new Color(0.86f, 0.95f, 0.88f)
        };

        private static readonly PreySpec DeerSpec = new PreySpec
        {
            archetype = PreyArchetype.Deer,
            label = "Geyik",
            baseSpeed = 4.2f,
            fleeSpeed = 8.6f,
            detectRadius = 15.5f,
            captureRadius = 0.92f,
            turnRate = 5.2f,
            scale = 1.05f,
            score = 25,
            growth = 2,
            hungerRestore = 0.34f,
            bonusBoostSeconds = 0f,
            isGolden = false,
            canCharge = false,
            primaryColor = new Color(0.62f, 0.42f, 0.24f),
            accentColor = new Color(0.92f, 0.86f, 0.76f),
            blipColor = new Color(0.45f, 0.95f, 0.62f)
        };

        private static readonly PreySpec BoarSpec = new PreySpec
        {
            archetype = PreyArchetype.Boar,
            label = "Yaban Domuzu",
            baseSpeed = 3.8f,
            fleeSpeed = 7.9f,
            detectRadius = 13.0f,
            captureRadius = 0.98f,
            turnRate = 4.8f,
            scale = 1.12f,
            score = 45,
            growth = 3,
            hungerRestore = 0.48f,
            bonusBoostSeconds = 0.8f,
            isGolden = false,
            canCharge = true,
            primaryColor = new Color(0.32f, 0.24f, 0.20f),
            accentColor = new Color(0.86f, 0.76f, 0.62f),
            blipColor = new Color(1.0f, 0.56f, 0.28f)
        };

        private static readonly PreySpec GoldenStagSpec = new PreySpec
        {
            archetype = PreyArchetype.GoldenStag,
            label = "Altın Geyik",
            baseSpeed = 5.0f,
            fleeSpeed = 9.8f,
            detectRadius = 16.5f,
            captureRadius = 1.15f,
            turnRate = 5.5f,
            scale = 1.25f,
            score = 100,
            growth = 4,
            hungerRestore = 0.75f,
            bonusBoostSeconds = 3.5f,
            isGolden = true,
            canCharge = false,
            primaryColor = new Color(1.0f, 0.78f, 0.18f),
            accentColor = new Color(1.0f, 0.93f, 0.55f),
            blipColor = new Color(1.0f, 0.84f, 0.22f)
        };

        public void Init(
            ArenaBuilder arenaRef,
            SnakeController snakeRef,
            Action<Vector3> onDust,
            GameObject rabbitPrefab = null,
            GameObject deerPrefab = null,
            GameObject boarPrefab = null,
            GameObject goldenStagPrefab = null)
        {
            arena = arenaRef;
            snake = snakeRef;
            dustCallback = onDust;

            Preallocate(rabbitPool, PreyArchetype.Rabbit, RabbitSpec, 10, rabbitPrefab);
            Preallocate(deerPool, PreyArchetype.Deer, DeerSpec, 8, deerPrefab);
            Preallocate(boarPool, PreyArchetype.Boar, BoarSpec, 6, boarPrefab);

            goldenInstance = NewUnit("GoldenStag", PreyArchetype.GoldenStag, GoldenStagSpec, goldenStagPrefab);
            goldenInstance.Deactivate();
            GoldenPrey = goldenInstance;
        }

        private void Preallocate(List<PreyAI> pool, PreyArchetype type, PreySpec spec, int count, GameObject prefab)
        {
            for (int i = 0; i < count; i++)
            {
                var unit = NewUnit(type + "_" + i, type, spec, prefab);
                unit.Deactivate();
                pool.Add(unit);
            }
        }

        private PreyAI NewUnit(string goName, PreyArchetype type, PreySpec spec, GameObject prefab)
        {
            var go = new GameObject(goName);
            go.transform.SetParent(transform, false);
            var ai = go.AddComponent<PreyAI>();
            ai.BuildVisual(type, spec, prefab, dustCallback);
            return ai;
        }

        public void ResetWildlife()
        {
            activeList.Clear();
            foreach (var p in rabbitPool) p.Deactivate();
            foreach (var p in deerPool) p.Deactivate();
            foreach (var p in boarPool) p.Deactivate();
            if (goldenInstance != null) goldenInstance.Deactivate();

            goldenTimer = UnityEngine.Random.Range(goldenDelay.x, goldenDelay.y);
            refillTimer = 0f;

            // Başlangıç ekosistemini doldur (en az biri yılana yakın görüş alanında başlasın).
            TrySpawnFrom(rabbitPool, true);
            TrySpawnFrom(deerPool, true);
            for (int i = 0; i < activeTarget - 2; i++)
                SpawnRandom(false);

            UpdateNearest();
        }

        public void Tick(float dt, float strikeCaptureBonus, out CaptureResult capture)
        {
            capture = default(CaptureResult);
            Vector3 headPos = snake.Head.position;
            Vector3 headFwd = snake.Forward;

            for (int i = activeList.Count - 1; i >= 0; i--)
            {
                PreyAI prey = activeList[i];
                if (!prey.Alive)
                {
                    activeList.RemoveAt(i);
                    continue;
                }

                bool stillAlive = prey.Tick(dt, headPos, headFwd);
                if (!stillAlive)
                {
                    activeList.RemoveAt(i);
                    if (prey.Spec.isGolden)
                        goldenTimer = UnityEngine.Random.Range(goldenDelay.x, goldenDelay.y);
                    continue;
                }

                Vector3 d = prey.Position - headPos;
                d.y = 0f;
                float catchR = prey.Spec.captureRadius + snake.headRadius + strikeCaptureBonus;
                if (!capture.captured && d.sqrMagnitude < catchR * catchR)
                {
                    capture = new CaptureResult
                    {
                        captured = true,
                        archetype = prey.Archetype,
                        label = prey.Spec.label,
                        position = prey.Position + Vector3.up * 0.6f,
                        score = prey.Spec.score,
                        growth = prey.Spec.growth,
                        hungerRestore = prey.Spec.hungerRestore,
                        bonusBoostSeconds = prey.Spec.bonusBoostSeconds,
                        isGolden = prey.Spec.isGolden,
                        color = prey.Spec.blipColor
                    };
                    prey.Deactivate();
                    activeList.RemoveAt(i);
                    if (capture.isGolden)
                        goldenTimer = UnityEngine.Random.Range(goldenDelay.x, goldenDelay.y);
                }
            }

            // Nadir altın geyik döngüsü
            if (goldenInstance != null && !goldenInstance.Alive)
            {
                goldenTimer -= dt;
                if (goldenTimer <= 0f)
                {
                    Vector3 pos;
                    if (TryFindSpawnPos(false, out pos))
                    {
                        goldenInstance.Activate(arena, pos, goldenLifetime);
                        activeList.Add(goldenInstance);
                    }
                    else
                    {
                        goldenTimer = 2f;
                    }
                }
            }

            // Ekosistemi canlı tut
            refillTimer -= dt;
            if (refillTimer <= 0f)
            {
                refillTimer = 0.85f;
                if (activeList.Count < activeTarget)
                    SpawnRandom(false);
            }

            UpdateNearest();
        }

        private void SpawnRandom(bool closeToSnake)
        {
            float roll = UnityEngine.Random.value;
            if (roll < 0.44f) TrySpawnFrom(rabbitPool, closeToSnake);
            else if (roll < 0.78f) TrySpawnFrom(deerPool, closeToSnake);
            else TrySpawnFrom(boarPool, closeToSnake);
        }

        private void TrySpawnFrom(List<PreyAI> pool, bool closeToSnake)
        {
            for (int i = 0; i < pool.Count; i++)
            {
                if (!pool[i].Alive)
                {
                    Vector3 pos;
                    if (TryFindSpawnPos(closeToSnake, out pos))
                    {
                        pool[i].Activate(arena, pos, 0f);
                        activeList.Add(pool[i]);
                    }
                    return;
                }
            }
        }

        private bool TryFindSpawnPos(bool closeToSnake, out Vector3 result)
        {
            float limit = arena.HalfSize - 6.5f;
            Vector3 head = snake.Head.position;

            for (int attempt = 0; attempt < 40; attempt++)
            {
                Vector3 candidate;
                if (closeToSnake)
                {
                    float ang = UnityEngine.Random.Range(-0.9f, 0.9f);
                    float dist = UnityEngine.Random.Range(10f, 20f);
                    Vector3 dir = Quaternion.Euler(0f, ang * Mathf.Rad2Deg, 0f) * snake.Forward;
                    candidate = head + dir * dist;
                    candidate.x = Mathf.Clamp(candidate.x, -limit, limit);
                    candidate.z = Mathf.Clamp(candidate.z, -limit, limit);
                }
                else
                {
                    candidate = new Vector3(
                        UnityEngine.Random.Range(-limit, limit),
                        0f,
                        UnityEngine.Random.Range(-limit, limit));
                }

                if (arena.IsBlocked(candidate, 1.5f)) continue;
                if (WorldZones.IsInRiver(candidate, arena.HalfSize)) continue;
                if (!closeToSnake && (candidate - head).sqrMagnitude < 14f * 14f) continue;
                if (snake.IsNear(new Vector3(candidate.x, 0.46f, candidate.z), 2.5f)) continue;

                result = candidate;
                return true;
            }

            result = Vector3.zero;
            return false;
        }

        private void UpdateNearest()
        {
            float best = float.MaxValue;
            Vector3 bestPos = snake.Head.position + snake.Forward * 10f;
            Vector3 head = snake.Head.position;
            for (int i = 0; i < activeList.Count; i++)
            {
                float sq = (activeList[i].Position - head).sqrMagnitude;
                if (sq < best)
                {
                    best = sq;
                    bestPos = activeList[i].Position;
                }
            }
            NearestPreyPosition = bestPos;
        }
    }
}
