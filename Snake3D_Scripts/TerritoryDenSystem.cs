using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Snake3D
{
    /// <summary>
    /// Oyuncunun kaya sığınaklarından birini "Ana Yuva" (Territory Den) olarak sahiplenmesini,
    /// fazla av erzakını taşıyıp depolamasını, yuvadan acil açlık/stamina yenilemesini ve
    /// korumasız kalan yuvadan çakal hırsızlığı riskini yönetir.
    /// </summary>
    public class TerritoryDenSystem : MonoBehaviour
    {
        public const int MaxCarriedRations = 3;
        public const int MaxCachedRations = 6;

        public bool HasClaimedDen { get { return DenIndex >= 0; } }
        public int DenIndex { get; private set; } = -1;
        public Vector3 DenPosition { get; private set; }
        public int CarriedRations { get; private set; }
        public int CachedRations { get; private set; }
        public float DenPingTimer { get; private set; }

        private ArenaBuilder arena;
        private Transform denRoot;
        private Transform pingBeacon;
        private readonly GameObject[] rationMeshes = new GameObject[MaxCachedRations];
        private Material rationMat, beaconMat;
        private float unguardedTimer;
        private float healCooldown;

        public void Init(ArenaBuilder arenaRef)
        {
            arena = arenaRef;
            denRoot = new GameObject("ClaimedDenMarkers").transform;
            denRoot.SetParent(transform, false);

            rationMat = VisualFactory.CreateMaterial(new Color(0.76f, 0.42f, 0.24f), 0.12f, 0.35f, 0f);
            beaconMat = VisualFactory.CreateMaterial(new Color(0.45f, 0.96f, 0.82f), 2.2f, 0.4f, 0f);

            for (int i = 0; i < MaxCachedRations; i++)
            {
                float ang = (i / (float)MaxCachedRations) * Mathf.PI * 2f;
                Vector3 local = new Vector3(Mathf.Cos(ang) * 2.1f, 0.22f, Mathf.Sin(ang) * 2.1f);
                var go = VisualFactory.Part(PrimitiveType.Sphere, "Ration_" + i, denRoot, local, new Vector3(0.72f, 0.42f, 0.56f), rationMat);
                go.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                go.SetActive(false);
                rationMeshes[i] = go;
            }

            var beacon = VisualFactory.Part(PrimitiveType.Cylinder, "DenPingBeacon", denRoot, new Vector3(0f, 16f, 0f), new Vector3(0.75f, 16f, 0.75f), beaconMat);
            var br = beacon.GetComponent<Renderer>();
            br.shadowCastingMode = ShadowCastingMode.Off;
            br.receiveShadows = false;
            pingBeacon = beacon.transform;
            pingBeacon.gameObject.SetActive(false);
            denRoot.gameObject.SetActive(false);
        }

        public void ResetDen()
        {
            DenIndex = -1;
            DenPosition = Vector3.zero;
            CarriedRations = 0;
            CachedRations = 0;
            DenPingTimer = 0f;
            unguardedTimer = 0f;
            healCooldown = 0f;
            if (denRoot != null) denRoot.gameObject.SetActive(false);
            if (pingBeacon != null) pingBeacon.gameObject.SetActive(false);
            RefreshRationVisuals();
        }

        public void ClaimDenAt(int shelterIndex)
        {
            if (arena == null || arena.RockyShelters == null) return;
            if (shelterIndex < 0 || shelterIndex >= arena.RockyShelters.Length) return;

            DenIndex = shelterIndex;
            DenPosition = arena.RockyShelters[shelterIndex];
            if (denRoot != null)
            {
                denRoot.position = DenPosition;
                denRoot.gameObject.SetActive(true);
            }
            DenPingTimer = 3.2f;
            if (pingBeacon != null) pingBeacon.gameObject.SetActive(true);
            unguardedTimer = 0f;
            RefreshRationVisuals();
        }

        public bool AddCarriedRation()
        {
            if (CarriedRations >= MaxCarriedRations) return false;
            CarriedRations++;
            return true;
        }

        public string PingDen(Vector3 playerPos)
        {
            if (!HasClaimedDen) return string.Empty;
            DenPingTimer = 4.0f;
            if (pingBeacon != null) pingBeacon.gameObject.SetActive(true);
            float dist = Vector2.Distance(new Vector2(playerPos.x, playerPos.z), new Vector2(DenPosition.x, DenPosition.z));
            return "YUVA İŞARETLENDİ (" + Mathf.RoundToInt(dist) + "m)";
        }

        public void Tick(float dt, Vector3 playerPos, SnakeController snake, Action<string> onBanner, Action onChime, float theftSlowdownMult = 1f)
        {
            if (!HasClaimedDen) return;

            if (DenPingTimer > 0f)
            {
                DenPingTimer = Mathf.Max(0f, DenPingTimer - dt);
                if (pingBeacon != null)
                {
                    pingBeacon.gameObject.SetActive(DenPingTimer > 0f);
                    float pulse = 0.65f + Mathf.Sin(Time.unscaledTime * 8f) * 0.25f;
                    pingBeacon.localScale = new Vector3(pulse, 16f, pulse);
                }
            }

            if (healCooldown > 0f) healCooldown = Mathf.Max(0f, healCooldown - dt);

            float dx = playerPos.x - DenPosition.x;
            float dz = playerPos.z - DenPosition.z;
            float distSq = dx * dx + dz * dz;

            if (distSq <= 7.5f * 7.5f)
            {
                unguardedTimer = 0f;
                if (CarriedRations > 0 && CachedRations < MaxCachedRations)
                {
                    int transfer = Mathf.Min(CarriedRations, MaxCachedRations - CachedRations);
                    CarriedRations -= transfer;
                    CachedRations += transfer;
                    RefreshRationVisuals();
                    if (onChime != null) onChime();
                    if (onBanner != null) onBanner("YUVA DEPOSU: +" + transfer + " ERZAK (" + CachedRations + "/" + MaxCachedRations + ")");
                }
                else if (CachedRations > 0 && healCooldown <= 0f && snake != null && (snake.Hunger < 0.85f || snake.Stamina < 0.85f))
                {
                    CachedRations--;
                    snake.RestoreHunger(0.38f);
                    snake.RestoreStamina(0.65f);
                    healCooldown = 3.5f;
                    RefreshRationVisuals();
                    if (onChime != null) onChime();
                    if (onBanner != null) onBanner("YUVA STOĞU KULLANILDI");
                }
            }
            else if (CachedRations > 0 && distSq > 75f * 75f)
            {
                unguardedTimer += dt * Mathf.Clamp(theftSlowdownMult, 0.1f, 1.5f);
                if (unguardedTimer >= 45f)
                {
                    unguardedTimer = 0f;
                    CachedRations--;
                    RefreshRationVisuals();
                    if (onBanner != null) onBanner("⚠ ÇAKALLAR YUVA STOĞUNDAN ÇALDI!");
                }
            }
        }

        private void RefreshRationVisuals()
        {
            for (int i = 0; i < rationMeshes.Length; i++)
            {
                if (rationMeshes[i] != null)
                    rationMeshes[i].SetActive(i < CachedRations);
            }
        }

        private void OnDestroy()
        {
            if (rationMat != null) Destroy(rationMat);
            if (beaconMat != null) Destroy(beaconMat);
        }
    }
}
