using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Snake3D
{
    /// <summary>
    /// Kadim Sırt Ayısı — KAYA PENÇE (2.25x devasa bölge bossu).
    /// Sıfır-Collider arazi takibi, kükreme/hücum koridoru uyarıları ve zırh kırma/sersemleme penceresi.
    /// </summary>
    public class ApexBossAI : MonoBehaviour
    {
        public enum Phase { IdlePatrol, RoarWindup, ChargeLane, ExhaustedPunish, Stagger }
        public enum BossKind { RidgeBear, ColossalPython }

        public const string DisplayName = "KADİM SIRT AYISI — KAYA PENÇE";
        public const int MaxArmor = 4;

        public BossKind ActiveKind { get; private set; } = BossKind.RidgeBear;
        public string ActiveName { get { return ActiveKind == BossKind.ColossalPython ? "KADİM KAYA PİTONU — KARA GÖLGE" : DisplayName; } }
        public int BossesDefeatedThisRun { get; private set; }
        public bool AllBossesDefeated { get { return BossesDefeatedThisRun >= 2; } }

        public bool Spawned { get; private set; }
        public bool Defeated { get; private set; }
        public int ArmorBars { get; private set; } = MaxArmor;
        public Phase CurrentPhase { get; private set; } = Phase.IdlePatrol;
        public Vector3 Position { get { return transform.position; } }
        public bool IsVulnerable { get { return CurrentPhase == Phase.ExhaustedPunish; } }
        public bool Engaged { get; private set; }

        private ArenaBuilder arena;
        private Transform visualRoot;
        private Transform bearRig;
        private Transform pythonRig;
        private Transform[] pythonSegs;
        private Transform[] legs;
        private Transform laneTelegraph;
        private Transform vulnRing;
        private Material furMat, crestMat, darkMat, eyeMat, laneMat, vulnMat, pythonBodyMat, pythonAccentMat;

        private Vector3 sanctuaryPos = new Vector3(-165f, 0f, 135f);
        private Vector3 pythonSanctuaryPos = new Vector3(165f, 0f, 125f);
        private Vector3 moveDir = Vector3.forward;
        private Vector3 chargeDir = Vector3.forward;
        private float phaseTimer;
        private float clock;
        private float cooldownTimer;
        private float thermalLevel;
        private Action onRoar;
        private Action<Vector3> onDust;
        private bool built;

        public void Init(ArenaBuilder arenaRef, Action roarCb, Action<Vector3> dustCb)
        {
            arena = arenaRef;
            onRoar = roarCb;
            onDust = dustCb;

            if (arena != null)
            {
                float sx = Mathf.Clamp(-arena.HalfSize * 0.33f, -arena.HalfSize + 55f, arena.HalfSize - 55f);
                float sz = Mathf.Clamp(arena.HalfSize * 0.27f, -arena.HalfSize + 55f, arena.HalfSize - 55f);
                sanctuaryPos = new Vector3(sx, arena.GetHeightAt(sx, sz), sz);
                float px = Mathf.Clamp(arena.HalfSize * 0.33f, -arena.HalfSize + 55f, arena.HalfSize - 55f);
                float pz = Mathf.Clamp(arena.HalfSize * 0.25f, -arena.HalfSize + 55f, arena.HalfSize - 55f);
                pythonSanctuaryPos = new Vector3(px, arena.GetHeightAt(px, pz), pz);
            }

            if (!built) BuildVisual();
            ResetBoss();
        }

        private void BuildVisual()
        {
            built = true;
            visualRoot = new GameObject("BossVisual").transform;
            visualRoot.SetParent(transform, false);

            furMat = VisualFactory.CreateMaterial(new Color(0.18f, 0.14f, 0.12f), 0f, 0.26f, 0.08f);
            crestMat = VisualFactory.CreateMaterial(new Color(0.68f, 0.66f, 0.62f), 0f, 0.35f, 0.1f);
            darkMat = VisualFactory.CreateMaterial(new Color(0.06f, 0.05f, 0.05f), 0f, 0.65f, 0.1f);
            eyeMat = VisualFactory.CreateMaterial(new Color(1.0f, 0.32f, 0.06f), 2.4f, 0.96f, 0.1f);
            laneMat = VisualFactory.CreateMaterial(new Color(1.0f, 0.14f, 0.10f), 1.8f, 0.4f, 0f);
            vulnMat = VisualFactory.CreateMaterial(new Color(1.0f, 0.84f, 0.16f), 2.2f, 0.5f, 0f);
            pythonBodyMat = VisualFactory.CreateMaterial(new Color(0.10f, 0.12f, 0.14f), 0.18f, 0.88f, 0.32f);
            pythonAccentMat = VisualFactory.CreateMaterial(new Color(0.76f, 0.58f, 0.18f), 0.42f, 0.84f, 0.25f);

            bearRig = new GameObject("BearRig").transform;
            bearRig.SetParent(visualRoot, false);

            const float s = 2.25f;
            VisualFactory.Part(PrimitiveType.Sphere, "Body", bearRig, new Vector3(0f, 1.02f * s, -0.10f * s), new Vector3(1.18f * s, 1.04f * s, 1.68f * s), furMat);
            VisualFactory.Part(PrimitiveType.Sphere, "StoneHump", bearRig, new Vector3(0f, 1.44f * s, 0.36f * s), new Vector3(1.02f * s, 0.78f * s, 0.94f * s), crestMat);
            VisualFactory.Part(PrimitiveType.Sphere, "Head", bearRig, new Vector3(0f, 1.24f * s, 0.98f * s), new Vector3(0.72f * s, 0.64f * s, 0.72f * s), furMat);
            VisualFactory.Part(PrimitiveType.Sphere, "Snout", bearRig, new Vector3(0f, 1.12f * s, 1.38f * s), new Vector3(0.38f * s, 0.28f * s, 0.38f * s), crestMat);
            VisualFactory.Part(PrimitiveType.Sphere, "Nose", bearRig, new Vector3(0f, 1.18f * s, 1.56f * s), Vector3.one * (0.16f * s), darkMat);

            for (int side = -1; side <= 1; side += 2)
            {
                VisualFactory.Part(PrimitiveType.Sphere, "Eye", bearRig, new Vector3(0.24f * side * s, 1.34f * s, 1.22f * s), Vector3.one * (0.10f * s), eyeMat);
                VisualFactory.Part(PrimitiveType.Cube, "ShoulderSpike", bearRig, new Vector3(0.48f * side * s, 1.62f * s, 0.25f * s), new Vector3(0.28f * s, 0.52f * s, 0.32f * s), crestMat)
                    .transform.localRotation = Quaternion.Euler(-18f, 0f, -24f * side);
            }

            legs = new Transform[4];
            legs[0] = MakeLeg("FL", bearRig, new Vector3(-0.44f * s, 0.44f * s, 0.48f * s), 0.30f * s, 0.48f * s, darkMat);
            legs[1] = MakeLeg("FR", bearRig, new Vector3(0.44f * s, 0.44f * s, 0.48f * s), 0.30f * s, 0.48f * s, darkMat);
            legs[2] = MakeLeg("BL", bearRig, new Vector3(-0.46f * s, 0.44f * s, -0.50f * s), 0.32f * s, 0.48f * s, darkMat);
            legs[3] = MakeLeg("BR", bearRig, new Vector3(0.46f * s, 0.44f * s, -0.50f * s), 0.32f * s, 0.48f * s, darkMat);

            // 2. Boss: Kadim Kaya Pitonu (Kara Gölge)
            pythonRig = new GameObject("PythonRig").transform;
            pythonRig.SetParent(visualRoot, false);
            VisualFactory.Part(PrimitiveType.Sphere, "PyHead", pythonRig, new Vector3(0f, 1.45f, 1.85f), new Vector3(1.85f, 1.25f, 2.55f), pythonBodyMat);
            VisualFactory.Part(PrimitiveType.Sphere, "PyHood", pythonRig, new Vector3(0f, 1.40f, 0.95f), new Vector3(2.85f, 1.10f, 1.55f), pythonAccentMat);
            for (int side = -1; side <= 1; side += 2)
            {
                VisualFactory.Part(PrimitiveType.Sphere, "PyEye", pythonRig, new Vector3(0.62f * side, 1.72f, 2.52f), Vector3.one * 0.28f, eyeMat);
                VisualFactory.Part(PrimitiveType.Cylinder, "PyFang", pythonRig, new Vector3(0.42f * side, 0.92f, 2.75f), new Vector3(0.14f, 0.42f, 0.14f), crestMat);
            }
            pythonSegs = new Transform[5];
            for (int i = 0; i < pythonSegs.Length; i++)
            {
                float sc = Mathf.Lerp(2.05f, 0.95f, i / 4f);
                Material pm = (i % 2 == 0) ? pythonBodyMat : pythonAccentMat;
                pythonSegs[i] = VisualFactory.Part(PrimitiveType.Sphere, "PySeg_" + i, pythonRig,
                    new Vector3(0f, sc * 0.45f, -0.4f - i * 1.9f), new Vector3(sc, sc * 0.85f, sc * 1.35f), pm).transform;
            }
            pythonRig.gameObject.SetActive(false);

            // Hücum koridoru uyarısı
            var lane = VisualFactory.Part(PrimitiveType.Cube, "ChargeLane", transform, new Vector3(0f, 0.08f, 8.8f), new Vector3(3.8f, 0.04f, 16f), laneMat);
            var lr = lane.GetComponent<Renderer>();
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            laneTelegraph = lane.transform;
            laneTelegraph.gameObject.SetActive(false);

            // Zayıf an (sersemleme/yorulma) halkası
            var vRing = VisualFactory.Part(PrimitiveType.Cylinder, "VulnRing", transform, new Vector3(0f, 0.06f, 0f), new Vector3(6.4f, 0.03f, 6.4f), vulnMat);
            var vr = vRing.GetComponent<Renderer>();
            vr.shadowCastingMode = ShadowCastingMode.Off;
            vr.receiveShadows = false;
            vulnRing = vRing.transform;
            vulnRing.gameObject.SetActive(false);
        }

        private Transform MakeLeg(string name, Transform parent, Vector3 pos, float w, float h, Material mat)
        {
            var pivot = new GameObject(name).transform;
            pivot.SetParent(parent, false);
            pivot.localPosition = new Vector3(pos.x, pos.y + h * 0.55f, pos.z);
            VisualFactory.Part(PrimitiveType.Capsule, "Mesh", pivot, new Vector3(0f, -h * 0.55f, 0f), new Vector3(w, h, w), mat);
            return pivot;
        }

        public void ResetBoss()
        {
            Spawned = false;
            Defeated = false;
            Engaged = false;
            ActiveKind = BossKind.RidgeBear;
            BossesDefeatedThisRun = 0;
            ArmorBars = MaxArmor;
            CurrentPhase = Phase.IdlePatrol;
            phaseTimer = 0f;
            cooldownTimer = 1.5f;
            thermalLevel = 0f;
            transform.position = sanctuaryPos;
            if (bearRig != null) bearRig.gameObject.SetActive(true);
            if (pythonRig != null) pythonRig.gameObject.SetActive(false);
            gameObject.SetActive(false);
        }

        public void ActivateBoss(BossKind kind = BossKind.RidgeBear)
        {
            if (Spawned || AllBossesDefeated) return;
            ActiveKind = kind;
            Spawned = true;
            Defeated = false;
            ArmorBars = MaxArmor;
            CurrentPhase = Phase.IdlePatrol;
            transform.position = kind == BossKind.ColossalPython ? pythonSanctuaryPos : sanctuaryPos;
            if (bearRig != null) bearRig.gameObject.SetActive(kind == BossKind.RidgeBear);
            if (pythonRig != null) pythonRig.gameObject.SetActive(kind == BossKind.ColossalPython);
            gameObject.SetActive(true);
            if (onRoar != null) onRoar();
        }

        public bool TakeArmorHit()
        {
            if (!Spawned || Defeated || ArmorBars <= 0) return false;
            ArmorBars--;
            if (ArmorBars <= 0)
            {
                BossesDefeatedThisRun++;
                Defeated = true;
                Spawned = false;
                Engaged = false;
                gameObject.SetActive(false);
                return true;
            }
            CurrentPhase = Phase.Stagger;
            phaseTimer = 1.35f;
            cooldownTimer = 1.6f;
            return false;
        }

        public void SetThermalHighlight(float amount)
        {
            if (!Spawned || Defeated) return;
            float t = Mathf.Clamp01(amount);
            if (Mathf.Abs(t - thermalLevel) < 0.02f) return;
            thermalLevel = t;
            Color heat = GameSettings.Current.GetPredatorThermalColor() * 1.15f;
            Material[] mats = { furMat, crestMat, pythonBodyMat, pythonAccentMat };
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == null || !mats[i].HasProperty("_EmissionColor")) continue;
                if (t > 0.01f)
                {
                    mats[i].EnableKeyword("_EMISSION");
                    mats[i].SetColor("_EmissionColor", heat * t);
                }
                else
                {
                    mats[i].DisableKeyword("_EMISSION");
                    mats[i].SetColor("_EmissionColor", Color.black);
                }
            }
        }

        /// <summary>0 = olay yok, 1 = oyuncu darbe aldı, 2 = boss zırhı kırıldı, 3 = boss yenildi.</summary>
        public int Tick(float dt, SnakeController snake, out Vector3 knockbackDir)
        {
            knockbackDir = Vector3.forward;
            if (!Spawned || Defeated || snake == null || snake.Head == null) return 0;
            clock += dt;
            if (cooldownTimer > 0f) cooldownTimer = Mathf.Max(0f, cooldownTimer - dt);

            Vector3 toSnake = snake.Head.position - transform.position;
            toSnake.y = 0f;
            float dist = toSnake.magnitude;
            Vector3 dirToSnake = dist > 0.01f ? toSnake / dist : moveDir;
            Engaged = dist <= 62f;

            float speed = 0f;
            Vector3 desired = moveDir;
            float bodyY = 0f;
            float bodyPitch = 0f;

            switch (CurrentPhase)
            {
                case Phase.IdlePatrol:
                    Vector3 toHome = sanctuaryPos - transform.position;
                    toHome.y = 0f;
                    desired = Engaged ? dirToSnake : (toHome.sqrMagnitude > 25f ? toHome.normalized : Quaternion.Euler(0f, clock * 18f, 0f) * Vector3.forward);
                    speed = Engaged ? 4.4f : 2.6f;
                    if (Engaged && dist < 24f && cooldownTimer <= 0f)
                    {
                        CurrentPhase = Phase.RoarWindup;
                        phaseTimer = 1.15f;
                        chargeDir = dirToSnake;
                        if (onRoar != null) onRoar();
                    }
                    break;

                case Phase.RoarWindup:
                    phaseTimer -= dt;
                    desired = dirToSnake;
                    chargeDir = dirToSnake;
                    speed = 0.2f;
                    bodyY = 1.25f;
                    bodyPitch = -34f;
                    if (phaseTimer <= 0f)
                    {
                        CurrentPhase = Phase.ChargeLane;
                        phaseTimer = 1.05f;
                    }
                    break;

                case Phase.ChargeLane:
                    phaseTimer -= dt;
                    desired = chargeDir;
                    speed = ActiveKind == BossKind.ColossalPython ? 16.2f : 14.5f;
                    bodyY = Mathf.Abs(Mathf.Sin(clock * 14f)) * 0.35f;
                    bodyPitch = 10f;
                    if (onDust != null && Mathf.Repeat(clock, 0.14f) < dt)
                        onDust(transform.position);
                    if (phaseTimer <= 0f)
                    {
                        CurrentPhase = Phase.ExhaustedPunish;
                        phaseTimer = 2.4f;
                    }
                    break;

                case Phase.ExhaustedPunish:
                    phaseTimer -= dt;
                    speed = 0f;
                    bodyY = -0.35f;
                    bodyPitch = 16f;
                    if (phaseTimer <= 0f)
                    {
                        CurrentPhase = Phase.IdlePatrol;
                        cooldownTimer = 2.0f;
                    }
                    break;

                case Phase.Stagger:
                    phaseTimer -= dt;
                    speed = 0f;
                    bodyPitch = -14f;
                    if (phaseTimer <= 0f)
                    {
                        CurrentPhase = Phase.IdlePatrol;
                        cooldownTimer = 2.2f;
                    }
                    break;
            }

            if (laneTelegraph != null) laneTelegraph.gameObject.SetActive(CurrentPhase == Phase.RoarWindup);
            if (vulnRing != null)
            {
                vulnRing.gameObject.SetActive(IsVulnerable);
                if (IsVulnerable)
                {
                    float p = 1f + Mathf.Sin(clock * 10f) * 0.12f;
                    vulnRing.localScale = new Vector3(6.4f * p, 0.03f, 6.4f * p);
                }
            }

            moveDir = Vector3.Slerp(moveDir, desired, 1f - Mathf.Exp(-(CurrentPhase == Phase.ChargeLane ? 2.5f : 5.5f) * dt)).normalized;
            Vector3 nextPos = transform.position + moveDir * (speed * dt);
            if (arena != null)
            {
                nextPos.x = Mathf.Clamp(nextPos.x, -arena.HalfSize + 18f, arena.HalfSize - 18f);
                nextPos.z = Mathf.Clamp(nextPos.z, -arena.HalfSize + 18f, arena.HalfSize - 18f);
                nextPos.y = arena.GetHeightAt(nextPos.x, nextPos.z);
            }
            transform.position = nextPos;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(moveDir, Vector3.up), 1f - Mathf.Exp(-7f * dt));

            visualRoot.localPosition = Vector3.Lerp(visualRoot.localPosition, new Vector3(0f, bodyY, 0f), 1f - Mathf.Exp(-9f * dt));
            visualRoot.localRotation = Quaternion.Slerp(visualRoot.localRotation, Quaternion.Euler(bodyPitch, 0f, 0f), 1f - Mathf.Exp(-9f * dt));

            if (ActiveKind == BossKind.ColossalPython && pythonSegs != null)
            {
                float waveAmp = CurrentPhase == Phase.ExhaustedPunish ? 0.18f : 0.95f;
                float waveFreq = CurrentPhase == Phase.ChargeLane ? 12f : 6.2f;
                for (int i = 0; i < pythonSegs.Length; i++)
                {
                    if (pythonSegs[i] == null) continue;
                    float sc = Mathf.Lerp(2.05f, 0.95f, i / 4f);
                    float xOff = Mathf.Sin(clock * waveFreq - i * 1.15f) * waveAmp * (0.4f + i * 0.25f);
                    pythonSegs[i].localPosition = new Vector3(xOff, sc * 0.45f, -0.4f - i * 1.9f);
                }
            }
            else if (legs != null)
            {
                float sf = speed > 10f ? 14f : 5.5f;
                float sw = speed > 1f ? (speed > 10f ? 36f : 18f) : 3f;
                for (int i = 0; i < legs.Length; i++)
                {
                    float ph = (i == 0 || i == 3) ? 0f : Mathf.PI;
                    legs[i].localRotation = Quaternion.Euler(Mathf.Sin(clock * sf + ph) * sw, 0f, 0f);
                }
            }

            // Çarpışma kontrolü
            if (dist <= 3.1f + snake.headRadius)
            {
                knockbackDir = dirToSnake;
                bool playerAttacking = snake.StrikeActive || snake.Style == HuntingStyle.VenomBite;
                if (IsVulnerable && playerAttacking)
                {
                    bool killed = TakeArmorHit();
                    return killed ? 3 : 2;
                }
                if (CurrentPhase == Phase.ChargeLane && !snake.IsInvulnerable)
                {
                    CurrentPhase = Phase.ExhaustedPunish;
                    phaseTimer = 2.0f;
                    return 1;
                }
            }
            return 0;
        }

        private void OnDestroy()
        {
            Material[] all = { furMat, crestMat, darkMat, eyeMat, laneMat, vulnMat, pythonBodyMat, pythonAccentMat };
            foreach (var m in all) if (m != null) Destroy(m);
        }
    }
}
