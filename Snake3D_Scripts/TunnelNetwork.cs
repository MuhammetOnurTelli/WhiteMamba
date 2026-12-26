using UnityEngine;
using UnityEngine.Rendering;

namespace Snake3D
{
    /// <summary>
    /// Kaya sığınaklarını deterministik çift yönlü yeraltı tünelleriyle bağlar (0<->1 ve 2<->3).
    /// Hızlı kanat değiştirme, yırtıcıdan kaçış ve gölgeli mağara çıkışı pusu bonusu sunar.
    /// </summary>
    public class TunnelNetwork : MonoBehaviour
    {
        private const float TransitDuration = 1.65f;

        public bool InTunnel { get; private set; }
        public float TunnelProgress { get { return InTunnel ? Mathf.Clamp01(1f - transitTimer / TransitDuration) : 0f; } }
        public float ExitAmbushTimer { get; private set; }
        public bool ExitAmbushActive { get { return ExitAmbushTimer > 0f; } }
        public Vector3 DestinationPos { get; private set; }

        private ArenaBuilder arena;
        private Vector3 startPos;
        private float transitTimer;
        private Material shaftMat, ringMat;

        public void Init(ArenaBuilder arenaRef)
        {
            arena = arenaRef;
            shaftMat = VisualFactory.CreateMaterial(new Color(0.72f, 0.88f, 0.98f), 0.72f, 0.2f, 0f);
            ringMat = VisualFactory.CreateMaterial(new Color(0.56f, 0.82f, 0.96f), 1.35f, 0.4f, 0f);

            if (arena != null && arena.RockyShelters != null)
            {
                for (int i = 0; i < arena.RockyShelters.Length; i++)
                {
                    Vector3 sp = arena.RockyShelters[i];
                    var portal = new GameObject("TunnelPortal_" + i).transform;
                    portal.SetParent(transform, false);
                    portal.localPosition = sp;

                    // Hafif mağara ışık huzmesi (rim/shaft lighting)
                    var shaft = VisualFactory.Part(PrimitiveType.Cylinder, "LightShaft", portal, new Vector3(0f, 7.5f, 1.2f), new Vector3(1.1f, 7.5f, 1.1f), shaftMat);
                    shaft.transform.localRotation = Quaternion.Euler(14f, 0f, 0f);
                    var sr = shaft.GetComponent<Renderer>();
                    sr.shadowCastingMode = ShadowCastingMode.Off;
                    sr.receiveShadows = false;

                    var ring = VisualFactory.Part(PrimitiveType.Cylinder, "PortalRing", portal, new Vector3(0f, 0.08f, 1.4f), new Vector3(2.8f, 0.02f, 2.8f), ringMat);
                    var rr = ring.GetComponent<Renderer>();
                    rr.shadowCastingMode = ShadowCastingMode.Off;
                    rr.receiveShadows = false;
                }
            }
        }

        public void ResetNetwork()
        {
            InTunnel = false;
            transitTimer = 0f;
            ExitAmbushTimer = 0f;
        }

        public bool TryBeginTransit(int fromShelterIndex, Vector3 playerPos)
        {
            if (InTunnel || arena == null || arena.RockyShelters == null) return false;
            if (fromShelterIndex < 0 || fromShelterIndex >= arena.RockyShelters.Length) return false;

            // Çift yönlü bağlantılar: 0 <-> 1 ve 2 <-> 3
            int targetIdx = (fromShelterIndex % 2 == 0) ? fromShelterIndex + 1 : fromShelterIndex - 1;
            if (targetIdx < 0 || targetIdx >= arena.RockyShelters.Length) return false;

            startPos = playerPos;
            DestinationPos = arena.RockyShelters[targetIdx] + new Vector3(0f, 0f, 3.8f);
            InTunnel = true;
            transitTimer = TransitDuration;
            return true;
        }

        public void Tick(float dt, SnakeController snake, out bool justExited)
        {
            justExited = false;
            if (ExitAmbushTimer > 0f) ExitAmbushTimer = Mathf.Max(0f, ExitAmbushTimer - dt);
            if (!InTunnel || snake == null || snake.Head == null) return;

            transitTimer -= dt;
            float u = Mathf.Clamp01(1f - transitTimer / TransitDuration);
            float ease = u * u * (3f - 2f * u);
            Vector3 p = Vector3.Lerp(startPos, DestinationPos, ease);
            float dip = Mathf.Sin(u * Mathf.PI) * -2.2f;
            float groundY = arena != null ? arena.GetHeightAt(p.x, p.z) : 0f;
            p.y = groundY + 0.46f + dip;

            Vector3 dir = DestinationPos - startPos;
            dir.y = 0f;
            snake.SetTunnelPosition(p, dir.sqrMagnitude > 0.01f ? dir.normalized : Vector3.forward);

            if (transitTimer <= 0f)
            {
                InTunnel = false;
                ExitAmbushTimer = 4.0f;
                Vector3 exit = new Vector3(DestinationPos.x, groundY + 0.46f, DestinationPos.z);
                snake.SetTunnelPosition(exit, dir.sqrMagnitude > 0.01f ? dir.normalized : Vector3.forward);
                justExited = true;
            }
        }

        private void OnDestroy()
        {
            if (shaftMat != null) Destroy(shaftMat);
            if (ringMat != null) Destroy(ringMat);
        }
    }
}
