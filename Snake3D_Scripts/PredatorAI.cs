using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Snake3D
{
    public enum PredatorArchetype
    {
        Wolf,
        Cougar,
        Bear
    }

    public struct PredatorSpec
    {
        public PredatorArchetype archetype;
        public string label;
        public string telegraphBanner;
        public float patrolSpeed;
        public float stalkSpeed;
        public float pounceSpeed;
        public float detectRadius;
        public float pounceRange;
        public float hitRadius;
        public float turnRate;
        public float scale;
        public float telegraphDuration;
        public float pounceDuration;
        public float cooldownDuration;
        public int segmentDamage;
        public float staminaDrain;
        public float knockbackForce;
        public bool counterStrikeable;
        public Color primaryColor;
        public Color accentColor;
        public Color blipColor;
    }

    /// <summary>
    /// Rakip süper yırtıcı AI birimi (Kurt, Puma, Ayı): prosedürel eklemli silüet + isteğe bağlı
    /// harici .glb/.fbx prefab ve Animator kancaları, devriye/pusu/uyarı/atılma/geri çekilme durum makinesi.
    /// </summary>
    public class PredatorAI : MonoBehaviour
    {
        public enum State { Patrol, Stalk, Telegraph, Pounce, Retreat, HuntPrey, FeedGuard, Yield, ContestCarcass }

        public PredatorArchetype Archetype { get; private set; }
        public PredatorSpec Spec { get; private set; }
        public State CurrentState { get; private set; }
        public bool Active { get; private set; }
        public bool IsAlpha { get; private set; }
        public bool IsWounded { get; private set; }
        public bool IsDangerous { get { return CurrentState == State.Telegraph || CurrentState == State.Pounce; } }
        public Vector3 Position { get { return transform.position; } }
        public Vector3 Forward { get { return transform.forward; } }

        private ArenaBuilder arena;
        private Transform visualRoot;
        private Transform[] legs;
        private Transform tail;
        private Transform dangerRing;
        private Material mainMat, accentMat, darkMat, ringMat, eyeMat;
        private Animator externalAnimator;
        private bool hasAnimSpeed, hasAnimStalk, hasAnimPounce, hasAnimTelegraph, hasAnimStunned;

        private Vector3 anchorPoint;
        private Vector3 wanderTarget;
        private Vector3 moveDir;
        private Vector3 pounceDir;
        private float flankSign = 1f;
        private float stateTimer;
        private float cooldownTimer;
        private float clock;
        private float dustTimer;
        private float bankAngle;
        private float stealCheckTimer;
        private PreyAI huntedPrey;
        private Vector3 yieldFromPos;
        private float thermalLevel;
        private float woundedTimer;
        private float woundDropTimer;
        private bool built;

        private Action<Vector3> onDust;
        private Action onGrowl;
        private Func<Vector3, float, bool> onStealPrey;

        public void BuildVisual(
            PredatorArchetype archetype,
            PredatorSpec spec,
            GameObject customPrefab,
            Action<Vector3> dustCallback,
            Action growlCallback,
            Func<Vector3, float, bool> stealPreyCallback)
        {
            Archetype = archetype;
            Spec = spec;
            onDust = dustCallback;
            onGrowl = growlCallback;
            onStealPrey = stealPreyCallback;

            if (built) return;
            built = true;

            visualRoot = new GameObject("Visual").transform;
            visualRoot.SetParent(transform, false);

            mainMat = VisualFactory.CreateMaterial(spec.primaryColor, 0f, 0.28f, 0.04f);
            accentMat = VisualFactory.CreateMaterial(spec.accentColor, 0f, 0.32f, 0.03f);
            darkMat = VisualFactory.CreateMaterial(new Color(0.05f, 0.04f, 0.04f), 0f, 0.72f, 0.1f);
            ringMat = VisualFactory.CreateMaterial(spec.blipColor, 1.35f, 0.4f);

            var custom = customPrefab != null
                ? VisualFactory.InstantiateNormalizedModel(null, visualRoot, spec.scale * 1.65f, true, null, customPrefab)
                : null;

            if (custom != null)
            {
                externalAnimator = custom.GetComponentInChildren<Animator>(true);
                CacheAnimatorParams();
            }
            else
            {
                switch (archetype)
                {
                    case PredatorArchetype.Wolf:
                        BuildWolf();
                        break;
                    case PredatorArchetype.Cougar:
                        BuildCougar();
                        break;
                    case PredatorArchetype.Bear:
                        BuildBear();
                        break;
                }
            }

            var ring = VisualFactory.Part(PrimitiveType.Cylinder, "DangerRing", transform,
                new Vector3(0f, 0.03f, 0f),
                new Vector3(spec.scale * 2.1f, 0.012f, spec.scale * 2.1f),
                ringMat);
            var rr = ring.GetComponent<Renderer>();
            rr.shadowCastingMode = ShadowCastingMode.Off;
            rr.receiveShadows = false;
            dangerRing = ring.transform;
        }

        private void BuildWolf()
        {
            legs = new Transform[4];
            float s = Spec.scale;
            VisualFactory.Part(PrimitiveType.Sphere, "Chest", visualRoot, new Vector3(0f, 0.78f * s, 0.34f * s), new Vector3(0.60f * s, 0.56f * s, 0.78f * s), mainMat);
            VisualFactory.Part(PrimitiveType.Sphere, "Torso", visualRoot, new Vector3(0f, 0.74f * s, -0.22f * s), new Vector3(0.48f * s, 0.46f * s, 0.78f * s), mainMat);
            VisualFactory.Part(PrimitiveType.Sphere, "Ruff", visualRoot, new Vector3(0f, 0.90f * s, 0.58f * s), new Vector3(0.56f * s, 0.48f * s, 0.42f * s), accentMat);
            VisualFactory.Part(PrimitiveType.Sphere, "Head", visualRoot, new Vector3(0f, 1.00f * s, 0.88f * s), new Vector3(0.38f * s, 0.34f * s, 0.48f * s), mainMat);
            VisualFactory.Part(PrimitiveType.Cube, "Snout", visualRoot, new Vector3(0f, 0.93f * s, 1.20f * s), new Vector3(0.20f * s, 0.16f * s, 0.34f * s), darkMat);

            eyeMat = VisualFactory.CreateMaterial(new Color(1.0f, 0.72f, 0.12f), 1.4f, 0.95f, 0.1f);
            for (int side = -1; side <= 1; side += 2)
            {
                var ear = VisualFactory.Part(PrimitiveType.Cube, "Ear", visualRoot,
                    new Vector3(0.14f * side * s, 1.24f * s, 0.80f * s), new Vector3(0.09f * s, 0.22f * s, 0.08f * s), mainMat);
                ear.transform.localRotation = Quaternion.Euler(10f, 0f, -14f * side);
                VisualFactory.Part(PrimitiveType.Sphere, "Eye", visualRoot,
                    new Vector3(0.13f * side * s, 1.06f * s, 1.05f * s), Vector3.one * (0.068f * s), eyeMat);
            }

            tail = VisualFactory.Part(PrimitiveType.Capsule, "Tail", visualRoot,
                new Vector3(0f, 0.72f * s, -0.82f * s), new Vector3(0.14f * s, 0.42f * s, 0.14f * s), accentMat).transform;
            tail.localRotation = Quaternion.Euler(-58f, 0f, 0f);

            legs[0] = MakeLeg("FL", new Vector3(-0.20f * s, 0.40f * s, 0.44f * s), 0.11f * s, 0.40f * s, accentMat);
            legs[1] = MakeLeg("FR", new Vector3(0.20f * s, 0.40f * s, 0.44f * s), 0.11f * s, 0.40f * s, accentMat);
            legs[2] = MakeLeg("BL", new Vector3(-0.20f * s, 0.40f * s, -0.42f * s), 0.12f * s, 0.40f * s, mainMat);
            legs[3] = MakeLeg("BR", new Vector3(0.20f * s, 0.40f * s, -0.42f * s), 0.12f * s, 0.40f * s, mainMat);
        }

        private void BuildCougar()
        {
            legs = new Transform[4];
            float s = Spec.scale;
            // Uzun, alçak, kaslı pusu kedisi silüeti
            VisualFactory.Part(PrimitiveType.Sphere, "Body", visualRoot, new Vector3(0f, 0.66f * s, 0f), new Vector3(0.56f * s, 0.46f * s, 1.48f * s), mainMat);
            VisualFactory.Part(PrimitiveType.Sphere, "Shoulders", visualRoot, new Vector3(0f, 0.74f * s, 0.46f * s), new Vector3(0.58f * s, 0.50f * s, 0.60f * s), mainMat);
            VisualFactory.Part(PrimitiveType.Sphere, "Head", visualRoot, new Vector3(0f, 0.80f * s, 0.90f * s), new Vector3(0.42f * s, 0.34f * s, 0.42f * s), mainMat);
            VisualFactory.Part(PrimitiveType.Sphere, "Muzzle", visualRoot, new Vector3(0f, 0.72f * s, 1.12f * s), new Vector3(0.24f * s, 0.18f * s, 0.22f * s), accentMat);

            eyeMat = VisualFactory.CreateMaterial(new Color(1.0f, 0.88f, 0.20f), 1.6f, 0.96f, 0.1f);
            for (int side = -1; side <= 1; side += 2)
            {
                VisualFactory.Part(PrimitiveType.Sphere, "Ear", visualRoot,
                    new Vector3(0.16f * side * s, 0.98f * s, 0.82f * s), new Vector3(0.12f * s, 0.14f * s, 0.08f * s), darkMat);
                VisualFactory.Part(PrimitiveType.Sphere, "Eye", visualRoot,
                    new Vector3(0.14f * side * s, 0.84f * s, 1.04f * s), Vector3.one * (0.07f * s), eyeMat);
            }

            tail = VisualFactory.Part(PrimitiveType.Capsule, "Tail", visualRoot,
                new Vector3(0f, 0.60f * s, -1.04f * s), new Vector3(0.10f * s, 0.62f * s, 0.10f * s), darkMat).transform;
            tail.localRotation = Quaternion.Euler(-78f, 0f, 0f);

            legs[0] = MakeLeg("FL", new Vector3(-0.22f * s, 0.34f * s, 0.48f * s), 0.13f * s, 0.34f * s, mainMat);
            legs[1] = MakeLeg("FR", new Vector3(0.22f * s, 0.34f * s, 0.48f * s), 0.13f * s, 0.34f * s, mainMat);
            legs[2] = MakeLeg("BL", new Vector3(-0.22f * s, 0.36f * s, -0.48f * s), 0.15f * s, 0.36f * s, mainMat);
            legs[3] = MakeLeg("BR", new Vector3(0.22f * s, 0.36f * s, -0.48f * s), 0.15f * s, 0.36f * s, mainMat);
        }

        private void BuildBear()
        {
            legs = new Transform[4];
            float s = Spec.scale;
            // Geniş omuz hörgüçlü, ağır zırhlı ayı silüeti
            VisualFactory.Part(PrimitiveType.Sphere, "Body", visualRoot, new Vector3(0f, 1.02f * s, -0.10f * s), new Vector3(1.16f * s, 1.02f * s, 1.66f * s), mainMat);
            VisualFactory.Part(PrimitiveType.Sphere, "Hump", visualRoot, new Vector3(0f, 1.38f * s, 0.38f * s), new Vector3(0.96f * s, 0.72f * s, 0.88f * s), mainMat);
            VisualFactory.Part(PrimitiveType.Sphere, "Head", visualRoot, new Vector3(0f, 1.24f * s, 0.96f * s), new Vector3(0.68f * s, 0.62f * s, 0.68f * s), mainMat);
            VisualFactory.Part(PrimitiveType.Sphere, "Snout", visualRoot, new Vector3(0f, 1.14f * s, 1.34f * s), new Vector3(0.36f * s, 0.28f * s, 0.36f * s), accentMat);
            VisualFactory.Part(PrimitiveType.Sphere, "Nose", visualRoot, new Vector3(0f, 1.18f * s, 1.50f * s), Vector3.one * (0.14f * s), darkMat);

            for (int side = -1; side <= 1; side += 2)
            {
                VisualFactory.Part(PrimitiveType.Sphere, "Ear", visualRoot,
                    new Vector3(0.28f * side * s, 1.54f * s, 0.86f * s), Vector3.one * (0.18f * s), darkMat);
                VisualFactory.Part(PrimitiveType.Sphere, "Eye", visualRoot,
                    new Vector3(0.22f * side * s, 1.30f * s, 1.20f * s), Vector3.one * (0.085f * s), darkMat);
            }

            tail = VisualFactory.Part(PrimitiveType.Sphere, "Tail", visualRoot,
                new Vector3(0f, 0.96f * s, -0.96f * s), Vector3.one * (0.20f * s), darkMat).transform;

            legs[0] = MakeLeg("FL", new Vector3(-0.42f * s, 0.44f * s, 0.48f * s), 0.28f * s, 0.46f * s, darkMat);
            legs[1] = MakeLeg("FR", new Vector3(0.42f * s, 0.44f * s, 0.48f * s), 0.28f * s, 0.46f * s, darkMat);
            legs[2] = MakeLeg("BL", new Vector3(-0.44f * s, 0.44f * s, -0.50f * s), 0.30f * s, 0.46f * s, darkMat);
            legs[3] = MakeLeg("BR", new Vector3(0.44f * s, 0.44f * s, -0.50f * s), 0.30f * s, 0.46f * s, darkMat);
        }

        private Transform MakeLeg(string legName, Vector3 localPos, float width, float halfHeight, Material mat)
        {
            var pivot = new GameObject(legName).transform;
            pivot.SetParent(visualRoot, false);
            pivot.localPosition = new Vector3(localPos.x, localPos.y + halfHeight * 0.55f, localPos.z);
            VisualFactory.Part(PrimitiveType.Capsule, "Mesh", pivot, new Vector3(0f, -halfHeight * 0.55f, 0f),
                new Vector3(width, halfHeight, width), mat);
            return pivot;
        }

        public void Activate(ArenaBuilder arenaRef, Vector3 spawnPos, float packFlankSign)
        {
            arena = arenaRef;
            anchorPoint = spawnPos;
            flankSign = packFlankSign >= 0f ? 1f : -1f;
            float gy = arena != null ? arena.GetHeightAt(spawnPos.x, spawnPos.z) : 0f;
            transform.position = new Vector3(spawnPos.x, gy, spawnPos.z);
            moveDir = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f) * Vector3.forward;
            CurrentState = State.Patrol;
            stateTimer = UnityEngine.Random.Range(2f, 4.5f);
            cooldownTimer = 0f;
            clock = UnityEngine.Random.Range(0f, 6f);
            bankAngle = 0f;
            dustTimer = 0f;
            stealCheckTimer = 0.6f;
            huntedPrey = null;
            yieldFromPos = Vector3.zero;
            IsWounded = false;
            woundedTimer = 0f;
            woundDropTimer = 0f;
            visualRoot.localPosition = Vector3.zero;
            visualRoot.localRotation = Quaternion.identity;
            PickPatrolTarget();
            Active = true;
            gameObject.SetActive(true);
        }

        public void Deactivate()
        {
            Active = false;
            huntedPrey = null;
            SetThermalHighlight(0f);
            CurrentState = State.Patrol;
            gameObject.SetActive(false);
        }

        public void SetAlpha(bool alpha)
        {
            IsAlpha = alpha;
            if (visualRoot != null)
                visualRoot.localScale = alpha ? Vector3.one * 1.20f : Vector3.one;
        }

        public void ApplyInjury(float duration = 16f)
        {
            IsWounded = true;
            woundedTimer = duration;
            woundDropTimer = 0f;
        }

        public void SetThermalHighlight(float amount)
        {
            float t = Mathf.Clamp01(amount);
            if (Mathf.Abs(t - thermalLevel) < 0.02f) return;
            thermalLevel = t;
            Color heat = GameSettings.Current.GetPredatorThermalColor();
            Material[] list = { mainMat, accentMat };
            for (int i = 0; i < list.Length; i++)
            {
                Material m = list[i];
                if (m == null || !m.HasProperty("_EmissionColor")) continue;
                if (t > 0.01f)
                {
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", heat * t);
                }
                else
                {
                    m.DisableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", Color.black);
                }
            }
        }

        public void StunAndRetreat(Vector3 awayFromSnake, float duration = 5.0f)
        {
            CurrentState = State.Retreat;
            huntedPrey = null;
            stateTimer = duration;
            cooldownTimer = Spec.cooldownDuration + 1.5f;
            Vector3 d = awayFromSnake;
            d.y = 0f;
            moveDir = d.sqrMagnitude > 0.001f ? d.normalized : -transform.forward;
            if (externalAnimator != null && hasAnimStunned) externalAnimator.SetTrigger("Stunned");
        }

        public void Tick(
            float dt,
            Vector3 snakePos,
            float playerAggroMult = 1f,
            PredatorAI nearbyBear = null,
            PreySpawner preySpawner = null,
            Action<string, Vector3> onEcoEvent = null,
            float stealthDetectMult = 1f,
            float packMorale = 1f,
            Vector3 contestCarcassPos = default(Vector3),
            bool hasContestCarcass = false,
            float diffSpeedMult = 1f,
            Action<Vector3> onInjuryDrop = null)
        {
            if (!Active) return;
            clock += dt;
            if (cooldownTimer > 0f) cooldownTimer = Mathf.Max(0f, cooldownTimer - dt);
            if (IsWounded)
            {
                woundedTimer -= dt;
                woundDropTimer -= dt;
                if (woundDropTimer <= 0f && onInjuryDrop != null)
                {
                    woundDropTimer = 0.65f;
                    onInjuryDrop(transform.position);
                }
                if (woundedTimer <= 0f) IsWounded = false;
            }

            Vector3 toSnake = snakePos - transform.position;
            toSnake.y = 0f;
            float dist = toSnake.magnitude;
            Vector3 dirToSnake = dist > 0.01f ? toSnake / dist : moveDir;
            float effectiveDetect = Spec.detectRadius * Mathf.Max(0.8f, playerAggroMult) * Mathf.Clamp(stealthDetectMult, 0.34f, 1.0f);

            // Ekoloji kuralı: Kurt ve Puma asla Ayı'ya saldırmaz; mesafesini koruyarak geri çekilir (Yield).
            if (Archetype != PredatorArchetype.Bear && nearbyBear != null && nearbyBear.Active && CurrentState != State.Yield)
            {
                float standoff = EcologyRules.GetBearStandoffRadius(Archetype);
                Vector3 toBear = nearbyBear.Position - transform.position;
                toBear.y = 0f;
                if (standoff > 0f && toBear.sqrMagnitude < standoff * standoff)
                {
                    huntedPrey = null;
                    yieldFromPos = nearbyBear.Position;
                    CurrentState = State.Yield;
                    stateTimer = 2.6f;
                    if (onEcoEvent != null) onEcoEvent("AYI YIRTICILARI UZAKLAŞTIRDI", nearbyBear.Position);
                    if (onGrowl != null) onGrowl();
                }
            }

            float speed = Spec.patrolSpeed;
            Vector3 desiredDir = moveDir;

            switch (CurrentState)
            {
                case State.Patrol:
                    stateTimer -= dt;
                    Vector3 toAnchor = wanderTarget - transform.position;
                    toAnchor.y = 0f;
                    if (stateTimer <= 0f || toAnchor.sqrMagnitude < 9f)
                        PickPatrolTarget();
                    desiredDir = toAnchor.sqrMagnitude > 0.01f ? toAnchor.normalized : moveDir;
                    speed = Spec.patrolSpeed;

                    if (cooldownTimer <= 0f && dist < effectiveDetect)
                    {
                        bool allowAggro = true;
                        if (Archetype == PredatorArchetype.Bear)
                        {
                            Vector3 snakeFromAnchor = snakePos - anchorPoint;
                            snakeFromAnchor.y = 0f;
                            allowAggro = snakeFromAnchor.sqrMagnitude < 40f * 40f;
                        }
                        if (allowAggro)
                        {
                            CurrentState = State.Stalk;
                            stateTimer = 0f;
                            break;
                        }
                    }

                    // Taze leş için çoklu tür çatışması / yarış (Wolf / Cougar)
                    if (Archetype != PredatorArchetype.Bear && hasContestCarcass && (contestCarcassPos - transform.position).sqrMagnitude < 42f * 42f)
                    {
                        CurrentState = State.ContestCarcass;
                        stateTimer = 5.5f;
                        break;
                    }

                    // Kurt ve Puma çevredeki küçük/orta avları aktif olarak avlar; Ayı küçük avları görmezden gelir.
                    if (Archetype != PredatorArchetype.Bear && preySpawner != null && cooldownTimer <= 0f)
                    {
                        stealCheckTimer -= dt;
                        if (stealCheckTimer <= 0f)
                        {
                            stealCheckTimer = 0.85f;
                            PreyAI candidate;
                            if (preySpawner.TryFindPreyForPredator(Archetype, transform.position, 34f, out candidate)
                                && dist > effectiveDetect * 0.7f)
                            {
                                huntedPrey = candidate;
                                CurrentState = State.HuntPrey;
                                stateTimer = 6.5f;
                            }
                        }
                    }
                    break;

                case State.HuntPrey:
                    stateTimer -= dt;
                    if (huntedPrey == null || !huntedPrey.CanBeHuntedByPredator || stateTimer <= 0f)
                    {
                        huntedPrey = null;
                        CurrentState = State.Patrol;
                        PickPatrolTarget();
                        break;
                    }
                    Vector3 toPrey = huntedPrey.Position - transform.position;
                    toPrey.y = 0f;
                    float preyDist = toPrey.magnitude;
                    desiredDir = preyDist > 0.01f ? toPrey / preyDist : moveDir;
                    speed = Archetype == PredatorArchetype.Cougar ? Spec.pounceSpeed * 0.88f : Spec.stalkSpeed * 1.18f;

                    if (preyDist <= 2.0f)
                    {
                        Vector3 killPos = huntedPrey.Position;
                        string preyLabel = huntedPrey.Spec.label;
                        huntedPrey.BeginDownedCarcass(12f);
                        huntedPrey = null;
                        if (onGrowl != null) onGrowl();
                        if (onEcoEvent != null)
                            onEcoEvent(Spec.label.ToUpper() + " " + preyLabel.ToUpper() + " AVLADI — LEŞ FIRSATI!", killPos);
                        CurrentState = State.FeedGuard;
                        stateTimer = 2.5f;
                        cooldownTimer = 3.5f;
                    }
                    break;

                case State.FeedGuard:
                    stateTimer -= dt;
                    desiredDir = dist > 0.01f ? dirToSnake : moveDir;
                    speed = 0.6f;
                    if (dist < 12f)
                    {
                        CurrentState = State.Stalk;
                        stateTimer = 0f;
                    }
                    else if (stateTimer <= 0f)
                    {
                        CurrentState = State.Patrol;
                        PickPatrolTarget();
                    }
                    break;

                case State.ContestCarcass:
                    stateTimer -= dt;
                    if (!hasContestCarcass || stateTimer <= 0f)
                    {
                        CurrentState = State.Patrol;
                        PickPatrolTarget();
                        break;
                    }
                    Vector3 toCarcass = contestCarcassPos - transform.position;
                    toCarcass.y = 0f;
                    float dc = toCarcass.magnitude;
                    desiredDir = dc > 0.01f ? toCarcass / dc : moveDir;
                    speed = dc > 3.5f ? Spec.stalkSpeed : 0.4f;
                    if (dist < 10f && packMorale >= 0.5f) CurrentState = State.Stalk;
                    break;

                case State.Yield:
                    stateTimer -= dt;
                    Vector3 awayBear = transform.position - yieldFromPos;
                    awayBear.y = 0f;
                    desiredDir = awayBear.sqrMagnitude > 0.01f ? awayBear.normalized : -moveDir;
                    speed = Spec.stalkSpeed * 1.05f;
                    if (stateTimer <= 0f)
                    {
                        CurrentState = State.Patrol;
                        PickPatrolTarget();
                    }
                    break;

                case State.Stalk:
                    if (dist > effectiveDetect * 1.45f)
                    {
                        CurrentState = State.Patrol;
                        break;
                    }
                    if (Archetype == PredatorArchetype.Bear)
                    {
                        Vector3 dAnchor = snakePos - anchorPoint;
                        dAnchor.y = 0f;
                        if (dAnchor.sqrMagnitude > 48f * 48f)
                        {
                            CurrentState = State.Retreat;
                            stateTimer = 3.2f;
                            break;
                        }
                    }

                    // Kurtlar sürü halinde yanlardan sarar (flanking), puma alçaktan pusu kurar, ayı doğrudan üzerine yürür.
                    if (Archetype == PredatorArchetype.Wolf)
                    {
                        Vector3 perp = new Vector3(-dirToSnake.z, 0f, dirToSnake.x) * flankSign;
                        float flankWeight = dist > Spec.pounceRange * 1.15f ? 0.65f : 0.15f;
                        desiredDir = (dirToSnake + perp * flankWeight).normalized;
                    }
                    else
                    {
                        desiredDir = dirToSnake;
                    }
                    speed = Spec.stalkSpeed;

                    if (dist <= Spec.pounceRange && cooldownTimer <= 0f)
                    {
                        CurrentState = State.Telegraph;
                        stateTimer = Spec.telegraphDuration;
                        pounceDir = dirToSnake;
                        if (onGrowl != null) onGrowl();
                        if (externalAnimator != null && hasAnimTelegraph) externalAnimator.SetTrigger("Telegraph");
                    }
                    break;

                case State.Telegraph:
                    desiredDir = dirToSnake;
                    pounceDir = dirToSnake;
                    speed = 0.4f;
                    stateTimer -= dt;
                    if (stateTimer <= 0f)
                    {
                        CurrentState = State.Pounce;
                        stateTimer = Spec.pounceDuration;
                    }
                    break;

                case State.Pounce:
                    desiredDir = pounceDir;
                    speed = Spec.pounceSpeed;
                    stateTimer -= dt;
                    if (stateTimer <= 0f)
                    {
                        CurrentState = State.Retreat;
                        stateTimer = 1.6f;
                        cooldownTimer = Spec.cooldownDuration;
                    }
                    break;

                case State.Retreat:
                    stateTimer -= dt;
                    if (Archetype == PredatorArchetype.Bear)
                    {
                        Vector3 home = anchorPoint - transform.position;
                        home.y = 0f;
                        desiredDir = home.sqrMagnitude > 4f ? home.normalized : -dirToSnake;
                    }
                    else
                    {
                        desiredDir = -dirToSnake;
                    }
                    speed = Spec.stalkSpeed * 0.92f;
                    if (stateTimer <= 0f)
                    {
                        CurrentState = State.Patrol;
                        PickPatrolTarget();
                    }
                    break;
            }

            // Engel ve sınır kaçınma
            Vector3 avoid = arena.GetAvoidanceVector(transform.position, 3.8f);
            float rim = arena.HalfSize - 14f;
            if (Mathf.Abs(transform.position.x) > rim) avoid.x -= Mathf.Sign(transform.position.x) * 1.8f;
            if (Mathf.Abs(transform.position.z) > rim) avoid.z -= Mathf.Sign(transform.position.z) * 1.8f;

            desiredDir = (desiredDir + avoid * 1.4f);
            desiredDir.y = 0f;
            if (desiredDir.sqrMagnitude > 0.0001f) desiredDir.Normalize();
            else desiredDir = moveDir;

            // Sürü morali bozuksa (alfa püskürtüldüyse) diğer kurtlar tereddüt eder veya kaçar.
            if (Archetype == PredatorArchetype.Wolf && !IsAlpha && packMorale < 0.5f)
            {
                speed *= 0.78f;
                if (dist < 18f && CurrentState != State.Retreat && CurrentState != State.Yield)
                {
                    CurrentState = State.Retreat;
                    stateTimer = 2.4f;
                }
            }
            if (IsWounded) speed *= 0.65f;
            speed *= Mathf.Clamp(diffSpeedMult, 0.7f, 1.35f);

            float turnDelta = Vector3.SignedAngle(moveDir, desiredDir, Vector3.up);
            float turnMul = CurrentState == State.Pounce ? 0.35f : 1f;
            moveDir = Vector3.Slerp(moveDir, desiredDir, 1f - Mathf.Exp(-Spec.turnRate * turnMul * dt)).normalized;
            bankAngle = Mathf.Lerp(bankAngle, Mathf.Clamp(-turnDelta * 0.4f, -15f, 15f), 1f - Mathf.Exp(-8f * dt));

            Vector3 nextPos = transform.position + moveDir * (speed * dt);
            nextPos.x = Mathf.Clamp(nextPos.x, -arena.HalfSize + 6f, arena.HalfSize - 6f);
            nextPos.z = Mathf.Clamp(nextPos.z, -arena.HalfSize + 6f, arena.HalfSize - 6f);

            if (!arena.IsBlocked(nextPos, Spec.scale * 0.65f))
                transform.position = nextPos;
            else
                moveDir = new Vector3(-moveDir.z, 0f, moveDir.x) * flankSign;

            float groundY = arena.GetHeightAt(transform.position.x, transform.position.z);
            Vector3 groundNormal = arena.GetNormalAt(transform.position.x, transform.position.z);
            float standY = Mathf.Max(groundY, arena.WaterLevel - 0.14f);
            transform.position = new Vector3(transform.position.x, standY, transform.position.z);

            Vector3 slopeFwd = Vector3.ProjectOnPlane(moveDir, groundNormal);
            Quaternion targetRot = Quaternion.LookRotation(slopeFwd.sqrMagnitude > 0.0001f ? slopeFwd.normalized : moveDir, groundNormal);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, 1f - Mathf.Exp(-9f * dt));

            Animate(dt, speed);
            if (externalAnimator != null)
            {
                if (hasAnimSpeed) externalAnimator.SetFloat("Speed", speed);
                if (hasAnimStalk) externalAnimator.SetBool("IsStalking", CurrentState == State.Stalk);
                if (hasAnimPounce) externalAnimator.SetBool("IsPouncing", CurrentState == State.Pounce);
            }
        }

        private void Animate(float dt, float speed)
        {
            float strideFreq = (CurrentState == State.Pounce || CurrentState == State.HuntPrey) ? 14f : (CurrentState == State.Stalk ? 6.5f : 5.2f);
            float swing = (CurrentState == State.Pounce || CurrentState == State.HuntPrey) ? 38f : (speed < 1f ? 6f : 20f);

            if (legs != null)
            {
                for (int i = 0; i < legs.Length; i++)
                {
                    if (legs[i] == null) continue;
                    float phase = (i == 0 || i == 3) ? 0f : Mathf.PI;
                    legs[i].localRotation = Quaternion.Euler(Mathf.Sin(clock * strideFreq + phase) * swing, 0f, 0f);
                }
            }

            // Ayı tehdit anında arka ayaklarına şaha kalkar; puma pusuda yere çöker.
            float bodyY = 0f;
            float bodyPitch = 0f;
            if (CurrentState == State.Telegraph)
            {
                if (Archetype == PredatorArchetype.Bear)
                {
                    bodyY = 0.65f;
                    bodyPitch = -32f;
                }
                else if (Archetype == PredatorArchetype.Cougar)
                {
                    bodyY = -0.22f;
                    bodyPitch = 10f;
                }
                else
                {
                    bodyY = -0.08f;
                    bodyPitch = 12f;
                }
            }
            else if (CurrentState == State.Stalk && Archetype == PredatorArchetype.Cougar)
            {
                bodyY = -0.18f;
            }
            else if (CurrentState == State.FeedGuard)
            {
                bodyY = -0.14f;
                bodyPitch = 16f;
            }
            else if (CurrentState == State.Yield)
            {
                bodyY = -0.06f;
                bodyPitch = 6f;
            }
            else if (CurrentState == State.Pounce || CurrentState == State.HuntPrey)
            {
                bodyY = Mathf.Abs(Mathf.Sin(clock * 12f)) * 0.24f;
                bodyPitch = -6f;
            }
            else
            {
                bodyY = Mathf.Abs(Mathf.Sin(clock * strideFreq)) * 0.08f;
            }

            float limp = IsWounded ? Mathf.Sin(clock * 7f) * 11f : 0f;
            visualRoot.localPosition = Vector3.Lerp(visualRoot.localPosition, new Vector3(0f, bodyY, 0f), 1f - Mathf.Exp(-10f * dt));
            visualRoot.localRotation = Quaternion.Slerp(visualRoot.localRotation, Quaternion.Euler(bodyPitch, 0f, bankAngle + limp), 1f - Mathf.Exp(-10f * dt));

            if (dangerRing != null)
            {
                bool showUrgent = IsDangerous;
                bool showSubtle = CurrentState == State.Stalk;
                dangerRing.gameObject.SetActive(showUrgent || showSubtle);
                if (showUrgent || showSubtle)
                {
                    float pulseSpeed = showUrgent ? 14f : 4f;
                    float baseScale = Spec.scale * (showUrgent ? 2.65f : 1.75f);
                    float pulse = 1f + Mathf.Sin(clock * pulseSpeed) * (showUrgent ? 0.22f : 0.08f);
                    dangerRing.localScale = new Vector3(baseScale * pulse, 0.012f, baseScale * pulse);
                }
            }

            if (onDust != null && (CurrentState == State.Pounce || CurrentState == State.HuntPrey || CurrentState == State.Retreat || CurrentState == State.Yield) && speed > 5.5f)
            {
                dustTimer -= dt;
                if (dustTimer <= 0f)
                {
                    dustTimer = 0.14f;
                    onDust(transform.position);
                }
            }
        }

        private void PickPatrolTarget()
        {
            float radius = Archetype == PredatorArchetype.Bear ? 26f : 38f;
            for (int i = 0; i < 12; i++)
            {
                Vector2 r = UnityEngine.Random.insideUnitCircle * radius;
                Vector3 candidate = new Vector3(
                    Mathf.Clamp(anchorPoint.x + r.x, -arena.HalfSize + 18f, arena.HalfSize - 18f),
                    0f,
                    Mathf.Clamp(anchorPoint.z + r.y, -arena.HalfSize + 18f, arena.HalfSize - 18f));
                if (!arena.IsBlocked(candidate, 1.8f))
                {
                    wanderTarget = candidate;
                    stateTimer = UnityEngine.Random.Range(3f, 6.5f);
                    return;
                }
            }
            wanderTarget = anchorPoint;
            stateTimer = 3f;
        }

        private void CacheAnimatorParams()
        {
            if (externalAnimator == null) return;
            foreach (var p in externalAnimator.parameters)
            {
                if (p.name == "Speed") hasAnimSpeed = true;
                else if (p.name == "IsStalking") hasAnimStalk = true;
                else if (p.name == "IsPouncing") hasAnimPounce = true;
                else if (p.name == "Telegraph") hasAnimTelegraph = true;
                else if (p.name == "Stunned") hasAnimStunned = true;
            }
        }

        private void OnDestroy()
        {
            Material[] mats = { mainMat, accentMat, darkMat, ringMat, eyeMat };
            foreach (var m in mats) if (m != null) Destroy(m);
        }
    }
}
