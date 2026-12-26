using System;
using System.Collections.Generic;
using UnityEngine;

namespace Snake3D
{
    /// <summary>
    /// Havuzlanmış rakip yırtıcı yöneticisi (Kurt x3, Puma x2, Ayı x2).
    /// Oyuncunun çevresinde akışkan (streaming) doğar; Counter-Strike (kafa kafaya atılma) ve
    /// adil darbe/geri tepme değerlendirmelerini yürütür.
    /// </summary>
    public class PredatorSpawner : MonoBehaviour
    {
        public struct HitEvent
        {
            public bool hitPlayer;
            public bool counterStrike;
            public PredatorArchetype archetype;
            public Vector3 position;
            public Vector3 knockbackDir;
            public int segmentDamage;
            public float staminaDrain;
            public float knockbackForce;
        }

        public int activeTarget = 5;
        public float spawnMinRadius = 28f;
        public float spawnMaxRadius = 155f;
        public float recycleRadius = 190f;

        public IReadOnlyList<PredatorAI> ActivePredators { get { return activeList; } }
        public string UrgentThreatLabel { get; private set; }
        public Color UrgentThreatColor { get; private set; }
        public string LastEcoBanner { get; private set; }
        public float LastEcoBannerTimer { get; private set; }
        public float NearestThreatTension { get; private set; }
        public float PackMorale { get; private set; } = 1f;

        private float moraleTimer;
        private ArenaBuilder arena;
        private SnakeController snake;
        private PreySpawner preySpawner;
        private Action<Vector3> dustCallback;
        private Action growlCallback;

        private readonly List<PredatorAI> wolfPool = new List<PredatorAI>();
        private readonly List<PredatorAI> cougarPool = new List<PredatorAI>();
        private readonly List<PredatorAI> bearPool = new List<PredatorAI>();
        private readonly List<PredatorAI> activeList = new List<PredatorAI>(8);
        private float refillTimer;
        private float ecoBannerCooldown;

        private static readonly PredatorSpec WolfSpec = new PredatorSpec
        {
            archetype = PredatorArchetype.Wolf,
            label = "Kurt",
            telegraphBanner = "⚠ KURT ATILIYOR!",
            patrolSpeed = 4.0f,
            stalkSpeed = 6.2f,
            pounceSpeed = 9.8f,
            detectRadius = 28f,
            pounceRange = 11.5f,
            hitRadius = 1.05f,
            turnRate = 5.4f,
            scale = 1.05f,
            telegraphDuration = 0.65f,
            pounceDuration = 0.72f,
            cooldownDuration = 3.2f,
            segmentDamage = 3,
            staminaDrain = 0.35f,
            knockbackForce = 12f,
            counterStrikeable = true,
            primaryColor = new Color(0.42f, 0.44f, 0.48f),
            accentColor = new Color(0.72f, 0.70f, 0.66f),
            blipColor = new Color(1.0f, 0.28f, 0.24f)
        };

        private static readonly PredatorSpec CougarSpec = new PredatorSpec
        {
            archetype = PredatorArchetype.Cougar,
            label = "Puma",
            telegraphBanner = "⚠ PUMA PUSUDA!",
            patrolSpeed = 3.8f,
            stalkSpeed = 5.4f,
            pounceSpeed = 12.2f,
            detectRadius = 32f,
            pounceRange = 13.5f,
            hitRadius = 1.12f,
            turnRate = 6.0f,
            scale = 1.12f,
            telegraphDuration = 0.72f,
            pounceDuration = 0.62f,
            cooldownDuration = 3.8f,
            segmentDamage = 3,
            staminaDrain = 0.38f,
            knockbackForce = 13.5f,
            counterStrikeable = true,
            primaryColor = new Color(0.74f, 0.56f, 0.34f),
            accentColor = new Color(0.88f, 0.76f, 0.58f),
            blipColor = new Color(1.0f, 0.40f, 0.14f)
        };

        private static readonly PredatorSpec BearSpec = new PredatorSpec
        {
            archetype = PredatorArchetype.Bear,
            label = "Ayı",
            telegraphBanner = "⚠ AYI BÖLGESİ!",
            patrolSpeed = 3.0f,
            stalkSpeed = 4.6f,
            pounceSpeed = 8.8f,
            detectRadius = 24f,
            pounceRange = 9.5f,
            hitRadius = 1.55f,
            turnRate = 3.6f,
            scale = 1.28f,
            telegraphDuration = 0.85f,
            pounceDuration = 0.85f,
            cooldownDuration = 4.0f,
            segmentDamage = 4,
            staminaDrain = 0.42f,
            knockbackForce = 15.5f,
            counterStrikeable = false,
            primaryColor = new Color(0.26f, 0.17f, 0.11f),
            accentColor = new Color(0.46f, 0.33f, 0.22f),
            blipColor = new Color(0.95f, 0.14f, 0.26f)
        };

        public void Init(
            ArenaBuilder arenaRef,
            SnakeController snakeRef,
            PreySpawner preySpawnerRef,
            Action<Vector3> onDust,
            Action onGrowl,
            GameObject wolfPrefab = null,
            GameObject cougarPrefab = null,
            GameObject bearPrefab = null)
        {
            arena = arenaRef;
            snake = snakeRef;
            preySpawner = preySpawnerRef;
            dustCallback = onDust;
            growlCallback = onGrowl;

            Preallocate(wolfPool, PredatorArchetype.Wolf, WolfSpec, 3, wolfPrefab);
            Preallocate(cougarPool, PredatorArchetype.Cougar, CougarSpec, 2, cougarPrefab);
            Preallocate(bearPool, PredatorArchetype.Bear, BearSpec, 2, bearPrefab);
        }

        private void Preallocate(List<PredatorAI> pool, PredatorArchetype type, PredatorSpec spec, int count, GameObject prefab)
        {
            for (int i = 0; i < count; i++)
            {
                var go = new GameObject(type + "_" + i);
                go.transform.SetParent(transform, false);
                var ai = go.AddComponent<PredatorAI>();
                ai.BuildVisual(type, spec, prefab, dustCallback, growlCallback, TryStealPrey);
                ai.Deactivate();
                pool.Add(ai);
            }
        }

        private bool TryStealPrey(Vector3 pos, float radius)
        {
            return preySpawner != null && preySpawner.TryStealPreyNear(pos, radius);
        }

        public void ResetPredators()
        {
            activeList.Clear();
            foreach (var p in wolfPool) p.Deactivate();
            foreach (var p in cougarPool) p.Deactivate();
            foreach (var p in bearPool) p.Deactivate();
            UrgentThreatLabel = string.Empty;
            UrgentThreatColor = Color.white;
            LastEcoBanner = string.Empty;
            LastEcoBannerTimer = 0f;
            ecoBannerCooldown = 0f;
            PackMorale = 1f;
            moraleTimer = 0f;
            refillTimer = 2.5f;

            // İlk birkaç saniye nefes payı tanı; ilk 3 yırtıcı güvenli uzaklıkta başlar.
            TrySpawnFrom(wolfPool, 1f);
            TrySpawnFrom(wolfPool, -1f);
            TrySpawnFrom(cougarPool, 1f);
        }

        public void Tick(
            float dt,
            out HitEvent hitEvent,
            bool playerWeak = false,
            bool playerConstricting = false,
            float stealthDetectMult = 1f,
            float thermalAmount = 0f,
            Vector3 contestCarcassPos = default(Vector3),
            bool hasContestCarcass = false,
            float diffSpeedMult = 1f,
            Action<Vector3> onInjuryDrop = null)
        {
            hitEvent = default(HitEvent);
            UrgentThreatLabel = string.Empty;
            NearestThreatTension = 0f;
            if (moraleTimer > 0f)
            {
                moraleTimer -= dt;
                if (moraleTimer <= 0f) PackMorale = 1f;
            }
            if (LastEcoBannerTimer > 0f) LastEcoBannerTimer = Mathf.Max(0f, LastEcoBannerTimer - dt);
            if (ecoBannerCooldown > 0f) ecoBannerCooldown = Mathf.Max(0f, ecoBannerCooldown - dt);
            if (snake == null || snake.Head == null || arena == null) return;

            Vector3 headPos = snake.Head.position;
            Vector3 headFwd = snake.Forward;
            float bestUrgentDist = float.MaxValue;
            float bestTension = 0f;

            for (int i = activeList.Count - 1; i >= 0; i--)
            {
                PredatorAI p = activeList[i];
                if (!p.Active)
                {
                    activeList.RemoveAt(i);
                    continue;
                }

                if ((p.Position - headPos).sqrMagnitude > recycleRadius * recycleRadius)
                {
                    p.Deactivate();
                    activeList.RemoveAt(i);
                    continue;
                }

                PredatorAI nearestBear = null;
                if (p.Archetype != PredatorArchetype.Bear)
                {
                    float bestBearSq = float.MaxValue;
                    for (int bi = 0; bi < activeList.Count; bi++)
                    {
                        PredatorAI other = activeList[bi];
                        if (!other.Active || other.Archetype != PredatorArchetype.Bear) continue;
                        Vector3 db = other.Position - p.Position;
                        db.y = 0f;
                        if (db.sqrMagnitude < bestBearSq)
                        {
                            bestBearSq = db.sqrMagnitude;
                            nearestBear = other;
                        }
                    }
                    // Üçlü ekoloji çatışması: Ayı çok yaklaşan rakip yırtıcıyı yaralar!
                    if (nearestBear != null && bestBearSq < 14f * 14f && !p.IsWounded)
                    {
                        p.ApplyInjury(14f);
                        OnEcoEvent("AYI RAKİP YIRTICIYI YARALADI!", p.Position);
                    }
                }

                float aggroMult = EcologyRules.GetPlayerAggroMultiplier(
                    p.Archetype,
                    snake.Length,
                    snake.Hunger,
                    snake.Stamina,
                    playerConstricting);
                p.SetThermalHighlight(thermalAmount);
                p.Tick(dt, headPos, aggroMult, nearestBear, preySpawner, OnEcoEvent, stealthDetectMult, PackMorale, contestCarcassPos, hasContestCarcass, diffSpeedMult, onInjuryDrop);

                Vector3 diff = headPos - p.Position;
                diff.y = 0f;
                float dist = diff.magnitude;

                if (dist < 38f && (p.CurrentState == PredatorAI.State.Stalk || p.CurrentState == PredatorAI.State.Telegraph || p.CurrentState == PredatorAI.State.Pounce))
                {
                    float t = Mathf.Clamp01(1f - dist / 38f);
                    if (p.IsDangerous) t = Mathf.Max(t, 0.72f);
                    if (t > bestTension) bestTension = t;
                }

                if (p.IsDangerous && dist < 38f && dist < bestUrgentDist)
                {
                    bestUrgentDist = dist;
                    UrgentThreatLabel = p.Spec.telegraphBanner;
                    UrgentThreatColor = p.Spec.blipColor;
                }

                if (hitEvent.hitPlayer || hitEvent.counterStrike) continue;
                if (p.CurrentState == PredatorAI.State.Retreat) continue;

                float hitR = p.Spec.hitRadius + snake.headRadius;
                if (dist <= hitR)
                {
                    Vector3 dirToPlayer = dist > 0.01f ? diff / dist : -p.Forward;
                    bool headOn = Vector3.Dot(headFwd, -dirToPlayer) > 0.25f;

                    if (snake.StrikeActive && p.Spec.counterStrikeable && headOn)
                    {
                        // Karşı Hamle (Counter-Strike): atılma sırasında kurt veya pumayı sersemlet ve yarala!
                        p.ApplyInjury(16f);
                        if (p.Archetype == PredatorArchetype.Wolf && p.IsAlpha)
                        {
                            PackMorale = 0.25f;
                            moraleTimer = 14f;
                            OnEcoEvent("KURT ALFASI GERİ PÜSKÜRTÜLDÜ — SÜRÜ MORALİ BOZULDU!", p.Position);
                        }
                        p.StunAndRetreat(-dirToPlayer, 5.0f);
                        hitEvent = new HitEvent
                        {
                            counterStrike = true,
                            archetype = p.Archetype,
                            position = p.Position + Vector3.up * 0.9f,
                            knockbackDir = -dirToPlayer
                        };
                    }
                    else if (!snake.IsInvulnerable)
                    {
                        p.StunAndRetreat(-dirToPlayer, 2.6f);
                        hitEvent = new HitEvent
                        {
                            hitPlayer = true,
                            archetype = p.Archetype,
                            position = headPos + Vector3.up * 0.6f,
                            knockbackDir = dirToPlayer,
                            segmentDamage = p.Spec.segmentDamage,
                            staminaDrain = p.Spec.staminaDrain,
                            knockbackForce = p.Spec.knockbackForce
                        };
                    }
                }
            }

            NearestThreatTension = bestTension;
            refillTimer -= dt;
            if (refillTimer <= 0f)
            {
                refillTimer = 1.6f;
                if (activeList.Count < activeTarget)
                {
                    float r = UnityEngine.Random.value;
                    if (r < 0.45f) TrySpawnFrom(wolfPool, activeList.Count % 2 == 0 ? 1f : -1f);
                    else if (r < 0.76f) TrySpawnFrom(cougarPool, 1f);
                    else TrySpawnFrom(bearPool, 1f);
                }
            }
        }

        private void OnEcoEvent(string msg, Vector3 worldPos)
        {
            if (ecoBannerCooldown > 0f || snake == null || snake.Head == null) return;
            Vector3 d = worldPos - snake.Head.position;
            d.y = 0f;
            if (d.sqrMagnitude > 95f * 95f) return;
            LastEcoBanner = msg;
            LastEcoBannerTimer = 3.2f;
            ecoBannerCooldown = 4.2f;
        }

        private void TrySpawnFrom(List<PredatorAI> pool, float flankSign)
        {
            for (int i = 0; i < pool.Count; i++)
            {
                if (!pool[i].Active)
                {
                    Vector3 pos;
                    if (TryFindSpawnPos(pool[i].Archetype == PredatorArchetype.Bear, out pos))
                    {
                        bool makeAlpha = pool[i].Archetype == PredatorArchetype.Wolf && !HasActiveAlphaWolf();
                        pool[i].SetAlpha(makeAlpha);
                        pool[i].Activate(arena, pos, flankSign);
                        activeList.Add(pool[i]);
                    }
                    return;
                }
            }
        }

        private bool HasActiveAlphaWolf()
        {
            for (int i = 0; i < activeList.Count; i++)
                if (activeList[i].Active && activeList[i].Archetype == PredatorArchetype.Wolf && activeList[i].IsAlpha)
                    return true;
            return false;
        }

        private bool TryFindSpawnPos(bool preferRidges, out Vector3 result)
        {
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
                if (gy < arena.WaterLevel + 0.45f) continue;
                if (preferRidges && gy < 2.2f && attempt < 22) continue;
                if (arena.GetNormalAt(candidate.x, candidate.z).y < 0.72f) continue;
                if (arena.IsBlocked(candidate, 2.5f)) continue;
                result = new Vector3(candidate.x, gy, candidate.z);
                return true;
            }
            result = Vector3.zero;
            return false;
        }
    }
}
