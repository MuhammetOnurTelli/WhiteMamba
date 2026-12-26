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
            public PreyAI caughtPrey;
            public bool needsConstriction;
            public bool appliedVenom;
            public bool wasScavenged;
            public PreyArchetype archetype;
            public string label;
            public Vector3 position;
            public int score;
            public int growth;
            public float hungerRestore;
            public float staminaRestore;
            public float bonusBoostSeconds;
            public bool isGolden;
            public Color color;
        }

        public int activeTarget = 28;
        public float spawnMinRadius = 18f;
        public float spawnMaxRadius = 115f;
        public float recycleRadius = 148f;
        public float goldenLifetime = 26f;
        public Vector2 goldenDelay = new Vector2(18f, 30f);

        public IReadOnlyList<PreyAI> ActivePrey { get { return activeList; } }
        public Vector3 NearestPreyPosition { get; private set; }
        public PreyAI GoldenPrey { get; private set; }

        private ArenaBuilder arena;
        private SnakeController snake;
        private Action<Vector3> dustCallback;
        private Action<Vector3, bool> scentCallback;
        private Action alertCallback;
        private Action<Vector3> leafCallback;
        private Action<Vector3> waterRippleCallback;
        private Action<Vector3> venomScentCallback;
        private Action<Vector3> injuryDropCallback;
        private Action<Vector3> thermalPrintCallback;
        private Action<Vector3, bool> vibrationCallback;

        private readonly List<PreyAI> rabbitPool = new List<PreyAI>();
        private readonly List<PreyAI> deerPool = new List<PreyAI>();
        private readonly List<PreyAI> boarPool = new List<PreyAI>();
        private readonly List<PreyAI> frogPool = new List<PreyAI>();
        private readonly List<PreyAI> ibexPool = new List<PreyAI>();
        private PreyAI goldenInstance;
        private readonly List<PreyAI> activeList = new List<PreyAI>(38);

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
            staminaRestore = 1.0f,
            bonusBoostSeconds = 3.5f,
            isGolden = true,
            canCharge = false,
            primaryColor = new Color(1.0f, 0.78f, 0.18f),
            accentColor = new Color(1.0f, 0.93f, 0.55f),
            blipColor = new Color(1.0f, 0.84f, 0.22f)
        };

        private static readonly PreySpec RiverFrogSpec = new PreySpec
        {
            archetype = PreyArchetype.RiverFrog,
            label = "Nehir Kurbağası",
            baseSpeed = 2.6f,
            fleeSpeed = 6.2f,
            detectRadius = 9.5f,
            captureRadius = 0.74f,
            turnRate = 8.0f,
            scale = 0.85f,
            score = 20,
            growth = 1,
            hungerRestore = 0.24f,
            staminaRestore = 0.35f,
            bonusBoostSeconds = 0f,
            isGolden = false,
            canCharge = false,
            primaryColor = new Color(0.14f, 0.66f, 0.56f),
            accentColor = new Color(0.68f, 0.92f, 0.74f),
            blipColor = new Color(0.24f, 0.92f, 0.90f)
        };

        private static readonly PreySpec IbexSpec = new PreySpec
        {
            archetype = PreyArchetype.Ibex,
            label = "Dağ Keçisi",
            baseSpeed = 4.4f,
            fleeSpeed = 9.0f,
            detectRadius = 15.0f,
            captureRadius = 0.94f,
            turnRate = 6.2f,
            scale = 1.08f,
            score = 55,
            growth = 3,
            hungerRestore = 0.46f,
            staminaRestore = 0.15f,
            bonusBoostSeconds = 0f,
            isGolden = false,
            canCharge = false,
            primaryColor = new Color(0.66f, 0.62f, 0.56f),
            accentColor = new Color(0.32f, 0.28f, 0.24f),
            blipColor = new Color(0.76f, 0.86f, 0.96f)
        };

        public void Init(
            ArenaBuilder arenaRef,
            SnakeController snakeRef,
            Action<Vector3> onDust,
            Action<Vector3, bool> onScent = null,
            Action onAlert = null,
            Action<Vector3> onLeafBurst = null,
            GameObject rabbitPrefab = null,
            GameObject deerPrefab = null,
            GameObject boarPrefab = null,
            GameObject goldenStagPrefab = null,
            Action<Vector3> onWaterRipple = null,
            GameObject frogPrefab = null,
            Action<Vector3> onVenomScent = null,
            Action<Vector3> onInjuryDrop = null,
            GameObject ibexPrefab = null,
            Action<Vector3> onThermalPrint = null,
            Action<Vector3, bool> onVibration = null)
        {
            arena = arenaRef;
            snake = snakeRef;
            dustCallback = onDust;
            scentCallback = onScent;
            alertCallback = onAlert;
            leafCallback = onLeafBurst;
            waterRippleCallback = onWaterRipple;
            venomScentCallback = onVenomScent;
            injuryDropCallback = onInjuryDrop;
            thermalPrintCallback = onThermalPrint;
            vibrationCallback = onVibration;

            Preallocate(rabbitPool, PreyArchetype.Rabbit, RabbitSpec, 14, rabbitPrefab);
            Preallocate(deerPool, PreyArchetype.Deer, DeerSpec, 12, deerPrefab);
            Preallocate(boarPool, PreyArchetype.Boar, BoarSpec, 9, boarPrefab);
            Preallocate(frogPool, PreyArchetype.RiverFrog, RiverFrogSpec, 8, frogPrefab);
            Preallocate(ibexPool, PreyArchetype.Ibex, IbexSpec, 6, ibexPrefab);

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
            ai.BuildVisual(type, spec, prefab, dustCallback, scentCallback, alertCallback, leafCallback, waterRippleCallback, venomScentCallback, injuryDropCallback, thermalPrintCallback, vibrationCallback);
            return ai;
        }

        public void ResetWildlife()
        {
            activeList.Clear();
            foreach (var p in rabbitPool) p.Deactivate();
            foreach (var p in deerPool) p.Deactivate();
            foreach (var p in boarPool) p.Deactivate();
            foreach (var p in frogPool) p.Deactivate();
            foreach (var p in ibexPool) p.Deactivate();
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

        public void Tick(
            float dt,
            float strikeCaptureBonus,
            out CaptureResult capture,
            bool playerBusy = false,
            IReadOnlyList<PredatorAI> predators = null,
            float stealthDetectMult = 1f,
            bool isNight = false,
            bool snakeInWater = false,
            float thermalAmount = 0f,
            bool venomStyle = false)
        {
            capture = default(CaptureResult);
            Vector3 headPos = snake.Head.position;
            Vector3 headFwd = snake.Forward;

            // Geyik sürü merkezi (cohesion) — aktif geyikler birbirini takip ederek birlikte hareket eder.
            Vector3 deerCentroid = Vector3.zero;
            int deerCount = 0;
            for (int i = 0; i < activeList.Count; i++)
            {
                var p = activeList[i];
                if (p.Alive && !p.IsDowned && !p.IsGrappled && p.Archetype == PreyArchetype.Deer)
                {
                    deerCentroid += p.Position;
                    deerCount++;
                }
            }
            bool hasDeerHerd = deerCount >= 2;
            if (hasDeerHerd) deerCentroid /= deerCount;

            for (int i = activeList.Count - 1; i >= 0; i--)
            {
                PreyAI prey = activeList[i];
                if (!prey.Alive && !prey.Dying)
                {
                    activeList.RemoveAt(i);
                    continue;
                }

                // 1000x1000m dünyada uzaklaşan avları havuza geri al (oyuncu çevresinde canlı ekosistem).
                if (prey.Alive && !prey.IsGrappled && !prey.Spec.isGolden && (prey.Position - headPos).sqrMagnitude > recycleRadius * recycleRadius)
                {
                    prey.Deactivate();
                    activeList.RemoveAt(i);
                    continue;
                }

                // En yakın avlanan rakip yırtıcı (Kurt/Puma) varsa av ondan da kaçsın.
                Vector3 predThreatPos = Vector3.zero;
                bool hasPredThreat = false;
                if (predators != null && prey.CanBeHuntedByPredator)
                {
                    float bestPSq = prey.Spec.detectRadius * prey.Spec.detectRadius;
                    for (int pi = 0; pi < predators.Count; pi++)
                    {
                        var pred = predators[pi];
                        if (pred == null || !pred.Active || pred.Archetype == PredatorArchetype.Bear) continue;
                        if (pred.CurrentState != PredatorAI.State.HuntPrey
                            && pred.CurrentState != PredatorAI.State.Stalk
                            && pred.CurrentState != PredatorAI.State.Pounce) continue;
                        Vector3 dp = pred.Position - prey.Position;
                        dp.y = 0f;
                        float sq = dp.sqrMagnitude;
                        if (sq < bestPSq)
                        {
                            bestPSq = sq;
                            predThreatPos = pred.Position;
                            hasPredThreat = true;
                        }
                    }
                }

                prey.SetThermalHighlight(thermalAmount);
                bool stillAlive = prey.Tick(dt, headPos, headFwd, deerCentroid, hasDeerHerd, predThreatPos, hasPredThreat, stealthDetectMult, isNight, snakeInWater);
                if (!stillAlive)
                {
                    activeList.RemoveAt(i);
                    if (prey.Spec.isGolden)
                        goldenTimer = UnityEngine.Random.Range(goldenDelay.x, goldenDelay.y);
                    continue;
                }

                if (playerBusy || !prey.Alive || prey.IsGrappled || prey.IsSwallowing || prey.IsEscapeImmune) continue;

                Vector3 d = prey.Position - headPos;
                d.y = 0f;
                float catchR = prey.Spec.captureRadius + snake.headRadius + strikeCaptureBonus;
                if (!capture.captured && d.sqrMagnitude < catchR * catchR)
                {
                    bool rawNeedsConstrict = EcologyRules.RequiresConstriction(prey.Archetype, prey.IsDowned);
                    bool applyVenomNow = venomStyle && rawNeedsConstrict && !prey.IsEnvenomed;
                    bool needConstrict = rawNeedsConstrict && !applyVenomNow && !prey.IsWounded && !(prey.IsEnvenomed && prey.VenomProgress >= 0.55f);
                    capture = new CaptureResult
                    {
                        captured = true,
                        caughtPrey = prey,
                        needsConstriction = needConstrict,
                        appliedVenom = applyVenomNow,
                        wasScavenged = prey.IsDowned,
                        archetype = prey.Archetype,
                        label = prey.Spec.label,
                        position = prey.Position + Vector3.up * 0.6f,
                        score = prey.Spec.score,
                        growth = prey.Spec.growth,
                        hungerRestore = prey.Spec.hungerRestore,
                        staminaRestore = prey.Spec.staminaRestore,
                        bonusBoostSeconds = prey.Spec.bonusBoostSeconds,
                        isGolden = prey.Spec.isGolden,
                        color = prey.Spec.blipColor
                    };
                    if (!needConstrict && !applyVenomNow)
                    {
                        prey.BeginSwallow(headPos);
                        if (capture.isGolden)
                            goldenTimer = UnityEngine.Random.Range(goldenDelay.x, goldenDelay.y);
                    }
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

        /// <summary>Kurt/puma için ekoloji kurallarına uygun en yakın canlı avı bulur.</summary>
        public bool TryFindPreyForPredator(PredatorArchetype predType, Vector3 predPos, float searchRadius, out PreyAI target)
        {
            target = null;
            float bestSq = searchRadius * searchRadius;
            for (int i = 0; i < activeList.Count; i++)
            {
                PreyAI p = activeList[i];
                if (!p.CanBeHuntedByPredator) continue;
                if (!EcologyRules.CanPredatorHuntPrey(predType, p.Archetype)) continue;
                Vector3 d = p.Position - predPos;
                d.y = 0f;
                float sq = d.sqrMagnitude;
                if (sq < bestSq)
                {
                    bestSq = sq;
                    target = p;
                }
            }
            return target != null;
        }

        /// <summary>Kurt gibi rakip yırtıcıların küçük avları devirip leş olarak bırakmasını sağlar.</summary>
        public bool TryStealPreyNear(Vector3 pos, float radius)
        {
            Vector3 killPos;
            string label;
            return TryStealPreyNear(pos, radius, out killPos, out label);
        }

        public bool TryStealPreyNear(Vector3 pos, float radius, out Vector3 killPos, out string preyLabel)
        {
            killPos = Vector3.zero;
            preyLabel = null;
            float rSq = radius * radius;
            for (int i = 0; i < activeList.Count; i++)
            {
                PreyAI p = activeList[i];
                if (!p.CanBeHuntedByPredator) continue;
                if (p.Archetype != PreyArchetype.Rabbit && p.Archetype != PreyArchetype.RiverFrog) continue;
                Vector3 d = p.Position - pos;
                d.y = 0f;
                if (d.sqrMagnitude <= rSq)
                {
                    killPos = p.Position;
                    preyLabel = p.Spec.label;
                    p.BeginDownedCarcass(12f);
                    return true;
                }
            }
            return false;
        }

        private void SpawnRandom(bool closeToSnake)
        {
            bool nearHerd = HasNearbyHerdHotspot(snake.Head.position, 120f);
            float roll = UnityEngine.Random.value;
            if (roll < 0.14f)
            {
                TrySpawnShoreFrog(closeToSnake);
                return;
            }
            if (roll < 0.28f)
            {
                TrySpawnRidgeIbex(closeToSnake);
                return;
            }
            if (nearHerd)
            {
                // Sürü bölgesine yaklaşınca daha değerli geyik & yaban domuzu kümeleri doğar.
                if (roll < 0.34f) TrySpawnFrom(rabbitPool, closeToSnake);
                else if (roll < 0.72f) TrySpawnFrom(deerPool, closeToSnake);
                else TrySpawnFrom(boarPool, closeToSnake);
            }
            else
            {
                if (roll < 0.50f) TrySpawnFrom(rabbitPool, closeToSnake);
                else if (roll < 0.80f) TrySpawnFrom(deerPool, closeToSnake);
                else TrySpawnFrom(boarPool, closeToSnake);
            }
        }

        private void TrySpawnRidgeIbex(bool closeToSnake)
        {
            for (int i = 0; i < ibexPool.Count; i++)
            {
                if (ibexPool[i].Alive) continue;
                float limit = arena.HalfSize - 26f;
                Vector3 head = snake.Head.position;
                for (int attempt = 0; attempt < 40; attempt++)
                {
                    float ang = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                    float dist = UnityEngine.Random.Range(spawnMinRadius, spawnMaxRadius);
                    Vector3 candidate = new Vector3(
                        Mathf.Clamp(head.x + Mathf.Cos(ang) * dist, -limit, limit),
                        0f,
                        Mathf.Clamp(head.z + Mathf.Sin(ang) * dist, -limit, limit));
                    float gy = arena.GetHeightAt(candidate.x, candidate.z);
                    if (gy < 2.6f || arena.IsBlocked(candidate, 1.8f)) continue;
                    ibexPool[i].Activate(arena, new Vector3(candidate.x, gy, candidate.z), 0f);
                    activeList.Add(ibexPool[i]);
                    return;
                }
                TrySpawnFrom(deerPool, closeToSnake);
                return;
            }
        }

        private void TrySpawnShoreFrog(bool closeToSnake)
        {
            for (int i = 0; i < frogPool.Count; i++)
            {
                if (!frogPool[i].Alive)
                {
                    Vector3 pos;
                    if (TryFindShoreSpawnPos(closeToSnake, out pos))
                    {
                        frogPool[i].Activate(arena, pos, 0f);
                        activeList.Add(frogPool[i]);
                    }
                    else
                    {
                        TrySpawnFrom(rabbitPool, closeToSnake);
                    }
                    return;
                }
            }
        }

        private bool TryFindShoreSpawnPos(bool closeToSnake, out Vector3 result)
        {
            float limit = arena.HalfSize - 24f;
            Vector3 head = snake.Head.position;
            float minDist = closeToSnake ? 14f : spawnMinRadius;
            float maxDist = closeToSnake ? 55f : spawnMaxRadius;

            for (int attempt = 0; attempt < 55; attempt++)
            {
                float ang = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                float dist = UnityEngine.Random.Range(minDist, maxDist);
                Vector3 candidate = new Vector3(
                    Mathf.Clamp(head.x + Mathf.Cos(ang) * dist, -limit, limit),
                    0f,
                    Mathf.Clamp(head.z + Mathf.Sin(ang) * dist, -limit, limit));
                float gy = arena.GetHeightAt(candidate.x, candidate.z);
                if (gy < arena.WaterLevel - 0.35f || gy > arena.WaterLevel + 1.05f) continue;
                if (arena.IsBlocked(candidate, 1.2f)) continue;
                result = new Vector3(candidate.x, Mathf.Max(gy, arena.WaterLevel - 0.08f), candidate.z);
                return true;
            }
            result = Vector3.zero;
            return false;
        }

        private bool HasNearbyHerdHotspot(Vector3 head, float radius)
        {
            Vector3 dummy;
            return TryGetNearbyHerd(head, radius, out dummy);
        }

        private bool TryGetNearbyHerd(Vector3 head, float radius, out Vector3 herdPos)
        {
            var herds = arena != null ? arena.HerdHotspots : null;
            if (herds != null)
            {
                float rSq = radius * radius;
                float bestSq = rSq;
                bool found = false;
                Vector3 best = Vector3.zero;
                for (int i = 0; i < herds.Length; i++)
                {
                    float dx = herds[i].x - head.x;
                    float dz = herds[i].z - head.z;
                    float sq = dx * dx + dz * dz;
                    if (sq < bestSq)
                    {
                        bestSq = sq;
                        best = herds[i];
                        found = true;
                    }
                }
                if (found)
                {
                    herdPos = best;
                    return true;
                }
            }
            herdPos = Vector3.zero;
            return false;
        }

        /// <summary>Vadiden geçen mevsimsel 5'li geyik göç dalgasını havuzdan üretir.</summary>
        public void SpawnMigrationWave(Vector3 start, Vector3 end)
        {
            int spawned = 0;
            for (int i = 0; i < deerPool.Count && spawned < 5; i++)
            {
                if (deerPool[i].Alive) continue;
                Vector2 jitter = UnityEngine.Random.insideUnitCircle * 9f;
                Vector3 pos = new Vector3(
                    Mathf.Clamp(start.x + jitter.x, -arena.HalfSize + 24f, arena.HalfSize - 24f),
                    0f,
                    Mathf.Clamp(start.z + jitter.y, -arena.HalfSize + 24f, arena.HalfSize - 24f));
                pos.y = arena.GetHeightAt(pos.x, pos.z);
                if (pos.y < arena.WaterLevel + 0.2f) continue;
                deerPool[i].Activate(arena, pos, 0f);
                deerPool[i].SetMigrationGoal(end + new Vector3(jitter.x, 0f, jitter.y), 32f);
                activeList.Add(deerPool[i]);
                spawned++;
            }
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
            float limit = arena.HalfSize - 24f;
            Vector3 head = snake.Head.position;

            Vector3 nearbyHerd = Vector3.zero;
            bool hasNearbyHerd = !closeToSnake && TryGetNearbyHerd(head, 120f, out nearbyHerd);

            for (int attempt = 0; attempt < 45; attempt++)
            {
                Vector3 candidate;
                if (closeToSnake)
                {
                    float ang = UnityEngine.Random.Range(-0.9f, 0.9f);
                    float dist = UnityEngine.Random.Range(14f, 28f);
                    Vector3 dir = Quaternion.Euler(0f, ang * Mathf.Rad2Deg, 0f) * snake.Forward;
                    candidate = head + dir * dist;
                }
                else if (hasNearbyHerd && UnityEngine.Random.value < 0.60f)
                {
                    float ang = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                    float dist = UnityEngine.Random.Range(8f, 34f);
                    candidate = new Vector3(nearbyHerd.x + Mathf.Cos(ang) * dist, 0f, nearbyHerd.z + Mathf.Sin(ang) * dist);
                }
                else
                {
                    // Avları oyuncunun çevresinde (spawnMinRadius..spawnMaxRadius) akışkan olarak üret.
                    float ang = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                    float dist = UnityEngine.Random.Range(spawnMinRadius, spawnMaxRadius);
                    candidate = new Vector3(head.x + Mathf.Cos(ang) * dist, 0f, head.z + Mathf.Sin(ang) * dist);
                }

                candidate.x = Mathf.Clamp(candidate.x, -limit, limit);
                candidate.z = Mathf.Clamp(candidate.z, -limit, limit);

                float gy = arena.GetHeightAt(candidate.x, candidate.z);
                if (gy < arena.WaterLevel + 0.35f) continue;
                if (arena.GetNormalAt(candidate.x, candidate.z).y < 0.74f) continue;
                if (arena.IsBlocked(candidate, 2.0f)) continue;
                if (!closeToSnake && (candidate - head).sqrMagnitude < spawnMinRadius * spawnMinRadius) continue;
                if (snake.IsNear(new Vector3(candidate.x, gy + 0.46f, candidate.z), 3.0f)) continue;

                result = new Vector3(candidate.x, gy, candidate.z);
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
                if (!activeList[i].Alive || activeList[i].IsGrappled || activeList[i].IsSwallowing) continue;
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
