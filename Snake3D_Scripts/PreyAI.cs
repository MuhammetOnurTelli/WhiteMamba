using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Snake3D
{
    public enum PreyArchetype
    {
        Rabbit,
        Deer,
        Boar,
        GoldenStag,
        RiverFrog,
        Ibex
    }

    public struct PreySpec
    {
        public PreyArchetype archetype;
        public string label;
        public float baseSpeed;
        public float fleeSpeed;
        public float detectRadius;
        public float captureRadius;
        public float turnRate;
        public float scale;
        public int score;
        public int growth;
        public float hungerRestore;
        public float staminaRestore;
        public float bonusBoostSeconds;
        public bool isGolden;
        public bool canCharge;
        public Color primaryColor;
        public Color accentColor;
        public Color blipColor;
    }

    /// <summary>
    /// Havuzlanabilir yaban hayvanı AI birimi: prosedürel eklemli gövde (URP/SnakeBase uyumlu)
    /// + isteğe bağlı harici .glb/.fbx prefab kancası, kaçma/zig-zag/hamle davranışları ve toz izi.
    /// </summary>
    public class PreyAI : MonoBehaviour
    {
        private enum Behavior { Graze, Flee, Charge, ZigZag }

        public PreyArchetype Archetype { get; private set; }
        public PreySpec Spec { get; private set; }
        public bool Alive { get; private set; }
        public bool Dying { get { return tumbleTimer > 0f || IsSwallowing; } }
        public bool IsGrappled { get; private set; }
        public bool IsSwallowing { get; private set; }
        public bool IsDowned { get; private set; }
        public bool IsEnvenomed { get; private set; }
        public bool IsSleeping { get; private set; }
        public bool IsWounded { get; private set; }
        public float VenomProgress { get { return venomProgress; } }
        public bool IsEscapeImmune { get { return escapeImmunityTimer > 0f; } }
        public bool CanBeHuntedByPredator { get { return Alive && !IsGrappled && !IsSwallowing && !IsDowned; } }
        public float Alertness { get; private set; }
        public Vector3 Position { get { return transform.position; } }
        public Vector3 Forward { get { return transform.forward; } }

        private ArenaBuilder arena;
        private Transform visualRoot;
        private Transform[] legs;
        private Transform tail;
        private Transform halo;
        private Light beacon;
        private Behavior state;
        private Vector3 moveDir;
        private Vector3 wanderTarget;
        private Vector3 migrationGoal;
        private float migrationTimer;
        private float stateTimer;
        private float clock;
        private float dustTimer;
        private float scentTimer;
        private float startleTimer;
        private float tumbleTimer;
        private float escapeImmunityTimer;
        private float swallowTimer;
        private Vector3 swallowTargetPos;
        private float downedTimer;
        private float venomProgress;
        private float venomRate;
        private float venomScentTimer;
        private float woundedTimer;
        private float woundDropTimer;
        private float thermalLevel;
        private Color originalHaloColor;
        private Vector3 tumbleVelocity;
        private float bankAngle;
        private bool wasAlerted;
        private Animator externalAnimator;
        private bool hasAnimSpeed, hasAnimFlee, hasAnimCharge, hasAnimStartle, hasAnimHit;
        private float lifetime;
        private float age;
        private float zigSign = 1f;
        private Action<Vector3> onDust;
        private Action<Vector3, bool> onScent;
        private Action onAlert;
        private Action<Vector3> onLeafBurst;
        private Action<Vector3> onWaterRipple;
        private Action<Vector3> onVenomScent;
        private Action<Vector3> onInjuryDrop;
        private Action<Vector3> onThermalPrint;
        private Action<Vector3, bool> onVibration;
        private float rippleTimer;
        private float printTimer;

        private bool built;
        private Material mainMat, accentMat, darkMat, haloMat, frogEyeMat;

        public void BuildVisual(
            PreyArchetype archetype,
            PreySpec spec,
            GameObject customPrefab,
            Action<Vector3> dustCallback,
            Action<Vector3, bool> scentCallback = null,
            Action alertCallback = null,
            Action<Vector3> leafCallback = null,
            Action<Vector3> waterRippleCallback = null,
            Action<Vector3> venomScentCallback = null,
            Action<Vector3> injuryDropCallback = null,
            Action<Vector3> thermalPrintCallback = null,
            Action<Vector3, bool> vibrationCallback = null)
        {
            Archetype = archetype;
            Spec = spec;
            onDust = dustCallback;
            onScent = scentCallback;
            onAlert = alertCallback;
            onLeafBurst = leafCallback;
            onWaterRipple = waterRippleCallback;
            onVenomScent = venomScentCallback;
            onInjuryDrop = injuryDropCallback;
            onThermalPrint = thermalPrintCallback;
            onVibration = vibrationCallback;

            if (built) return;
            built = true;

            visualRoot = new GameObject("Visual").transform;
            visualRoot.SetParent(transform, false);

            mainMat = VisualFactory.CreateMaterial(
                spec.primaryColor,
                spec.isGolden ? 0.55f : 0.0f,
                spec.isGolden ? 0.92f : 0.34f,
                spec.isGolden ? 0.94f : 0.04f);

            accentMat = VisualFactory.CreateMaterial(
                spec.accentColor,
                spec.isGolden ? 0.95f : 0.02f,
                spec.isGolden ? 0.88f : 0.25f,
                spec.isGolden ? 0.82f : 0.02f);

            darkMat = VisualFactory.CreateMaterial(new Color(0.08f, 0.07f, 0.06f), 0f, 0.6f, 0.1f);
            originalHaloColor = spec.blipColor;
            haloMat = VisualFactory.CreateMaterial(spec.blipColor, spec.isGolden ? 2.2f : 1.0f, 0.4f);

            var custom = customPrefab != null
                ? VisualFactory.InstantiateNormalizedModel(null, visualRoot, spec.scale * 1.45f, true, spec.isGolden ? mainMat : null, customPrefab)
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
                    case PreyArchetype.Rabbit:
                        BuildRabbit();
                        break;
                    case PreyArchetype.Boar:
                        BuildBoar();
                        break;
                    case PreyArchetype.Deer:
                    case PreyArchetype.GoldenStag:
                        BuildDeer(archetype == PreyArchetype.GoldenStag);
                        break;
                    case PreyArchetype.RiverFrog:
                        BuildFrog();
                        break;
                    case PreyArchetype.Ibex:
                        BuildIbex();
                        break;
                }
            }

            // Zemin okunurluğu için hafif temas halkası (uzak çim/orman örtüsünde av seçilir kalsın).
            var ring = VisualFactory.Part(PrimitiveType.Cylinder, "GroundHalo", transform,
                new Vector3(0f, 0.02f, 0f),
                new Vector3(spec.scale * (spec.isGolden ? 1.8f : 1.25f), 0.01f, spec.scale * (spec.isGolden ? 1.8f : 1.25f)),
                haloMat);
            var ringRenderer = ring.GetComponent<Renderer>();
            ringRenderer.shadowCastingMode = ShadowCastingMode.Off;
            ringRenderer.receiveShadows = false;
            halo = ring.transform;

            if (spec.isGolden)
            {
                beacon = gameObject.AddComponent<Light>();
                beacon.type = LightType.Point;
                beacon.color = new Color(1f, 0.82f, 0.25f);
                beacon.range = 6.5f;
                beacon.intensity = 2.6f;
            }
        }

        private void BuildRabbit()
        {
            legs = new Transform[4];
            float s = Spec.scale;
            VisualFactory.Part(PrimitiveType.Sphere, "Body", visualRoot, new Vector3(0f, 0.28f * s, 0f), new Vector3(0.46f * s, 0.42f * s, 0.68f * s), mainMat);
            VisualFactory.Part(PrimitiveType.Sphere, "Head", visualRoot, new Vector3(0f, 0.48f * s, 0.34f * s), new Vector3(0.32f * s, 0.28f * s, 0.38f * s), mainMat);
            VisualFactory.Part(PrimitiveType.Sphere, "Nose", visualRoot, new Vector3(0f, 0.46f * s, 0.52f * s), Vector3.one * (0.08f * s), accentMat);

            for (int side = -1; side <= 1; side += 2)
            {
                var ear = VisualFactory.Part(PrimitiveType.Capsule, "Ear", visualRoot,
                    new Vector3(0.10f * side * s, 0.78f * s, 0.26f * s), new Vector3(0.08f * s, 0.24f * s, 0.06f * s), accentMat);
                ear.transform.localRotation = Quaternion.Euler(-16f, 0f, 12f * side);
                VisualFactory.Part(PrimitiveType.Sphere, "Eye", visualRoot, new Vector3(0.14f * side * s, 0.52f * s, 0.44f * s), Vector3.one * (0.055f * s), darkMat);
            }

            tail = VisualFactory.Part(PrimitiveType.Sphere, "Tail", visualRoot, new Vector3(0f, 0.28f * s, -0.38f * s), Vector3.one * (0.18f * s), accentMat).transform;
            legs[0] = MakeLeg("FL", new Vector3(-0.15f * s, 0.16f * s, 0.20f * s), 0.09f * s, 0.16f * s, mainMat);
            legs[1] = MakeLeg("FR", new Vector3(0.15f * s, 0.16f * s, 0.20f * s), 0.09f * s, 0.16f * s, mainMat);
            legs[2] = MakeLeg("BL", new Vector3(-0.18f * s, 0.20f * s, -0.18f * s), 0.12f * s, 0.22f * s, mainMat);
            legs[3] = MakeLeg("BR", new Vector3(0.18f * s, 0.20f * s, -0.18f * s), 0.12f * s, 0.22f * s, mainMat);
        }

        private void BuildBoar()
        {
            legs = new Transform[4];
            float s = Spec.scale;
            VisualFactory.Part(PrimitiveType.Sphere, "Body", visualRoot, new Vector3(0f, 0.52f * s, 0f), new Vector3(0.76f * s, 0.68f * s, 1.18f * s), mainMat);
            VisualFactory.Part(PrimitiveType.Cube, "Mane", visualRoot, new Vector3(0f, 0.86f * s, 0.12f * s), new Vector3(0.18f * s, 0.20f * s, 0.78f * s), darkMat);
            VisualFactory.Part(PrimitiveType.Sphere, "Head", visualRoot, new Vector3(0f, 0.54f * s, 0.62f * s), new Vector3(0.56f * s, 0.52f * s, 0.56f * s), mainMat);
            VisualFactory.Part(PrimitiveType.Cylinder, "Snout", visualRoot, new Vector3(0f, 0.44f * s, 0.90f * s), new Vector3(0.28f * s, 0.16f * s, 0.24f * s), accentMat)
                .transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            for (int side = -1; side <= 1; side += 2)
            {
                var tusk = VisualFactory.Part(PrimitiveType.Cylinder, "Tusk", visualRoot,
                    new Vector3(0.20f * side * s, 0.42f * s, 0.88f * s), new Vector3(0.06f * s, 0.20f * s, 0.06f * s), accentMat);
                tusk.transform.localRotation = Quaternion.Euler(35f, 0f, -35f * side);
                VisualFactory.Part(PrimitiveType.Sphere, "Eye", visualRoot, new Vector3(0.22f * side * s, 0.64f * s, 0.78f * s), Vector3.one * (0.07f * s), darkMat);
                var ear = VisualFactory.Part(PrimitiveType.Cube, "Ear", visualRoot, new Vector3(0.22f * side * s, 0.82f * s, 0.50f * s), new Vector3(0.10f * s, 0.18f * s, 0.06f * s), darkMat);
                ear.transform.localRotation = Quaternion.Euler(0f, 0f, -18f * side);
            }

            tail = VisualFactory.Part(PrimitiveType.Cylinder, "Tail", visualRoot, new Vector3(0f, 0.56f * s, -0.66f * s), new Vector3(0.06f * s, 0.22f * s, 0.06f * s), darkMat).transform;
            tail.localRotation = Quaternion.Euler(-45f, 0f, 0f);

            legs[0] = MakeLeg("FL", new Vector3(-0.24f * s, 0.24f * s, 0.34f * s), 0.14f * s, 0.28f * s, darkMat);
            legs[1] = MakeLeg("FR", new Vector3(0.24f * s, 0.24f * s, 0.34f * s), 0.14f * s, 0.28f * s, darkMat);
            legs[2] = MakeLeg("BL", new Vector3(-0.25f * s, 0.24f * s, -0.34f * s), 0.15f * s, 0.28f * s, darkMat);
            legs[3] = MakeLeg("BR", new Vector3(0.25f * s, 0.24f * s, -0.34f * s), 0.15f * s, 0.28f * s, darkMat);
        }

        private void BuildDeer(bool stag)
        {
            legs = new Transform[4];
            float s = Spec.scale;
            VisualFactory.Part(PrimitiveType.Sphere, "Body", visualRoot, new Vector3(0f, 0.82f * s, 0f), new Vector3(0.62f * s, 0.58f * s, 1.32f * s), mainMat);
            var neck = VisualFactory.Part(PrimitiveType.Cylinder, "Neck", visualRoot, new Vector3(0f, 1.18f * s, 0.52f * s), new Vector3(0.24f * s, 0.40f * s, 0.24f * s), mainMat);
            neck.transform.localRotation = Quaternion.Euler(28f, 0f, 0f);
            VisualFactory.Part(PrimitiveType.Sphere, "Head", visualRoot, new Vector3(0f, 1.50f * s, 0.72f * s), new Vector3(0.32f * s, 0.28f * s, 0.52f * s), mainMat);
            VisualFactory.Part(PrimitiveType.Sphere, "Nose", visualRoot, new Vector3(0f, 1.46f * s, 0.96f * s), Vector3.one * (0.10f * s), stag ? accentMat : darkMat);

            for (int side = -1; side <= 1; side += 2)
            {
                VisualFactory.Part(PrimitiveType.Sphere, "Eye", visualRoot, new Vector3(0.14f * side * s, 1.54f * s, 0.76f * s), Vector3.one * (0.065f * s), darkMat);
                var ear = VisualFactory.Part(PrimitiveType.Sphere, "Ear", visualRoot, new Vector3(0.18f * side * s, 1.66f * s, 0.58f * s), new Vector3(0.10f * s, 0.22f * s, 0.06f * s), mainMat);
                ear.transform.localRotation = Quaternion.Euler(-22f, 0f, -32f * side);

                if (stag)
                {
                    var stem = VisualFactory.Part(PrimitiveType.Cylinder, "AntlerStem", visualRoot,
                        new Vector3(0.14f * side * s, 1.88f * s, 0.56f * s), new Vector3(0.055f * s, 0.34f * s, 0.055f * s), accentMat);
                    stem.transform.localRotation = Quaternion.Euler(-16f, 0f, -26f * side);
                    var prong = VisualFactory.Part(PrimitiveType.Cylinder, "AntlerProng", visualRoot,
                        new Vector3(0.30f * side * s, 2.08f * s, 0.62f * s), new Vector3(0.042f * s, 0.22f * s, 0.042f * s), accentMat);
                    prong.transform.localRotation = Quaternion.Euler(22f, 0f, -52f * side);
                }
            }

            tail = VisualFactory.Part(PrimitiveType.Sphere, "Tail", visualRoot, new Vector3(0f, 0.88f * s, -0.68f * s), new Vector3(0.14f * s, 0.22f * s, 0.14f * s), accentMat).transform;
            legs[0] = MakeLeg("FL", new Vector3(-0.20f * s, 0.42f * s, 0.42f * s), 0.10f * s, 0.46f * s, stag ? mainMat : darkMat);
            legs[1] = MakeLeg("FR", new Vector3(0.20f * s, 0.42f * s, 0.42f * s), 0.10f * s, 0.46f * s, stag ? mainMat : darkMat);
            legs[2] = MakeLeg("BL", new Vector3(-0.21f * s, 0.42f * s, -0.44f * s), 0.11f * s, 0.46f * s, stag ? mainMat : darkMat);
            legs[3] = MakeLeg("BR", new Vector3(0.21f * s, 0.42f * s, -0.44f * s), 0.11f * s, 0.46f * s, stag ? mainMat : darkMat);
        }

        private void BuildFrog()
        {
            legs = new Transform[4];
            float s = Spec.scale;
            // Basık amfibi gövde, açık renk karın ve iri arka sıçrama bacakları
            VisualFactory.Part(PrimitiveType.Sphere, "Body", visualRoot, new Vector3(0f, 0.22f * s, 0f), new Vector3(0.56f * s, 0.30f * s, 0.64f * s), mainMat);
            VisualFactory.Part(PrimitiveType.Sphere, "Belly", visualRoot, new Vector3(0f, 0.14f * s, 0.06f * s), new Vector3(0.46f * s, 0.18f * s, 0.54f * s), accentMat);
            VisualFactory.Part(PrimitiveType.Sphere, "Head", visualRoot, new Vector3(0f, 0.28f * s, 0.34f * s), new Vector3(0.48f * s, 0.24f * s, 0.36f * s), mainMat);

            frogEyeMat = VisualFactory.CreateMaterial(new Color(0.98f, 0.82f, 0.14f), 0.2f, 0.96f, 0.1f);
            for (int side = -1; side <= 1; side += 2)
            {
                VisualFactory.Part(PrimitiveType.Sphere, "EyeSocket", visualRoot, new Vector3(0.18f * side * s, 0.40f * s, 0.38f * s), Vector3.one * (0.14f * s), frogEyeMat);
                VisualFactory.Part(PrimitiveType.Sphere, "Pupil", visualRoot, new Vector3(0.20f * side * s, 0.42f * s, 0.43f * s), new Vector3(0.06f * s, 0.04f * s, 0.05f * s), darkMat);
            }

            legs[0] = MakeLeg("FL", new Vector3(-0.22f * s, 0.12f * s, 0.20f * s), 0.08f * s, 0.12f * s, mainMat);
            legs[1] = MakeLeg("FR", new Vector3(0.22f * s, 0.12f * s, 0.20f * s), 0.08f * s, 0.12f * s, mainMat);
            legs[2] = MakeLeg("BL", new Vector3(-0.28f * s, 0.16f * s, -0.18f * s), 0.16f * s, 0.22f * s, accentMat);
            legs[3] = MakeLeg("BR", new Vector3(0.28f * s, 0.16f * s, -0.18f * s), 0.16f * s, 0.22f * s, accentMat);
        }

        private void BuildIbex()
        {
            legs = new Transform[4];
            float s = Spec.scale;
            // Çevik dağ keçisi: kaslı sırt gövdesi, sakal ve geriye kıvrılan uzun boynuzlar
            VisualFactory.Part(PrimitiveType.Sphere, "Body", visualRoot, new Vector3(0f, 0.72f * s, 0f), new Vector3(0.58f * s, 0.56f * s, 1.18f * s), mainMat);
            var neck = VisualFactory.Part(PrimitiveType.Cylinder, "Neck", visualRoot, new Vector3(0f, 1.04f * s, 0.44f * s), new Vector3(0.24f * s, 0.32f * s, 0.24f * s), mainMat);
            neck.transform.localRotation = Quaternion.Euler(24f, 0f, 0f);
            VisualFactory.Part(PrimitiveType.Sphere, "Head", visualRoot, new Vector3(0f, 1.28f * s, 0.66f * s), new Vector3(0.30f * s, 0.26f * s, 0.46f * s), mainMat);
            VisualFactory.Part(PrimitiveType.Capsule, "Beard", visualRoot, new Vector3(0f, 1.08f * s, 0.78f * s), new Vector3(0.08f * s, 0.16f * s, 0.08f * s), darkMat);

            for (int side = -1; side <= 1; side += 2)
            {
                VisualFactory.Part(PrimitiveType.Sphere, "Eye", visualRoot, new Vector3(0.13f * side * s, 1.32f * s, 0.72f * s), Vector3.one * (0.06f * s), darkMat);
                var hornBase = VisualFactory.Part(PrimitiveType.Cylinder, "HornBase", visualRoot,
                    new Vector3(0.10f * side * s, 1.54f * s, 0.52f * s), new Vector3(0.06f * s, 0.28f * s, 0.06f * s), accentMat);
                hornBase.transform.localRotation = Quaternion.Euler(-38f, 0f, -18f * side);
                var hornTip = VisualFactory.Part(PrimitiveType.Cylinder, "HornTip", visualRoot,
                    new Vector3(0.18f * side * s, 1.66f * s, 0.22f * s), new Vector3(0.045f * s, 0.28f * s, 0.045f * s), darkMat);
                hornTip.transform.localRotation = Quaternion.Euler(-78f, 0f, -24f * side);
            }

            tail = VisualFactory.Part(PrimitiveType.Sphere, "Tail", visualRoot, new Vector3(0f, 0.80f * s, -0.60f * s), new Vector3(0.12f * s, 0.16f * s, 0.12f * s), darkMat).transform;
            legs[0] = MakeLeg("FL", new Vector3(-0.18f * s, 0.36f * s, 0.36f * s), 0.11f * s, 0.38f * s, darkMat);
            legs[1] = MakeLeg("FR", new Vector3(0.18f * s, 0.36f * s, 0.36f * s), 0.11f * s, 0.38f * s, darkMat);
            legs[2] = MakeLeg("BL", new Vector3(-0.19f * s, 0.36f * s, -0.38f * s), 0.12f * s, 0.38f * s, darkMat);
            legs[3] = MakeLeg("BR", new Vector3(0.19f * s, 0.36f * s, -0.38f * s), 0.12f * s, 0.38f * s, darkMat);
        }

        private Transform MakeLeg(string legName, Vector3 localPos, float width, float halfHeight, Material mat)
        {
            var pivot = new GameObject(legName).transform;
            pivot.SetParent(visualRoot, false);
            pivot.localPosition = new Vector3(localPos.x, localPos.y + halfHeight * 0.6f, localPos.z);
            VisualFactory.Part(PrimitiveType.Capsule, "Mesh", pivot, new Vector3(0f, -halfHeight * 0.6f, 0f),
                new Vector3(width, halfHeight, width), mat);
            return pivot;
        }

        public void Activate(ArenaBuilder arenaRef, Vector3 spawnPos, float maxLifetime = 0f)
        {
            arena = arenaRef;
            float gy = arena != null ? arena.GetHeightAt(spawnPos.x, spawnPos.z) : 0f;
            Vector3 gn = arena != null ? arena.GetNormalAt(spawnPos.x, spawnPos.z) : Vector3.up;
            transform.position = new Vector3(spawnPos.x, gy, spawnPos.z);
            float yaw = UnityEngine.Random.Range(0f, 360f);
            moveDir = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            Vector3 slopeFwd = Vector3.ProjectOnPlane(moveDir, gn);
            transform.rotation = Quaternion.LookRotation(slopeFwd.sqrMagnitude > 0.0001f ? slopeFwd.normalized : moveDir, gn);
            state = Behavior.Graze;
            stateTimer = UnityEngine.Random.Range(1.5f, 4.0f);
            clock = UnityEngine.Random.Range(0f, 6f);
            age = 0f;
            lifetime = maxLifetime;
            dustTimer = 0f;
            scentTimer = 0f;
            rippleTimer = 0f;
            startleTimer = 0f;
            tumbleTimer = 0f;
            escapeImmunityTimer = 0f;
            swallowTimer = 0f;
            downedTimer = 0f;
            IsGrappled = false;
            IsSwallowing = false;
            IsDowned = false;
            IsEnvenomed = false;
            IsSleeping = false;
            IsWounded = false;
            woundedTimer = 0f;
            woundDropTimer = 0f;
            migrationTimer = 0f;
            venomProgress = 0f;
            venomRate = 0f;
            venomScentTimer = 0f;
            SetThermalHighlight(0f);
            if (haloMat != null)
            {
                if (haloMat.HasProperty("_BaseColor")) haloMat.SetColor("_BaseColor", originalHaloColor);
                if (haloMat.HasProperty("_Color")) haloMat.SetColor("_Color", originalHaloColor);
                if (haloMat.HasProperty("_EmissionColor")) haloMat.SetColor("_EmissionColor", originalHaloColor * (Spec.isGolden ? 2.2f : 1.0f));
            }
            bankAngle = 0f;
            Alertness = 0f;
            wasAlerted = false;
            visualRoot.localRotation = Quaternion.identity;
            visualRoot.localScale = Vector3.one;
            zigSign = UnityEngine.Random.value < 0.5f ? -1f : 1f;
            PickWanderTarget();
            Alive = true;
            gameObject.SetActive(true);
            visualRoot.gameObject.SetActive(true);
            halo.gameObject.SetActive(true);
            if (beacon != null) beacon.enabled = true;
        }

        /// <summary>Yakalama anında kısa darbe savrulma/takla animasyonu başlatır (havuzdan hemen önce).</summary>
        public void BeginCaptureTumble(Vector3 impactDir)
        {
            Alive = false;
            tumbleTimer = 0.24f;
            Vector3 d = impactDir.sqrMagnitude > 0.001f ? impactDir.normalized : Vector3.forward;
            tumbleVelocity = d * 6.5f + Vector3.up * 5.2f;
            if (halo != null) halo.gameObject.SetActive(false);
            if (beacon != null) beacon.enabled = false;
            if (externalAnimator != null && hasAnimHit) externalAnimator.SetTrigger("Hit");
        }

        public void Deactivate()
        {
            Alive = false;
            IsGrappled = false;
            IsSwallowing = false;
            IsDowned = false;
            IsEnvenomed = false;
            IsSleeping = false;
            IsWounded = false;
            woundedTimer = 0f;
            woundDropTimer = 0f;
            migrationTimer = 0f;
            venomProgress = 0f;
            venomRate = 0f;
            SetThermalHighlight(0f);
            escapeImmunityTimer = 0f;
            swallowTimer = 0f;
            downedTimer = 0f;
            tumbleTimer = 0f;
            if (visualRoot != null)
            {
                visualRoot.localPosition = Vector3.zero;
                visualRoot.localRotation = Quaternion.identity;
                visualRoot.localScale = Vector3.one;
            }
            gameObject.SetActive(false);
        }

        public void BeginGrapple()
        {
            IsGrappled = true;
            IsDowned = false;
            state = Behavior.Flee;
            if (halo != null) halo.gameObject.SetActive(false);
        }

        public void ReleaseFromGrapple(Vector3 escapeDir)
        {
            IsGrappled = false;
            IsWounded = true;
            woundedTimer = 16f;
            woundDropTimer = 0f;
            escapeImmunityTimer = 1.6f;
            startleTimer = 0.28f;
            escapeDir.y = 0f;
            if (escapeDir.sqrMagnitude > 0.001f) moveDir = escapeDir.normalized;
            if (visualRoot != null)
            {
                visualRoot.localPosition = Vector3.zero;
                visualRoot.localRotation = Quaternion.identity;
                visualRoot.localScale = Vector3.one;
            }
            if (halo != null) halo.gameObject.SetActive(true);
        }

        public void BeginSwallow(Vector3 mouthPos)
        {
            Alive = false;
            IsGrappled = false;
            IsDowned = false;
            IsSwallowing = true;
            swallowTimer = 0.36f;
            swallowTargetPos = mouthPos;
            if (halo != null) halo.gameObject.SetActive(false);
            if (beacon != null) beacon.enabled = false;
            if (externalAnimator != null && hasAnimHit) externalAnimator.SetTrigger("Hit");
        }

        /// <summary>Kurt veya puma tarafından devrilen av: leş/fırsat ganimeti olarak yerde kalır.</summary>
        public void BeginDownedCarcass(float duration = 12f)
        {
            IsDowned = true;
            IsGrappled = false;
            downedTimer = duration;
            if (visualRoot != null)
            {
                visualRoot.localPosition = new Vector3(0f, 0.14f * Spec.scale, 0f);
                visualRoot.localRotation = Quaternion.Euler(0f, 0f, 82f);
            }
            if (halo != null) halo.gameObject.SetActive(true);
            if (haloMat != null)
            {
                Color scav = new Color(1.0f, 0.72f, 0.18f);
                if (haloMat.HasProperty("_BaseColor")) haloMat.SetColor("_BaseColor", scav);
                if (haloMat.HasProperty("_Color")) haloMat.SetColor("_Color", scav);
                if (haloMat.HasProperty("_EmissionColor"))
                {
                    haloMat.EnableKeyword("_EMISSION");
                    haloMat.SetColor("_EmissionColor", scav * 1.9f);
                }
            }
        }

        /// <summary>Yırtıcı bir avı devirdiğinde leş olarak yerde bırakır (oyuncu çalabilir/toplayabilir).</summary>
        public void BeginPredatorSteal(Vector3 impulseDir)
        {
            BeginDownedCarcass(12f);
        }

        public void SetMigrationGoal(Vector3 dest, float duration)
        {
            migrationGoal = dest;
            migrationTimer = Mathf.Max(0f, duration);
            wanderTarget = dest;
        }

        public void ApplyVenom(float potency = 1f)
        {
            IsEnvenomed = true;
            IsSleeping = false;
            venomRate = 0.22f * Mathf.Max(0.6f, potency);
            venomScentTimer = 0f;
            wasAlerted = true;
            startleTimer = 0.26f;
            if (onVenomScent != null) onVenomScent(transform.position);
        }

        public void SetThermalHighlight(float amount)
        {
            float t = Mathf.Clamp01(amount);
            if (Mathf.Abs(t - thermalLevel) < 0.02f) return;
            thermalLevel = t;
            bool coldBlooded = Archetype == PreyArchetype.RiverFrog;
            Color warm = coldBlooded ? new Color(0.28f, 0.72f, 1.0f) * 0.9f : GameSettings.Current.GetPreyThermalColor();

            ApplyThermalToMat(mainMat, warm, t, Spec.isGolden ? Spec.primaryColor * 0.55f : Color.black);
            ApplyThermalToMat(accentMat, warm * 1.1f, t, Spec.isGolden ? Spec.accentColor * 0.95f : Color.black);
        }

        private static void ApplyThermalToMat(Material mat, Color thermalColor, float amount, Color baseEmission)
        {
            if (mat == null || !mat.HasProperty("_EmissionColor")) return;
            Color target = Color.Lerp(baseEmission, thermalColor, amount);
            if (target.maxColorComponent > 0.01f)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", target);
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", Color.black);
            }
        }

        /// <summary>Avı bir kare günceller. Ömür veya yutulma/takla süresi dolduysa false döner.</summary>
        public bool Tick(
            float dt,
            Vector3 snakePos,
            Vector3 snakeForward,
            Vector3 herdCentroid = default(Vector3),
            bool hasHerdCentroid = false,
            Vector3 predatorThreatPos = default(Vector3),
            bool hasPredatorThreat = false,
            float stealthDetectMult = 1f,
            bool isNight = false,
            bool snakeInWater = false)
        {
            if (escapeImmunityTimer > 0f) escapeImmunityTimer = Mathf.Max(0f, escapeImmunityTimer - dt);
            if (IsWounded)
            {
                woundedTimer -= dt;
                woundDropTimer -= dt;
                if (woundDropTimer <= 0f && onInjuryDrop != null)
                {
                    woundDropTimer = 0.55f;
                    onInjuryDrop(transform.position);
                }
                if (woundedTimer <= 0f) IsWounded = false;
            }

            if (IsSwallowing)
            {
                swallowTimer -= dt;
                float u = 1f - Mathf.Clamp01(swallowTimer / 0.36f);
                transform.position = Vector3.Lerp(transform.position, swallowTargetPos, 1f - Mathf.Exp(-14f * dt));
                visualRoot.localScale = Vector3.one * Mathf.Lerp(1f, 0.04f, u * u);
                visualRoot.Rotate(240f * dt, 0f, 180f * dt);
                if (swallowTimer <= 0f)
                {
                    Deactivate();
                    return false;
                }
                return true;
            }

            if (tumbleTimer > 0f)
            {
                tumbleTimer -= dt;
                tumbleVelocity += Vector3.down * (18f * dt);
                transform.position += tumbleVelocity * dt;
                visualRoot.Rotate(480f * dt, 300f * dt, 220f * dt);
                float sc = Mathf.Clamp01(tumbleTimer / 0.24f);
                visualRoot.localScale = Vector3.one * sc;
                if (tumbleTimer <= 0f)
                {
                    Deactivate();
                    return false;
                }
                return true;
            }
            if (!Alive) return false;
            clock += dt;
            age += dt;

            if (IsDowned)
            {
                downedTimer -= dt;
                if (halo != null)
                {
                    float pulse = 1f + Mathf.Sin(clock * 6.5f) * 0.24f;
                    halo.localScale = new Vector3(Spec.scale * 1.95f * pulse, 0.012f, Spec.scale * 1.95f * pulse);
                }
                scentTimer -= dt;
                if (scentTimer <= 0f && onScent != null)
                {
                    scentTimer = 0.55f;
                    onScent(transform.position, true);
                }
                if (downedTimer <= 0f)
                {
                    Deactivate();
                    return false;
                }
                return true;
            }

            if (IsGrappled)
            {
                // Boğma sırasında av yerinde çırpınır ve toz kaldırır.
                float shake = Mathf.Sin(clock * 46f);
                visualRoot.localPosition = new Vector3(shake * 0.08f, Mathf.Abs(Mathf.Sin(clock * 28f)) * 0.14f, Mathf.Cos(clock * 38f) * 0.06f);
                visualRoot.localRotation = Quaternion.Euler(Mathf.Sin(clock * 34f) * 14f, shake * 12f, Mathf.Sin(clock * 26f) * 18f);
                dustTimer -= dt;
                if (dustTimer <= 0f && onDust != null)
                {
                    dustTimer = 0.18f;
                    onDust(transform.position);
                }
                return true;
            }

            if (lifetime > 0f && age >= lifetime)
            {
                Deactivate();
                return false;
            }

            // Nadir altın geyik son 3 saniyede yanıp söner.
            if (lifetime > 0f && lifetime - age < 3f)
            {
                bool vis = Mathf.Repeat(clock * 6f, 1f) > 0.35f;
                visualRoot.gameObject.SetActive(vis);
                halo.gameObject.SetActive(vis);
                if (beacon != null) beacon.enabled = vis;
            }

            Vector3 toSnake = snakePos - transform.position;
            toSnake.y = 0f;
            float distToSnake = toSnake.magnitude;

            Vector3 threatVec = toSnake;
            float distToThreat = distToSnake;
            bool threatIsPredator = false;
            if (hasPredatorThreat)
            {
                Vector3 toPred = predatorThreatPos - transform.position;
                toPred.y = 0f;
                float distToPred = toPred.magnitude;
                if (distToPred < distToThreat)
                {
                    distToThreat = distToPred;
                    threatVec = toPred;
                    threatIsPredator = true;
                }
            }

            if (IsEnvenomed && !IsDowned)
            {
                venomProgress = Mathf.Clamp01(venomProgress + venomRate * dt);
                venomScentTimer -= dt;
                if (venomScentTimer <= 0f && onVenomScent != null)
                {
                    venomScentTimer = 0.24f;
                    onVenomScent(transform.position);
                }
                if (venomProgress >= 1f)
                {
                    IsEnvenomed = false;
                    BeginDownedCarcass(14f);
                    return true;
                }
            }

            Vector3 desiredDir = moveDir;
            float speed = Spec.baseSpeed;
            bool urgent = false;
            float effectiveDetect = Spec.detectRadius * Mathf.Clamp(stealthDetectMult, 0.30f, 1.0f);
            if (snakeInWater && Archetype == PreyArchetype.RiverFrog) effectiveDetect *= 0.55f;
            if (IsSleeping) effectiveDetect *= 0.52f;

            if (distToThreat < effectiveDetect || IsEnvenomed)
            {
                IsSleeping = false;
                float prox = Mathf.Clamp01(1f - distToThreat / Mathf.Max(0.1f, effectiveDetect));
                Alertness = Mathf.Clamp01(Alertness + (0.9f + prox * 1.6f) * dt);
                if (!wasAlerted)
                {
                    wasAlerted = true;
                    startleTimer = 0.24f;
                    if (!threatIsPredator && onAlert != null) onAlert();
                    if (onLeafBurst != null && Archetype != PreyArchetype.RiverFrog) onLeafBurst(transform.position);
                    if (externalAnimator != null && hasAnimStartle) externalAnimator.SetTrigger("Startle");
                }
                urgent = true;
                Vector3 away = distToThreat > 0.01f ? -threatVec / distToThreat : -snakeForward;

                if (Spec.canCharge && !threatIsPredator && !IsEnvenomed && distToThreat > 4.2f && distToThreat < 10.5f)
                {
                    stateTimer -= dt;
                    if (stateTimer <= 0f)
                    {
                        if (state == Behavior.Charge)
                        {
                            state = Behavior.ZigZag;
                            zigSign = -zigSign;
                            stateTimer = 0.85f;
                        }
                        else
                        {
                            state = Behavior.Charge;
                            stateTimer = 0.65f;
                        }
                    }

                    if (state == Behavior.Charge)
                    {
                        // Kısa aldatıcı hamle: yılana açılı yaklaşır (yakalama fırsatı doğurur!)
                        desiredDir = Vector3.Slerp(threatVec.normalized, away, 0.25f).normalized;
                        speed = Spec.fleeSpeed * 1.05f;
                    }
                    else
                    {
                        Vector3 side = new Vector3(-away.z, 0f, away.x) * zigSign;
                        desiredDir = (away * 0.72f + side * 0.68f).normalized;
                        speed = Spec.fleeSpeed;
                    }
                }
                else
                {
                    state = Behavior.Flee;
                    stateTimer -= dt;
                    if (stateTimer <= 0f)
                    {
                        zigSign = -zigSign;
                        stateTimer = Archetype == PreyArchetype.Rabbit || Archetype == PreyArchetype.RiverFrog
                            ? UnityEngine.Random.Range(0.45f, 0.95f)
                            : UnityEngine.Random.Range(0.8f, 1.5f);
                    }
                    float weave = Archetype == PreyArchetype.Rabbit ? 0.55f : (Archetype == PreyArchetype.RiverFrog ? 0.42f : 0.28f);
                    Vector3 perp = new Vector3(-away.z, 0f, away.x) * zigSign;
                    desiredDir = (away + perp * weave).normalized;
                    if (hasHerdCentroid && (Archetype == PreyArchetype.Deer || Archetype == PreyArchetype.GoldenStag))
                    {
                        Vector3 toHerd = herdCentroid - transform.position;
                        toHerd.y = 0f;
                        if (toHerd.sqrMagnitude > 36f)
                            desiredDir = (desiredDir + toHerd.normalized * 0.28f).normalized;
                    }
                    speed = Spec.fleeSpeed * Mathf.Lerp(0.92f, 1.06f, Alertness);
                }
                if (IsEnvenomed)
                    speed *= Mathf.Lerp(1.0f, 0.35f, venomProgress);
                if (IsWounded)
                    speed *= 0.62f;
            }
            else
            {
                Alertness = Mathf.MoveTowards(Alertness, 0f, dt * 0.35f);
                wasAlerted = false;
                state = Behavior.Graze;
                if (isNight && (Archetype == PreyArchetype.Rabbit || Archetype == PreyArchetype.Deer))
                {
                    IsSleeping = true;
                    speed = 0f;
                    desiredDir = moveDir;
                }
                else if (migrationTimer > 0f)
                {
                    migrationTimer -= dt;
                    IsSleeping = false;
                    Vector3 toMig = migrationGoal - transform.position;
                    toMig.y = 0f;
                    desiredDir = toMig.sqrMagnitude > 4f ? toMig.normalized : moveDir;
                    speed = Spec.baseSpeed * 1.05f;
                }
                else
                {
                    IsSleeping = false;
                    stateTimer -= dt;
                    Vector3 toTarget = wanderTarget - transform.position;
                    toTarget.y = 0f;
                    if (stateTimer <= 0f || toTarget.sqrMagnitude < 4f)
                        PickWanderTarget();
                    desiredDir = toTarget.sqrMagnitude > 0.01f ? toTarget.normalized : moveDir;
                    if (hasHerdCentroid && (Archetype == PreyArchetype.Deer || Archetype == PreyArchetype.GoldenStag))
                    {
                        Vector3 toHerd = herdCentroid - transform.position;
                        toHerd.y = 0f;
                        if (toHerd.sqrMagnitude > 64f)
                            desiredDir = (desiredDir * 0.72f + toHerd.normalized * 0.28f).normalized;
                    }
                    speed = Spec.baseSpeed * 0.52f;
                }
            }

            // Engel, sınır ve dik yamaç kaçınma (uzamsal ızgara ile O(1))
            Vector3 avoid = arena.GetAvoidanceVector(transform.position, 3.2f);
            float rim = arena.HalfSize - 11f;
            if (Mathf.Abs(transform.position.x) > rim) avoid.x -= Mathf.Sign(transform.position.x) * 1.6f;
            if (Mathf.Abs(transform.position.z) > rim) avoid.z -= Mathf.Sign(transform.position.z) * 1.6f;

            Vector3 currentNormal = arena.GetNormalAt(transform.position.x, transform.position.z);
            if (currentNormal.y < 0.78f)
            {
                avoid.x += currentNormal.x * 1.8f;
                avoid.z += currentNormal.z * 1.8f;
            }

            desiredDir = (desiredDir + avoid * 1.65f);
            desiredDir.y = 0f;
            if (desiredDir.sqrMagnitude > 0.0001f) desiredDir.Normalize();
            else desiredDir = moveDir;

            float turnDelta = Vector3.SignedAngle(moveDir, desiredDir, Vector3.up);
            moveDir = Vector3.Slerp(moveDir, desiredDir, 1f - Mathf.Exp(-Spec.turnRate * dt)).normalized;
            bankAngle = Mathf.Lerp(bankAngle, Mathf.Clamp(-turnDelta * 0.45f, -18f, 18f), 1f - Mathf.Exp(-9f * dt));

            Vector3 nextPos = transform.position + moveDir * (speed * dt);
            nextPos.x = Mathf.Clamp(nextPos.x, -arena.HalfSize + 4.5f, arena.HalfSize - 4.5f);
            nextPos.z = Mathf.Clamp(nextPos.z, -arena.HalfSize + 4.5f, arena.HalfSize - 4.5f);

            if (!arena.IsBlocked(nextPos, Spec.scale * 0.55f))
            {
                transform.position = nextPos;
            }
            else
            {
                Vector3 slide = new Vector3(-moveDir.z, 0f, moveDir.x) * zigSign;
                Vector3 altPos = transform.position + slide * (speed * dt);
                if (!arena.IsBlocked(altPos, Spec.scale * 0.5f))
                    transform.position = altPos;
                moveDir = Vector3.Slerp(moveDir, slide, 0.5f).normalized;
            }

            float groundY = arena.GetHeightAt(transform.position.x, transform.position.z);
            Vector3 groundNormal = arena.GetNormalAt(transform.position.x, transform.position.z);
            bool inWater = groundY < arena.WaterLevel;
            float standY = (Archetype == PreyArchetype.RiverFrog && inWater)
                ? Mathf.Max(groundY, arena.WaterLevel - 0.08f)
                : groundY;
            transform.position = new Vector3(transform.position.x, standY, transform.position.z);

            if (Archetype == PreyArchetype.RiverFrog && inWater && onWaterRipple != null)
            {
                rippleTimer -= dt;
                if (rippleTimer <= 0f)
                {
                    rippleTimer = urgent ? 0.24f : 0.65f;
                    onWaterRipple(transform.position);
                }
            }

            if (moveDir.sqrMagnitude > 0.001f)
            {
                Vector3 slopeFwd = Vector3.ProjectOnPlane(moveDir, groundNormal);
                Quaternion targetRot = Quaternion.LookRotation(slopeFwd.sqrMagnitude > 0.0001f ? slopeFwd.normalized : moveDir, groundNormal);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, 1f - Mathf.Exp(-10f * dt));
            }

            Animate(dt, speed, urgent);
            if (externalAnimator != null)
            {
                if (hasAnimSpeed) externalAnimator.SetFloat("Speed", speed);
                if (hasAnimFlee) externalAnimator.SetBool("IsFleeing", urgent);
                if (hasAnimCharge) externalAnimator.SetBool("IsCharging", state == Behavior.Charge);
            }
            return true;
        }

        private void CacheAnimatorParams()
        {
            if (externalAnimator == null) return;
            foreach (var p in externalAnimator.parameters)
            {
                if (p.name == "Speed") hasAnimSpeed = true;
                else if (p.name == "IsFleeing") hasAnimFlee = true;
                else if (p.name == "IsCharging") hasAnimCharge = true;
                else if (p.name == "Startle") hasAnimStartle = true;
                else if (p.name == "Hit") hasAnimHit = true;
            }
        }

        private void Animate(float dt, float speed, bool urgent)
        {
            if (IsSleeping)
            {
                visualRoot.localPosition = new Vector3(0f, -0.10f, 0f);
                visualRoot.localRotation = Quaternion.Euler(4f, 0f, 6f * Mathf.Sin(clock * 1.4f));
                return;
            }
            float strideFreq = urgent ? 13f : 5.5f;
            float swing = urgent ? 34f : 14f;

            if (legs != null)
            {
                for (int i = 0; i < legs.Length; i++)
                {
                    if (legs[i] == null) continue;
                    float phase = (i == 0 || i == 3) ? 0f : Mathf.PI;
                    legs[i].localRotation = Quaternion.Euler(Mathf.Sin(clock * strideFreq + phase) * swing, 0f, 0f);
                }
            }

            // Zıplama/koşma + ilk ürkme sıçraması
            float startleHop = 0f;
            if (startleTimer > 0f)
            {
                startleTimer = Mathf.Max(0f, startleTimer - dt);
                startleHop = Mathf.Sin((startleTimer / 0.24f) * Mathf.PI) * (Archetype == PreyArchetype.Rabbit ? 0.65f : 0.48f);
            }
            float hop = startleHop + (Archetype == PreyArchetype.RiverFrog
                ? Mathf.Abs(Mathf.Sin(clock * (urgent ? 8.2f : 2.8f))) * (urgent ? 0.58f : 0.24f)
                : (Archetype == PreyArchetype.Rabbit
                    ? Mathf.Abs(Mathf.Sin(clock * (urgent ? 10.5f : 3.5f))) * (urgent ? 0.34f : 0.12f)
                    : (Archetype == PreyArchetype.Ibex
                        ? Mathf.Abs(Mathf.Sin(clock * (urgent ? 9.5f : 4.2f))) * (urgent ? 0.38f : 0.10f)
                        : Mathf.Abs(Mathf.Sin(clock * strideFreq)) * (urgent ? 0.14f : 0.04f))));
            visualRoot.localPosition = new Vector3(0f, hop, 0f);

            // Gövde eğimi (kurbağa/tavşan sıçrama, geyik dörtnala, domuz saldırı eğimi) + panik yatışı + topallama
            float limpTilt = IsWounded ? Mathf.Sin(clock * 7.5f) * 14f : 0f;
            float gaitPitch = Archetype == PreyArchetype.RiverFrog
                ? Mathf.Cos(clock * (urgent ? 8.2f : 2.8f)) * (urgent ? 22f : 9f)
                : (Archetype == PreyArchetype.Rabbit
                    ? Mathf.Cos(clock * (urgent ? 10.5f : 3.5f)) * (urgent ? 14f : 5f)
                    : (state == Behavior.Charge ? 12f : (urgent ? Mathf.Sin(clock * strideFreq) * 6f + 4f : 0f)));
            visualRoot.localRotation = Quaternion.Euler(gaitPitch, 0f, bankAngle + limpTilt);

            if (tail != null && Archetype == PreyArchetype.Deer)
                tail.localRotation = Quaternion.Euler(0f, Mathf.Sin(clock * 8f) * 18f, 0f);

            if (halo != null)
            {
                float pulse = 1f + Mathf.Sin(clock * (Spec.isGolden ? 5f : 2.5f)) * (Spec.isGolden ? 0.16f : 0.06f);
                halo.localScale = new Vector3(Spec.scale * (Spec.isGolden ? 1.8f : 1.25f) * pulse, 0.01f, Spec.scale * (Spec.isGolden ? 1.8f : 1.25f) * pulse);
            }

            // Koşan avlar toz/ayak izi ve çukur organ termal izleri + titreşim halkası bırakır
            if (urgent && onDust != null && speed > 4.5f && Archetype != PreyArchetype.RiverFrog)
            {
                dustTimer -= dt;
                if (dustTimer <= 0f)
                {
                    dustTimer = Archetype == PreyArchetype.Rabbit ? 0.22f : 0.16f;
                    onDust(transform.position);
                    if (onVibration != null && Archetype != PreyArchetype.Rabbit)
                        onVibration(transform.position, false);
                }
            }
            if (speed > 2.2f && Archetype != PreyArchetype.RiverFrog && onThermalPrint != null)
            {
                printTimer -= dt;
                if (printTimer <= 0f)
                {
                    printTimer = urgent ? 0.55f : 1.15f;
                    onThermalPrint(transform.position);
                }
            }

            // Orta/büyük/nadir avlar tepelerin ardından takip edilebilsin diye hafif koku izi bırakır.
            if (urgent && onScent != null && Archetype != PreyArchetype.Rabbit && Archetype != PreyArchetype.RiverFrog)
            {
                scentTimer -= dt;
                if (scentTimer <= 0f)
                {
                    scentTimer = Spec.isGolden ? 0.30f : 0.44f;
                    onScent(transform.position, Spec.isGolden);
                }
            }
        }

        private void PickWanderTarget()
        {
            float range = arena.HalfSize - 9f;
            if (Archetype == PreyArchetype.RiverFrog)
            {
                for (int i = 0; i < 16; i++)
                {
                    Vector3 candidate = new Vector3(
                        Mathf.Clamp(transform.position.x + UnityEngine.Random.Range(-22f, 22f), -range, range),
                        0f,
                        Mathf.Clamp(transform.position.z + UnityEngine.Random.Range(-22f, 22f), -range, range));
                    float gy = arena.GetHeightAt(candidate.x, candidate.z);
                    if (gy >= arena.WaterLevel - 0.35f && gy <= arena.WaterLevel + 1.25f && !arena.IsBlocked(candidate, 0.8f))
                    {
                        wanderTarget = candidate;
                        stateTimer = UnityEngine.Random.Range(2.0f, 4.5f);
                        return;
                    }
                }
            }

            if (Archetype == PreyArchetype.Ibex)
            {
                for (int i = 0; i < 16; i++)
                {
                    Vector3 candidate = new Vector3(
                        Mathf.Clamp(transform.position.x + UnityEngine.Random.Range(-34f, 34f), -range, range),
                        0f,
                        Mathf.Clamp(transform.position.z + UnityEngine.Random.Range(-34f, 34f), -range, range));
                    if (arena.GetHeightAt(candidate.x, candidate.z) >= 2.2f && !arena.IsBlocked(candidate, 1.4f))
                    {
                        wanderTarget = candidate;
                        stateTimer = UnityEngine.Random.Range(2.5f, 5.5f);
                        return;
                    }
                }
            }

            for (int i = 0; i < 12; i++)
            {
                Vector3 candidate = new Vector3(
                    UnityEngine.Random.Range(-range, range),
                    0f,
                    UnityEngine.Random.Range(-range, range));
                if (!arena.IsBlocked(candidate, 1.4f))
                {
                    wanderTarget = candidate;
                    stateTimer = UnityEngine.Random.Range(2.5f, 6.0f);
                    return;
                }
            }
            wanderTarget = Vector3.zero;
            stateTimer = 3f;
        }

        private void OnDestroy()
        {
            Material[] mats = { mainMat, accentMat, darkMat, haloMat, frogEyeMat };
            foreach (var m in mats) if (m != null) Destroy(m);
        }
    }
}
