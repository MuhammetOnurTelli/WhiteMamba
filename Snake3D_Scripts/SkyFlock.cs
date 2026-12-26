using UnityEngine;
using UnityEngine.Rendering;

namespace Snake3D
{
    /// <summary>
    /// Gökyüzünde süzülen sıfır-GC atmaca/kartal sürüsü.
    /// Bir bölümü oyuncu çevresinde geniş daireler çizerken, diğer bölümü en yakın sürü odak
    /// noktasının (HerdHotspot) üzerinde döner (gökyüzüne bakarak av sürülerini bulmayı sağlar).
    /// </summary>
    public class SkyFlock : MonoBehaviour
    {
        private const int BirdCount = 14;
        private const int HerdGuideCount = 6;

        private class Bird
        {
            public Transform root;
            public Transform wingL;
            public Transform wingR;
            public float orbitRadius;
            public float angularSpeed;
            public float heightOffset;
            public float angle;
            public float flapSpeed;
            public float flapPhase;
            public bool guidesHerd;
        }

        private Bird[] birds;
        private ArenaBuilder arena;
        private Material featherMat;
        private bool initialized;

        public void Init(ArenaBuilder arenaRef)
        {
            arena = arenaRef;
            featherMat = VisualFactory.CreateMaterial(new Color(0.14f, 0.12f, 0.10f), 0f, 0.22f, 0.05f);
            birds = new Bird[BirdCount];

            for (int i = 0; i < BirdCount; i++)
            {
                bool isGuide = i < HerdGuideCount;
                var b = new Bird
                {
                    orbitRadius = isGuide ? Random.Range(16f, 34f) : Random.Range(42f, 88f),
                    angularSpeed = (i % 2 == 0 ? 1f : -1f) * (isGuide ? Random.Range(0.28f, 0.44f) : Random.Range(0.14f, 0.26f)),
                    heightOffset = isGuide ? Random.Range(24f, 36f) : Random.Range(30f, 52f),
                    angle = (i / (float)BirdCount) * Mathf.PI * 2f,
                    flapSpeed = Random.Range(3.2f, 5.4f),
                    flapPhase = Random.Range(0f, 6.28f),
                    guidesHerd = isGuide
                };

                var root = new GameObject("Hawk_" + i).transform;
                root.SetParent(transform, false);
                float sc = isGuide ? 1.15f : Random.Range(0.85f, 1.30f);

                // İnce kuş gövdesi ve kuyruk
                var body = VisualFactory.Part(PrimitiveType.Sphere, "Body", root, Vector3.zero, new Vector3(0.45f * sc, 0.25f * sc, 1.45f * sc), featherMat);
                body.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                var tail = VisualFactory.Part(PrimitiveType.Cube, "Tail", root, new Vector3(0f, 0f, -0.82f * sc), new Vector3(0.55f * sc, 0.06f * sc, 0.55f * sc), featherMat);
                tail.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

                b.wingL = MakeWing("WingL", root, -1f, sc);
                b.wingR = MakeWing("WingR", root, 1f, sc);
                b.root = root;
                birds[i] = b;
            }
            initialized = true;
        }

        private Transform MakeWing(string name, Transform parent, float side, float sc)
        {
            var pivot = new GameObject(name).transform;
            pivot.SetParent(parent, false);
            pivot.localPosition = new Vector3(0.14f * side * sc, 0.04f * sc, 0.06f * sc);
            var wing = VisualFactory.Part(PrimitiveType.Cube, "Feather", pivot,
                new Vector3(0.95f * side * sc, 0f, -0.05f * sc),
                new Vector3(1.9f * sc, 0.06f * sc, 0.52f * sc),
                featherMat);
            wing.transform.localRotation = Quaternion.Euler(0f, -12f * side, 0f);
            wing.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            return pivot;
        }

        private bool IsReady()
        {
            return initialized && birds != null && birds.Length > 0 && birds[0] != null && birds[0].root != null;
        }

        public void Tick(float dt, Vector3 focusPos, Vector3 carcassPos = default(Vector3), bool hasCarcass = false)
        {
            if (!IsReady()) return;

            Vector3 herdCenter = FindNearestHerd(focusPos);

            for (int i = 0; i < birds.Length; i++)
            {
                Bird b = birds[i];
                if (b == null || b.root == null) continue;

                b.angle += b.angularSpeed * dt;
                bool circlingCarcass = hasCarcass && i >= HerdGuideCount && i < HerdGuideCount + 4;
                Vector3 center = circlingCarcass ? carcassPos : (b.guidesHerd ? herdCenter : focusPos);
                float orbitR = circlingCarcass ? (9.5f + (i - HerdGuideCount) * 1.8f) : b.orbitRadius;
                float hOff = circlingCarcass ? (14.5f + (i - HerdGuideCount) * 1.6f) : b.heightOffset;

                float px = center.x + Mathf.Cos(b.angle) * orbitR;
                float pz = center.z + Mathf.Sin(b.angle) * orbitR;
                float groundY = arena != null ? arena.GetHeightAt(px, pz) : 0f;
                float py = groundY + hOff + Mathf.Sin(b.angle * 2f + b.flapPhase) * 2.2f;

                Vector3 prevPos = b.root.position;
                Vector3 nextPos = new Vector3(px, py, pz);
                b.root.position = nextPos;

                Vector3 dir = nextPos - prevPos;
                if (dir.sqrMagnitude > 0.0001f)
                {
                    float bank = b.angularSpeed > 0f ? -18f : 18f;
                    b.root.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up) * Quaternion.Euler(0f, 0f, bank);
                }

                // Doğal süzülme + aralıklı kanat çırpma
                float glideWave = Mathf.Sin(Time.time * 0.7f + b.flapPhase);
                float flap = glideWave > 0.35f
                    ? Mathf.Sin(Time.time * b.flapSpeed + b.flapPhase) * 28f
                    : 6f + glideWave * 4f;
                b.wingL.localRotation = Quaternion.Euler(0f, 0f, flap);
                b.wingR.localRotation = Quaternion.Euler(0f, 0f, -flap);
            }
        }

        private Vector3 FindNearestHerd(Vector3 focusPos)
        {
            var herds = arena != null ? arena.HerdHotspots : null;
            if (herds == null || herds.Length == 0) return focusPos;
            int bestIdx = 0;
            float bestSq = float.MaxValue;
            for (int i = 0; i < herds.Length; i++)
            {
                float dx = herds[i].x - focusPos.x;
                float dz = herds[i].z - focusPos.z;
                float sq = dx * dx + dz * dz;
                if (sq < bestSq)
                {
                    bestSq = sq;
                    bestIdx = i;
                }
            }
            return herds[bestIdx];
        }

        private void OnDestroy()
        {
            if (featherMat != null) Destroy(featherMat);
        }
    }
}
