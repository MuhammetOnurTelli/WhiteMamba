using System.Collections.Generic;
using UnityEngine;

namespace Snake3D
{
    public enum SnakePerk
    {
        FasterConstriction,
        DeeperStamina,
        StealthCamouflage,
        PotentVenom
    }

    public enum HuntingStyle
    {
        Constriction,
        VenomBite
    }

    /// <summary>
    /// Sürekli hareket, açlık/stamina döngüsü, atılma (Strike/Lunge), yol geçmişi ile
    /// kesintisiz organik gövde takibi ve SpatialGrid tabanlı çarpışma.
    /// </summary>
    public class SnakeController : MonoBehaviour
    {
        [Header("Hareket")]
        public float baseSpeed = 7.4f;
        public float speedPerSegment = 0.05f;
        public float maxSpeed = 11.8f;
        public float turnSpeed = 165f;
        public float turnResponse = 12f;

        [Header("Boost & Strike (Atılma)")]
        public float boostMultiplier = 1.55f;
        public float boostDrain = 0.36f;
        public float boostRegen = 0.24f;
        public float strikeMultiplier = 2.15f;
        public float strikeDuration = 0.28f;
        public float strikeCooldown = 1.6f;
        public float strikeStaminaCost = 0.18f;
        public float strikeCaptureBonus = 0.48f;

        [Header("Açlık Döngüsü")]
        public float hungerDrainPerSecond = 0.015f;
        public float boostHungerMultiplier = 1.35f;

        [Header("Gövde")]
        public float segmentSpacing = 0.55f;
        public float headRadius = 0.45f;
        public float bodyDiameter = 0.85f;
        public int startSegments = 6;
        public int neckSegmentsToSkip = 4;
        public int maxSegments = 300;

        public Transform Head { get; private set; }
        public Vector3 Forward { get; private set; }
        public Vector3 TailPosition { get; private set; }
        public float Stamina { get; private set; }
        public float Hunger { get; private set; }
        public float SmoothedTurn { get; private set; }
        public bool Boosting { get; private set; }
        public bool StrikeActive { get { return strikeTimer > 0f; } }
        public bool JustStruck { get; private set; }
        public bool Starved { get; private set; }
        public bool InWater { get; private set; }
        public float Wetness { get; private set; }
        public float InvulnerableTimer { get; private set; }
        public bool IsInvulnerable { get { return InvulnerableTimer > 0f; } }
        public bool IsConstricting { get { return constrictTarget != null && !isSwallowing; } }
        public bool IsSwallowing { get { return isSwallowing; } }
        public PreyAI ConstrictTarget { get { return constrictTarget; } }
        public float ConstrictionProgress { get; private set; }
        public float ConstrictionGrip { get; private set; }
        public Vector3 ConstrictionAnchor { get; private set; }
        public Vector3 ConstrictionApproachDir { get; private set; }
        public bool JustSwallowed { get; private set; }
        public bool JustEscapedPrey { get; private set; }
        public PreySpawner.CaptureResult PendingCapture { get; private set; }
        public bool ViperVisionActive { get; private set; }
        public HuntingStyle Style { get; private set; } = HuntingStyle.Constriction;
        public float StealthFactor { get; private set; }
        public bool InTallGrass { get; private set; }
        public bool AmbushReady { get { return StealthFactor > 0.55f || InWater; } }
        public float SheddingProgress { get; private set; }
        public bool SheddingReady { get { return SheddingProgress >= 1f; } }
        public bool JustTongueFlicked { get { return headMesh != null && headMesh.TongueFlickedThisFrame; } }
        public int PerkConstrictionLevel { get; private set; }
        public int PerkStaminaLevel { get; private set; }
        public int PerkStealthLevel { get; private set; }
        public int PerkVenomLevel { get; private set; }
        public int LastMutationTint { get; private set; }
        public float NauseaTimer { get; private set; }
        public float ThermalStress { get; private set; } // -1 soğuk .. +1 aşırı sıcak
        public string MetabolicWarning
        {
            get
            {
                if (NauseaTimer > 0.1f) return "⚠ MİDE BULANTISI — SUYA GİR";
                if (ThermalStress > 0.65f) return "☀ AŞIRI SICAK — SUYA GİR";
                if (ThermalStress < -0.65f) return "❄ SOĞUK STRESİ — YUVADA ISIN";
                return string.Empty;
            }
        }
        public float StrikeCooldownProgress
        {
            get { return strikeCooldown <= 0f ? 1f : Mathf.Clamp01(1f - strikeCdTimer / strikeCooldown); }
        }
        public float CurrentCaptureBonus { get { return StrikeActive ? (strikeCaptureBonus + (DownhillMomentum ? 0.35f : 0f) + (perchDropTimer > 0f ? 0.45f : 0f)) : 0f; } }
        public float DescentRate { get; private set; }
        public bool DownhillMomentum { get { return StrikeActive && DescentRate > 1.1f; } }
        public bool InAmbushCorridor { get; private set; }
        public ArenaBuilder.SurfaceType CurrentSurface { get; private set; } = ArenaBuilder.SurfaceType.Normal;
        public bool IsPerched { get; private set; }
        public bool PerchDropReady { get { return perchDropTimer > 0f; } }
        public bool JustPerchDropped { get; private set; }
        public int Length { get { return activeCount + 1; } }

        private const float HeadHeight = 0.46f;
        private const float SampleStep = 0.1f;
        private const float MaxSubStep = 1f / 120f;

        private ArenaBuilder arena;
        private GameObject headModelPrefab;
        private Transform headVisual;
        private SnakeBodyMesh bodyMesh;
        private SnakeHeadMesh headMesh;

        private Vector3[] path;
        private int newest;

        private readonly List<Vector3> spinePoints = new List<Vector3>();
        private readonly List<float> spineRadii = new List<float>();
        private readonly List<float> bornAt = new List<float>();
        private readonly float[] waves = { -10f, -10f, -10f, -10f, -10f, -10f };
        private readonly float[] waveStrengths = { 0.45f, 0.45f, 0.45f, 0.45f, 0.45f, 0.45f };

        private PreyAI constrictTarget;
        private bool isSwallowing;
        private float swallowTimer;
        private float coilAngle;
        private float coilGraceTimer;

        private int nextWave;
        private int activeCount;
        private float heading;
        private float clock;
        private float bonusBoostTime;
        private bool frenzyActive;
        private float displayLength;
        private float targetMouthOpen;
        private float strikeTimer;
        private float strikeCdTimer;
        private float strikeAnimTime;
        private float digestionGlow;
        private float prevHeadGroundY;
        private float perchDropTimer;
        private Vector3 knockbackVel;
        private bool prevBoostInput;
        private bool exhausted;

        private const string SkinPrefKey = "Snake3D.SkinIndex";
        private int skinIndex;
        private Material skinMat;
        private Texture2D[] fallbackTextures;

        public string CurrentSkinName { get { return SnakeSkin.GetPresetName(skinIndex); } }

        public void Init(ArenaBuilder arenaRef, GameObject customHead)
        {
            arena = arenaRef;
            headModelPrefab = customHead;
            int capacity = Mathf.CeilToInt((maxSegments + 2) * segmentSpacing / SampleStep) + 12;
            path = new Vector3[capacity];

            skinMat = SnakeSkin.CreateSnakeMaterial(out fallbackTextures);
            skinIndex = PlayerPrefs.GetInt(SkinPrefKey, 1); // Varsayılan: Beyaz Mamba!
            SnakeSkin.ApplyPreset(skinMat, skinIndex);
            BuildHead();

            var bodyGo = new GameObject("SnakeBody");
            bodyGo.transform.SetParent(transform, false);
            bodyMesh = bodyGo.AddComponent<SnakeBodyMesh>();
            bodyMesh.Init(skinMat, Mathf.Min(maxSegments * segmentSpacing, 75f));
        }

        private void BuildHead()
        {
            Head = new GameObject("SnakeHead").transform;
            Head.SetParent(transform, false);
            var visual = new GameObject("Visual").transform;
            visual.SetParent(Head, false);
            headVisual = visual;

            if (headModelPrefab != null)
            {
                var custom = VisualFactory.InstantiateNormalizedModel(null, visual, 1.1f, false, null, headModelPrefab);
                if (custom != null) return;
            }

            headMesh = visual.gameObject.AddComponent<SnakeHeadMesh>();
            headMesh.Build(skinMat);
        }

        public void ResetSnake()
        {
            heading = 0f;
            Forward = Vector3.forward;
            SmoothedTurn = 0f;
            Stamina = 1f;
            Hunger = 1f;
            exhausted = false;
            Boosting = false;
            Starved = false;
            JustStruck = false;
            strikeTimer = 0f;
            strikeCdTimer = 0f;
            strikeAnimTime = 1f;
            digestionGlow = 0f;
            DescentRate = 0f;
            InAmbushCorridor = false;
            CurrentSurface = ArenaBuilder.SurfaceType.Normal;
            IsPerched = false;
            JustPerchDropped = false;
            perchDropTimer = 0f;
            prevHeadGroundY = 0f;
            Wetness = 0f;
            InvulnerableTimer = 0f;
            knockbackVel = Vector3.zero;
            prevBoostInput = false;
            bonusBoostTime = 0f;
            clock = 0f;
            targetMouthOpen = 0f;
            constrictTarget = null;
            isSwallowing = false;
            swallowTimer = 0f;
            coilGraceTimer = 0f;
            ConstrictionProgress = 0f;
            ConstrictionGrip = 0f;
            JustSwallowed = false;
            JustEscapedPrey = false;
            ViperVisionActive = false;
            Style = HuntingStyle.Constriction;
            StealthFactor = 0f;
            InTallGrass = false;
            SheddingProgress = 0f;
            PerkConstrictionLevel = 0;
            PerkStaminaLevel = 0;
            PerkStealthLevel = 0;
            PerkVenomLevel = 0;
            LastMutationTint = 0;
            NauseaTimer = 0f;
            ThermalStress = 0f;
            PendingCapture = default(PreySpawner.CaptureResult);
            for (int i = 0; i < waves.Length; i++) { waves[i] = -10f; waveStrengths[i] = 0.45f; }

            float startY = arena != null ? arena.GetHeightAt(0f, -4f) : 0f;
            prevHeadGroundY = startY;
            Vector3 start = new Vector3(0f, startY + HeadHeight, -4f);
            Head.position = start;
            Head.rotation = Quaternion.identity;

            newest = 0;
            for (int i = 0; i < path.Length; i++)
            {
                float pz = -4f - i * SampleStep;
                float py = arena != null ? arena.GetHeightAt(0f, pz) : 0f;
                path[(path.Length - i) % path.Length] = new Vector3(0f, py + HeadHeight, pz);
            }

            spinePoints.Clear();
            spineRadii.Clear();
            bornAt.Clear();
            activeCount = 0;
            Grow(startSegments);
            for (int i = 0; i < activeCount; i++) bornAt[i] = -10f;
            displayLength = activeCount * segmentSpacing;
            UpdateBody(0.016f);
        }

        public void Grow(int amount)
        {
            for (int n = 0; n < amount && activeCount < maxSegments; n++)
            {
                Vector3 seedPos = activeCount > 0 ? spinePoints[activeCount - 1] : Head.position;
                spinePoints.Add(seedPos);
                spineRadii.Add(bodyDiameter * 0.5f);
                bornAt.Add(clock);
                activeCount++;
            }
        }

        public void RestoreHunger(float amount)
        {
            Hunger = Mathf.Clamp01(Hunger + amount);
        }

        public void RestoreStamina(float amount)
        {
            Stamina = Mathf.Clamp01(Stamina + amount);
            if (Stamina > 0.15f) exhausted = false;
        }

        /// <summary>Yırtıcı darbesinde segment kaybı. Yılan kritik boydaysa (<= 4) false döner (ölüm).</summary>
        public bool LoseSegments(int count)
        {
            if (Length <= 4) return false;
            int minActive = 3; // Length = activeCount + 1 -> min 4
            int remove = Mathf.Min(Mathf.Max(1, count), activeCount - minActive);
            if (remove <= 0) return false;

            int newCount = activeCount - remove;
            spinePoints.RemoveRange(newCount, remove);
            spineRadii.RemoveRange(newCount, remove);
            bornAt.RemoveRange(newCount, remove);
            activeCount = newCount;
            InvulnerableTimer = 1.8f;
            return true;
        }

        public void ApplyKnockback(Vector3 impulse)
        {
            impulse.y = 0f;
            if (impulse.sqrMagnitude > 256f) impulse = impulse.normalized * 16f;
            knockbackVel += impulse;
        }

        public void PlayEatWave(float strength = 0.46f)
        {
            waves[nextWave] = clock;
            waveStrengths[nextWave] = Mathf.Clamp(strength, 0.28f, 1.15f);
            nextWave = (nextWave + 1) % waves.Length;
            digestionGlow = 1f;
        }

        public void BeginConstriction(PreySpawner.CaptureResult capture)
        {
            if (capture.caughtPrey == null) return;
            constrictTarget = capture.caughtPrey;
            PendingCapture = capture;
            constrictTarget.BeginGrapple();
            ConstrictionAnchor = constrictTarget.Position;
            ConstrictionApproachDir = Forward.sqrMagnitude > 0.001f ? Forward.normalized : Vector3.forward;
            Vector3 offset = Head.position - ConstrictionAnchor;
            offset.y = 0f;
            coilAngle = offset.sqrMagnitude > 0.001f ? Mathf.Atan2(offset.z, offset.x) : 0f;
            ConstrictionProgress = 0f;
            ConstrictionGrip = 1f;
            isSwallowing = false;
            swallowTimer = 0f;
            strikeTimer = 0f;
        }

        public void AbortConstriction(bool escaped)
        {
            if (constrictTarget != null && escaped)
            {
                Vector3 esc = constrictTarget.Position - Head.position;
                esc.y = 0f;
                if (esc.sqrMagnitude < 0.001f) esc = Forward;
                constrictTarget.ReleaseFromGrapple(esc.normalized);
            }
            constrictTarget = null;
            isSwallowing = false;
            swallowTimer = 0f;
            ConstrictionProgress = 0f;
            ConstrictionGrip = 0f;
            coilGraceTimer = 0.65f;
            if (escaped) JustEscapedPrey = true;
        }

        public void GiveBonusBoost(float seconds)
        {
            bonusBoostTime = Mathf.Max(bonusBoostTime, seconds);
            Stamina = 1f;
            exhausted = false;
            strikeCdTimer = 0f;
        }

        public void SetFrenzy(bool active)
        {
            frenzyActive = active;
        }

        public void ToggleViperVision()
        {
            if (ViperVisionActive) ViperVisionActive = false;
            else if (Stamina > 0.08f) ViperVisionActive = true;
        }

        public void ToggleHuntingStyle()
        {
            Style = Style == HuntingStyle.Constriction ? HuntingStyle.VenomBite : HuntingStyle.Constriction;
        }

        public void AddSheddingProgress(float amount)
        {
            SheddingProgress = Mathf.Clamp01(SheddingProgress + amount);
        }

        public void CompleteShedding(SnakePerk chosenPerk)
        {
            SheddingProgress = 0f;
            Stamina = 1f;
            exhausted = false;
            Hunger = Mathf.Max(Hunger, 0.85f);
            switch (chosenPerk)
            {
                case SnakePerk.FasterConstriction: PerkConstrictionLevel++; LastMutationTint = 2; break; // Boğucu Kas Sarmalı
                case SnakePerk.DeeperStamina: PerkStaminaLevel++; LastMutationTint = 1; break;           // Hidrodinamik Pullar
                case SnakePerk.StealthCamouflage: PerkStealthLevel++; LastMutationTint = 4; break;       // Çukur Organ Hassasiyeti
                case SnakePerk.PotentVenom: PerkVenomLevel++; LastMutationTint = 3; break;               // Gelişmiş Zehir Bezi
            }
        }

        public void TriggerNausea(float seconds = 10f)
        {
            NauseaTimer = Mathf.Max(NauseaTimer, seconds);
        }

        public void TickMetabolism(float dt, bool inShelter, bool isNight, float rainIntensity, float heatEvent, string biomeKey)
        {
            if (NauseaTimer > 0f)
                NauseaTimer = Mathf.Max(0f, NauseaTimer - dt * (InWater ? 3.2f : 1.0f));

            float targetStress = 0f;
            if (heatEvent > 0.15f || biomeKey == "desert") targetStress += heatEvent * 0.95f + (biomeKey == "desert" && !isNight ? 0.55f : 0f);
            if ((isNight && rainIntensity > 0.35f) || biomeKey == "ice") targetStress -= 0.78f;
            if (InWater && targetStress > 0f) targetStress = -0.15f; // Su serinletir
            if (inShelter) targetStress *= 0.15f; // Kaya sığınağı sıcaklığı dengeler

            ThermalStress = Mathf.MoveTowards(ThermalStress, Mathf.Clamp(targetStress, -1f, 1f), dt * 0.18f);
        }

        public void SetTunnelPosition(Vector3 pos, Vector3 fwd)
        {
            if (Head == null) return;
            Head.position = pos;
            if (fwd.sqrMagnitude > 0.001f)
            {
                Forward = fwd.normalized;
                heading = Mathf.Atan2(Forward.x, Forward.z) * Mathf.Rad2Deg;
                Head.rotation = Quaternion.LookRotation(Forward, Vector3.up);
            }
            RecordPath();
            UpdateBody(0.016f);
        }

        public void TogglePerch()
        {
            if (IsPerched)
            {
                IsPerched = false;
                return;
            }
            if (IsConstricting || isSwallowing || arena == null) return;
            float gy = arena.GetHeightAt(Head.position.x, Head.position.z);
            float ny = arena.GetNormalAt(Head.position.x, Head.position.z).y;
            if (gy > 2.4f && ny < 0.90f)
                IsPerched = true;
        }

        public float GetStealthDetectionMultiplier()
        {
            float baseMul = Mathf.Lerp(1.0f, 0.58f, StealthFactor);
            if (InWater) baseMul = Mathf.Min(baseMul, 0.62f);
            if (PerkStealthLevel > 0)
                baseMul *= Mathf.Pow(0.84f, PerkStealthLevel);
            return Mathf.Clamp(baseMul, 0.34f, 1.0f);
        }

        public void CycleSkin()
        {
            skinIndex = (skinIndex + 1) % SnakeSkin.PresetCount;
            PlayerPrefs.SetInt(SkinPrefKey, skinIndex);
            PlayerPrefs.Save();
            SnakeSkin.ApplyPreset(skinMat, skinIndex);
        }

        /// <summary>Av yaklaşırken çenenin doğal biçimde açılması için en yakın av pozisyonunu bildirir.</summary>
        public void UpdateMouthForFood(Vector3 preyPos)
        {
            if (StrikeActive)
            {
                targetMouthOpen = 1f;
                return;
            }
            Vector3 d = preyPos - Head.position;
            d.y = 0f;
            float dist = d.magnitude;
            if (dist < 6.0f && dist > 0.01f && Vector3.Dot(Forward, d / dist) > 0.30f)
                targetMouthOpen = Mathf.Clamp01(1f - (dist - 0.9f) / 5.1f);
            else
                targetMouthOpen = 0f;
        }

        /// <summary>Başlangıç ve bekleme ekranında canlı nefes, kıvrım ve dil hareketi.</summary>
        public void TickIdle(float dt)
        {
            clock += dt;
            if (headVisual != null)
            {
                headVisual.localPosition = new Vector3(Mathf.Sin(clock * 1.4f) * 0.05f, Mathf.Sin(clock * 2.2f) * 0.04f, 0f);
                headVisual.localRotation = Quaternion.Euler(Mathf.Sin(clock * 2.0f) * 3.5f, Mathf.Sin(clock * 1.1f) * 6f, 0f);
            }
            UpdateBody(dt);
            if (headMesh != null) headMesh.UpdateAnimations(clock, dt, targetMouthOpen);
            SnakeSkin.UpdateDynamicPulse(skinMat, skinIndex, 0.06f + Mathf.Sin(clock * 2.2f) * 0.04f, Wetness, SheddingProgress * 0.85f);
        }

        /// <summary>Bir kare ilerletir. Çarpışma veya açlık tükenmesinde false döner.</summary>
        public bool Tick(float dt, float turnInput, bool boostInput, float rainIntensity = 0f, float heatMultiplier = 1f, string biomeKey = "forest")
        {
            clock += dt;
            strikeAnimTime += dt;
            digestionGlow = Mathf.MoveTowards(digestionGlow, 0f, dt * 1.4f);
            if (InvulnerableTimer > 0f) InvulnerableTimer = Mathf.Max(0f, InvulnerableTimer - dt);
            if (coilGraceTimer > 0f) coilGraceTimer = Mathf.Max(0f, coilGraceTimer - dt);
            JustStruck = false;
            JustSwallowed = false;
            JustEscapedPrey = false;
            JustPerchDropped = false;
            Starved = false;
            if (perchDropTimer > 0f) perchDropTimer = Mathf.Max(0f, perchDropTimer - dt);

            if (isSwallowing)
            {
                return TickSwallowing(dt, rainIntensity);
            }
            if (IsConstricting)
            {
                return TickConstriction(dt, turnInput, boostInput, rainIntensity);
            }

            if (IsPerched)
            {
                StealthFactor = 1f;
                Boosting = false;
                Hunger = Mathf.Max(0f, Hunger - hungerDrainPerSecond * 0.35f * GameSettings.Current.HungerDrainMult * dt);
                Stamina = Mathf.Min(1f, Stamina + boostRegen * 1.35f * dt);
                if (Hunger <= 0f) { Starved = true; return false; }
                if (boostInput)
                {
                    IsPerched = false;
                    perchDropTimer = 0.55f;
                    strikeTimer = strikeDuration + 0.14f;
                    strikeCdTimer = strikeCooldown;
                    strikeAnimTime = 0f;
                    JustStruck = true;
                    JustPerchDropped = true;
                }
                else
                {
                    UpdateWetness(dt, rainIntensity);
                    UpdateBody(dt);
                    if (headMesh != null) headMesh.UpdateAnimations(clock, dt, targetMouthOpen);
                    SnakeSkin.UpdateDynamicPulse(skinMat, skinIndex, 0.08f, Wetness, SheddingProgress * 0.85f);
                    return true;
                }
            }

            if (strikeCdTimer > 0f) strikeCdTimer = Mathf.Max(0f, strikeCdTimer - dt);
            if (strikeTimer > 0f) strikeTimer = Mathf.Max(0f, strikeTimer - dt);

            float staminaDrainScale = Mathf.Pow(0.78f, PerkStaminaLevel) * GameSettings.Current.StaminaDrainMult;
            float staminaRegenScale = Mathf.Pow(1.25f, PerkStaminaLevel);

            if (ViperVisionActive)
            {
                float pitRelief = Mathf.Pow(0.65f, PerkStealthLevel);
                float venomTax = 1f + PerkVenomLevel * 0.15f;
                Stamina = Mathf.Max(0f, Stamina - 0.11f * staminaDrainScale * pitRelief * venomTax * dt);
                if (Stamina <= 0.02f) ViperVisionActive = false;
            }

            bool boostPressedEdge = boostInput && !prevBoostInput;
            prevBoostInput = boostInput;

            if (boostPressedEdge && strikeCdTimer <= 0f && Stamina >= strikeStaminaCost * staminaDrainScale && !exhausted)
            {
                strikeTimer = strikeDuration;
                strikeCdTimer = strikeCooldown;
                strikeAnimTime = 0f;
                Stamina = Mathf.Max(0f, Stamina - strikeStaminaCost * staminaDrainScale);
                JustStruck = true;
            }

            if (exhausted && !boostInput) exhausted = false;
            Boosting = StrikeActive || (boostInput && !exhausted && Stamina > 0f);
            if (!StrikeActive)
            {
                if (Boosting)
                {
                    Stamina = Mathf.Max(0f, Stamina - boostDrain * staminaDrainScale * dt);
                    if (Stamina <= 0f) exhausted = true;
                }
                else if (!ViperVisionActive)
                {
                    Stamina = Mathf.Min(1f, Stamina + boostRegen * staminaRegenScale * (frenzyActive ? 1.45f : 1f) * dt);
                }
            }

            // Açlık yavaşça azalır; atılma/boost, sıcak hava ve zorluk ön ayarına göre ölçeklenir.
            float coldStaminaTax = ThermalStress < -0.60f ? 1.25f : 1f;
            float drain = hungerDrainPerSecond * (Boosting ? boostHungerMultiplier : 1f) * Mathf.Max(0.8f, heatMultiplier) * GameSettings.Current.HungerDrainMult * coldStaminaTax;
            Hunger = Mathf.Max(0f, Hunger - drain * dt);
            if (Hunger <= 0f)
            {
                Starved = true;
                return false;
            }

            CurrentSurface = arena != null ? arena.GetSurfaceType(Head.position, biomeKey, rainIntensity) : ArenaBuilder.SurfaceType.Normal;
            float surfSpeedMul = 1f;
            float surfTurnMul = 1f;
            switch (CurrentSurface)
            {
                case ArenaBuilder.SurfaceType.Mud: surfSpeedMul = 0.84f; surfTurnMul = 0.78f; break;
                case ArenaBuilder.SurfaceType.Sand: surfSpeedMul = 0.88f; surfTurnMul = 0.85f; break;
                case ArenaBuilder.SurfaceType.Snow: surfSpeedMul = 0.86f; surfTurnMul = 0.72f; break;
                case ArenaBuilder.SurfaceType.RockLedge: surfSpeedMul = DescentRate > 0.5f ? 1.14f : (DescentRate < -0.5f ? 0.82f : 0.96f); break;
            }

            float speed = Mathf.Min(maxSpeed, baseSpeed + speedPerSegment * (activeCount - startSegments));
            if (PerkConstrictionLevel > 0) speed *= Mathf.Pow(0.94f, Mathf.Min(PerkConstrictionLevel, 3)); // Boğucu kas trade-off
            if (NauseaTimer > 0.1f) speed *= 0.88f;
            if (StrikeActive) speed *= strikeMultiplier * (DownhillMomentum ? 1.18f : 1f) * (perchDropTimer > 0f ? 1.55f : 1f);
            else if (Boosting) speed *= boostMultiplier;
            speed *= surfSpeedMul;
            if (InWater && !StrikeActive) speed *= 1.18f * (1f + PerkStaminaLevel * 0.28f); // Hidrodinamik yüzme bonusu
            if (frenzyActive) speed *= 1.10f;
            if (bonusBoostTime > 0f) { bonusBoostTime -= dt; speed *= 1.22f; }

            int steps = Mathf.Max(1, Mathf.CeilToInt(dt / MaxSubStep));
            float step = dt / steps;
            bool alive = true;
            for (int i = 0; i < steps && alive; i++)
            {
                SmoothedTurn = Mathf.Lerp(SmoothedTurn, turnInput, 1f - Mathf.Exp(-turnResponse * step));
                heading += SmoothedTurn * (turnSpeed * surfTurnMul) * step;
                Forward = Quaternion.Euler(0f, heading, 0f) * Vector3.forward;
                Vector3 nextPos = Head.position + (Forward * speed + knockbackVel) * step;
                if (knockbackVel.sqrMagnitude > 0.001f)
                    knockbackVel = Vector3.MoveTowards(knockbackVel, Vector3.zero, 28f * step);
                // Alt adım içinde yüksekliği güncelle: göl/nehirde su yüzeyinde yüzer.
                float rawGy = arena != null ? arena.GetHeightAt(nextPos.x, nextPos.z) : 0f;
                float surfY = arena != null ? Mathf.Max(rawGy, arena.WaterLevel - 0.10f) : rawGy;
                Head.position = new Vector3(nextPos.x, surfY + HeadHeight, nextPos.z);
                RecordPath();
                alive = !HitsSomething();
            }

            float headLift = Mathf.Sin(clock * 6f) * 0.025f + (StrikeActive ? 0.12f : 0f);
            UpdateWetness(dt, rainIntensity);
            InTallGrass = arena != null && arena.IsInTallGrass(Head.position);
            InAmbushCorridor = arena != null && arena.IsInAmbushCorridor(Head.position);
            if ((InTallGrass || InAmbushCorridor) && !Boosting && !StrikeActive)
                StealthFactor = Mathf.MoveTowards(StealthFactor, 1f, dt * (InAmbushCorridor ? 1.8f : 1.45f));
            else
                StealthFactor = Mathf.MoveTowards(StealthFactor, 0f, dt * 2.2f);
            float groundY = arena != null ? arena.GetHeightAt(Head.position.x, Head.position.z) : 0f;
            float instantDescent = dt > 0.0001f ? (prevHeadGroundY - groundY) / dt : 0f;
            DescentRate = Mathf.Lerp(DescentRate, instantDescent, 1f - Mathf.Exp(-7f * dt));
            prevHeadGroundY = groundY;
            float effectiveY = InWater ? Mathf.Max(groundY, arena.WaterLevel - 0.10f) : groundY;
            Vector3 groundNormal = InWater
                ? Vector3.up
                : (arena != null ? arena.GetNormalAt(Head.position.x, Head.position.z) : Vector3.up);
            Head.position = new Vector3(Head.position.x, effectiveY + HeadHeight + headLift, Head.position.z);

            Vector3 slopeForward = Vector3.ProjectOnPlane(Forward, groundNormal);
            if (slopeForward.sqrMagnitude < 0.0001f) slopeForward = Forward;
            else slopeForward.Normalize();
            Quaternion slopeRot = Quaternion.LookRotation(slopeForward, groundNormal) * Quaternion.Euler(StrikeActive ? -6f : 0f, 0f, -SmoothedTurn * 9f);
            Head.rotation = Quaternion.Slerp(Head.rotation, slopeRot, 1f - Mathf.Exp(-14f * dt));

            UpdateBody(dt);
            AnimateHeadStrikeVisual();
            if (headMesh != null) headMesh.UpdateAnimations(clock, dt, targetMouthOpen);

            float invulnShimmer = InvulnerableTimer > 0f ? (Mathf.Sin(clock * 28f) * 0.5f + 0.5f) * 0.55f : 0f;
            float skinPulse = digestionGlow * 0.85f + invulnShimmer + (StrikeActive ? 0.65f : (frenzyActive ? 0.35f : (Boosting ? 0.22f : 0f)));
            SnakeSkin.UpdateDynamicPulse(skinMat, skinIndex, skinPulse, Wetness, SheddingProgress * 0.85f, LastMutationTint);
            return alive;
        }

        private bool TickSwallowing(float dt, float rainIntensity)
        {
            swallowTimer -= dt;
            Boosting = false;
            targetMouthOpen = 1.42f;
            UpdateWetness(dt, rainIntensity);

            float gy = arena != null ? arena.GetHeightAt(ConstrictionAnchor.x, ConstrictionAnchor.z) : 0f;
            float surfY = arena != null ? Mathf.Max(gy, arena.WaterLevel - 0.10f) : gy;
            Vector3 targetPos = new Vector3(ConstrictionAnchor.x, surfY + HeadHeight + 0.08f, ConstrictionAnchor.z);
            Head.position = Vector3.Lerp(Head.position, targetPos, 1f - Mathf.Exp(-14f * dt));
            Vector3 toAnchor = ConstrictionAnchor - Head.position;
            toAnchor.y = 0f;
            if (toAnchor.sqrMagnitude > 0.01f)
            {
                Forward = toAnchor.normalized;
                heading = Mathf.Atan2(Forward.x, Forward.z) * Mathf.Rad2Deg;
                Head.rotation = Quaternion.Slerp(Head.rotation, Quaternion.LookRotation(Forward, Vector3.up), 1f - Mathf.Exp(-12f * dt));
            }
            RecordPath();
            UpdateBody(dt);
            if (headMesh != null) headMesh.UpdateAnimations(clock, dt, targetMouthOpen);
            SnakeSkin.UpdateDynamicPulse(skinMat, skinIndex, 0.72f + digestionGlow * 0.4f, Wetness, SheddingProgress * 0.85f);

            if (swallowTimer <= 0f)
            {
                isSwallowing = false;
                constrictTarget = null;
                coilGraceTimer = 0.65f;
                targetMouthOpen = 0f;
            }
            return true;
        }

        private bool TickConstriction(float dt, float turnInput, bool boostInput, float rainIntensity)
        {
            if (constrictTarget == null || !constrictTarget.Alive)
            {
                AbortConstriction(false);
                return true;
            }

            if (exhausted && !boostInput) exhausted = false;
            bool squeezing = boostInput && !exhausted && Stamina > 0.02f;
            Boosting = squeezing;

            float perkSpeed = (1f + PerkConstrictionLevel * 0.40f) * Mathf.Pow(0.92f, PerkStaminaLevel);
            float drainScale = Mathf.Pow(0.78f, PerkStaminaLevel);
            float baseRate = (1f / EcologyRules.GetConstrictionDuration(constrictTarget.Archetype)) * perkSpeed;
            if (squeezing)
            {
                ConstrictionProgress = Mathf.Min(1f, ConstrictionProgress + baseRate * 1.85f * dt);
                Stamina = Mathf.Max(0f, Stamina - 0.26f * drainScale * dt);
                if (Stamina <= 0f) exhausted = true;
                ConstrictionGrip = Mathf.Min(1f, ConstrictionGrip + 0.45f * dt);
            }
            else
            {
                ConstrictionProgress = Mathf.Min(1f, ConstrictionProgress + baseRate * 0.65f * dt);
                float gripDecay = constrictTarget.Archetype == PreyArchetype.Boar ? 0.34f : 0.20f;
                ConstrictionGrip -= gripDecay * dt;
                Stamina = Mathf.Min(1f, Stamina + boostRegen * 0.35f * dt);
            }

            if (Mathf.Abs(turnInput) > 0.75f)
                ConstrictionGrip -= 0.90f * dt;

            Hunger = Mathf.Max(0f, Hunger - hungerDrainPerSecond * 0.55f * dt);
            if (Hunger <= 0f)
            {
                AbortConstriction(true);
                Starved = true;
                return false;
            }

            // Avın etrafında giderek daralan sarmal (coil) hareketi
            float coilRadius = Mathf.Lerp(1.42f, 0.72f, ConstrictionProgress);
            coilAngle += (squeezing ? 6.8f : 4.6f) * dt;
            float px = ConstrictionAnchor.x + Mathf.Cos(coilAngle) * coilRadius;
            float pz = ConstrictionAnchor.z + Mathf.Sin(coilAngle) * coilRadius;
            float gy = arena != null ? arena.GetHeightAt(px, pz) : 0f;
            float surfY = arena != null ? Mathf.Max(gy, arena.WaterLevel - 0.10f) : gy;
            Head.position = new Vector3(px, surfY + HeadHeight + (squeezing ? 0.08f : 0f), pz);

            Vector3 tangent = new Vector3(-Mathf.Sin(coilAngle), 0f, Mathf.Cos(coilAngle));
            Forward = tangent.normalized;
            heading = Mathf.Atan2(Forward.x, Forward.z) * Mathf.Rad2Deg;
            Head.rotation = Quaternion.Slerp(Head.rotation, Quaternion.LookRotation(Forward, Vector3.up) * Quaternion.Euler(0f, 0f, -16f), 1f - Mathf.Exp(-14f * dt));
            RecordPath();
            UpdateWetness(dt, rainIntensity);

            targetMouthOpen = Mathf.Lerp(0.55f, 1.05f, ConstrictionProgress);
            UpdateBody(dt);
            if (headMesh != null) headMesh.UpdateAnimations(clock, dt, targetMouthOpen);
            SnakeSkin.UpdateDynamicPulse(skinMat, skinIndex, squeezing ? 0.55f : 0.25f, Wetness, SheddingProgress * 0.85f);

            if (ConstrictionProgress >= 1f)
            {
                isSwallowing = true;
                swallowTimer = 0.36f;
                JustSwallowed = true;
                constrictTarget.BeginSwallow(Head.position);
                PlayEatWave(EcologyRules.GetBolusStrength(constrictTarget.Archetype));
            }
            else if (ConstrictionGrip <= 0f)
            {
                AbortConstriction(true);
            }
            return true;
        }

        private void UpdateWetness(float dt, float rainIntensity = 0f)
        {
            float groundY = arena != null ? arena.GetHeightAt(Head.position.x, Head.position.z) : 0f;
            InWater = arena != null && groundY < arena.WaterLevel;
            bool nearShore = arena != null && groundY < arena.WaterLevel + 0.35f;
            float rainFloor = Mathf.Clamp01(rainIntensity) * 0.85f;
            if (InWater) Wetness = Mathf.MoveTowards(Wetness, 1f, dt * 2.4f);
            else if (rainFloor > Wetness) Wetness = Mathf.MoveTowards(Wetness, rainFloor, dt * 0.9f);
            else if (nearShore) Wetness = Mathf.MoveTowards(Wetness, Mathf.Max(Wetness, 0.48f), dt * 0.8f);
            else Wetness = Mathf.MoveTowards(Wetness, rainFloor, dt / 9f);
        }

        // 3 aşamalı görsel atılma animasyonu: Geri çekilme (anticipation) -> Öne hamle (lunge) -> Toparlanma
        private void AnimateHeadStrikeVisual()
        {
            if (headVisual == null) return;
            float zOff = 0f, yOff = 0f, pitch = 0f;
            if (strikeAnimTime < 0.055f)
            {
                float t = strikeAnimTime / 0.055f;
                zOff = -0.18f * t;
                yOff = 0.08f * t;
                pitch = -12f * t;
            }
            else if (strikeAnimTime < 0.28f)
            {
                float t = (strikeAnimTime - 0.055f) / 0.225f;
                zOff = Mathf.Lerp(-0.18f, 0.36f, Mathf.Sin(t * Mathf.PI * 0.5f));
                yOff = Mathf.Lerp(0.08f, 0.04f, t);
                pitch = Mathf.Lerp(-12f, 6f, t);
            }
            else if (strikeAnimTime < 0.44f)
            {
                float t = (strikeAnimTime - 0.28f) / 0.16f;
                zOff = Mathf.Lerp(0.36f, 0f, t);
                yOff = Mathf.Lerp(0.04f, 0f, t);
                pitch = Mathf.Lerp(6f, 0f, t);
            }
            headVisual.localPosition = new Vector3(0f, yOff, zOff);
            headVisual.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        private void RecordPath()
        {
            Vector3 head = Head.position;
            float dist = Vector3.Distance(head, path[newest]);
            while (dist >= SampleStep)
            {
                Vector3 next = Vector3.MoveTowards(path[newest], head, SampleStep);
                newest = (newest + 1) % path.Length;
                path[newest] = next;
                dist -= SampleStep;
            }
        }

        private void UpdateBody(float dt)
        {
            Vector3 from = Head.position;
            int read = 0;
            float walked = 0f;

            for (int i = 0; i < activeCount; i++)
            {
                float target = (i + 1) * segmentSpacing;
                Vector3 pos = from;
                while (read < path.Length)
                {
                    Vector3 to = path[(newest - read + path.Length) % path.Length];
                    float len = Vector3.Distance(from, to);
                    if (walked + len >= target && len > 0.0001f)
                    {
                        pos = Vector3.Lerp(from, to, (target - walked) / len);
                        break;
                    }
                    walked += len;
                    from = to;
                    pos = to;
                    read++;
                }

                float t = activeCount > 1 ? (float)i / (activeCount - 1) : 0f;
                float size = bodyDiameter * Mathf.Lerp(1f, 0.45f, t * t);
                size *= Mathf.Clamp01((clock - bornAt[i]) / 0.25f);
                spinePoints[i] = pos;
                spineRadii[i] = size;
            }

            TailPosition = activeCount > 0 ? spinePoints[activeCount - 1] : Head.position - Forward;

            float targetLen = Mathf.Min(activeCount * segmentSpacing, 70f);
            displayLength = Mathf.Lerp(displayLength, targetLen, 1f - Mathf.Exp(-8f * dt));

            if (bodyMesh != null)
            {
                float gaitScale = StrikeActive ? 1.55f : (Boosting ? 1.25f : 1f);
                bodyMesh.Rebuild(
                    Head.position,
                    Forward,
                    path,
                    newest,
                    displayLength,
                    bodyDiameter * 0.47f * (1f + Mathf.Min(PerkConstrictionLevel, 3) * 0.08f),
                    clock,
                    waves,
                    arena,
                    gaitScale,
                    waveStrengths);
            }
        }

        private bool HitsSomething()
        {
            Vector3 head = Head.position;
            if (arena != null && arena.IsBlocked(head, headRadius * 0.85f)) return true;
            if (IsConstricting || isSwallowing || coilGraceTimer > 0f) return false;

            for (int i = neckSegmentsToSkip; i < activeCount; i++)
            {
                if (clock - bornAt[i] < 0.5f) continue;
                float r = headRadius * 0.6f + spineRadii[i] * 0.35f;
                if ((spinePoints[i] - head).sqrMagnitude < r * r) return true;
            }
            return false;
        }

        public bool IsNear(Vector3 p, float distance)
        {
            float sq = distance * distance;
            if ((Head.position - p).sqrMagnitude < sq * 9f) return true;
            for (int i = 0; i < activeCount; i++)
                if ((spinePoints[i] - p).sqrMagnitude < sq) return true;
            return false;
        }

        private void OnDestroy()
        {
            if (skinMat != null) Destroy(skinMat);
            if (fallbackTextures != null)
                foreach (var t in fallbackTextures) if (t != null) Destroy(t);
        }
    }
}
