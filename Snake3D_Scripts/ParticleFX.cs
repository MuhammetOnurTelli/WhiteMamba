using UnityEngine;
using UnityEngine.Rendering;

namespace Snake3D
{
    /// <summary>
    /// Havuzlanmış organik parçacık efektleri, biyoma duyarlı ortam parçacıkları (polen/kum/kar/kor)
    /// ve boost sırasında kuyruktan yükselen toz/kıvılcım izi.
    /// </summary>
    public class ParticleFX : MonoBehaviour
    {
        private const int BurstPool = 180;
        private const int MoteCount = 70;

        private class Bit
        {
            public Transform t;
            public Renderer r;
            public Vector3 velocity;
            public float life, maxLife, size, gravity;
        }

        private readonly Bit[] bits = new Bit[BurstPool];
        private readonly Transform[] motes = new Transform[MoteCount];
        private readonly Vector3[] moteHome = new Vector3[MoteCount];
        private Material foodMat, goldMat, crashMat, dustMat, moteMat;
        private int next;
        private float clock;
        private float arenaHalf;
        private float trailTimer;
        private bool risingEmbers;

        public void Init(float arenaHalfSize)
        {
            arenaHalf = arenaHalfSize;
            foodMat = VisualFactory.CreateMaterial(new Color(0.95f, 0.25f, 0.16f), 1.4f, 0.7f);
            goldMat = VisualFactory.CreateMaterial(new Color(1.0f, 0.80f, 0.18f), 2.4f, 0.9f, 0.9f);
            crashMat = VisualFactory.CreateMaterial(new Color(0.32f, 0.68f, 0.24f), 0.7f, 0.6f);
            dustMat = VisualFactory.CreateMaterial(new Color(0.65f, 0.58f, 0.48f), 0.15f, 0.15f);
            moteMat = VisualFactory.CreateMaterial(new Color(0.88f, 0.98f, 0.58f), 1.25f, 0.4f);

            for (int i = 0; i < BurstPool; i++)
            {
                var bit = new Bit();
                bit.r = Create("Bit", foodMat, PrimitiveType.Sphere);
                bit.t = bit.r.transform;
                bit.t.gameObject.SetActive(false);
                bits[i] = bit;
            }

            for (int i = 0; i < MoteCount; i++)
            {
                motes[i] = Create("Mote", moteMat, PrimitiveType.Sphere).transform;
                motes[i].localScale = Vector3.one * Random.Range(0.05f, 0.11f);
                moteHome[i] = new Vector3(
                    Random.Range(-arenaHalfSize * 1.15f, arenaHalfSize * 1.15f),
                    Random.Range(0.6f, 5.5f),
                    Random.Range(-arenaHalfSize * 1.15f, arenaHalfSize * 1.15f));
                motes[i].position = moteHome[i];
            }
        }

        public void SetBiomeAtmosphere(Color particleColor, bool embers)
        {
            risingEmbers = embers;
            if (moteMat != null)
            {
                if (moteMat.HasProperty("_BaseColor")) moteMat.SetColor("_BaseColor", particleColor);
                if (moteMat.HasProperty("_Color")) moteMat.SetColor("_Color", particleColor);
                moteMat.EnableKeyword("_EMISSION");
                moteMat.SetColor("_EmissionColor", particleColor * (embers ? 2.2f : 1.0f));
            }
            if (dustMat != null)
            {
                Color d = Color.Lerp(particleColor, new Color(0.45f, 0.40f, 0.34f), 0.65f);
                if (dustMat.HasProperty("_BaseColor")) dustMat.SetColor("_BaseColor", d);
                if (dustMat.HasProperty("_Color")) dustMat.SetColor("_Color", d);
            }
        }

        private Renderer Create(string name, Material mat, PrimitiveType shape)
        {
            var go = VisualFactory.Part(shape, name, transform, Vector3.zero, Vector3.one, mat);
            var r = go.GetComponent<Renderer>();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return r;
        }

        public void Food(Vector3 position) { Burst(position, foodMat, 26, 6.5f, 13f, 0.10f, 0.22f); }
        public void Golden(Vector3 position) { Burst(position, goldMat, 52, 9.0f, 11f, 0.10f, 0.25f); }
        public void Crash(Vector3 position) { Burst(position, crashMat, 65, 8.5f, 14f, 0.12f, 0.28f); }

        public void EmitBoostDust(Vector3 pos, float dt)
        {
            trailTimer -= dt;
            if (trailTimer > 0f) return;
            trailTimer = 0.045f;
            Bit bit = bits[next];
            next = (next + 1) % BurstPool;
            bit.velocity = new Vector3(Random.Range(-0.9f, 0.9f), Random.Range(0.8f, 2.0f), Random.Range(-0.9f, 0.9f));
            bit.gravity = risingEmbers ? -1.5f : 2.2f;
            bit.maxLife = bit.life = Random.Range(0.28f, 0.55f);
            bit.size = Random.Range(0.10f, 0.20f);
            bit.r.sharedMaterial = risingEmbers ? goldMat : dustMat;
            bit.t.position = new Vector3(pos.x, 0.14f, pos.z);
            bit.t.localScale = Vector3.one * bit.size;
            bit.t.gameObject.SetActive(true);
        }

        public void Clear()
        {
            for (int i = 0; i < BurstPool; i++)
            {
                bits[i].life = 0f;
                bits[i].t.gameObject.SetActive(false);
            }
        }

        private void Burst(Vector3 position, Material mat, int count, float speed, float gravity, float minSize, float maxSize)
        {
            for (int n = 0; n < count; n++)
            {
                Bit bit = bits[next];
                next = (next + 1) % BurstPool;
                Vector3 dir = Random.onUnitSphere;
                dir.y = Mathf.Abs(dir.y) * 0.95f + 0.15f;
                bit.velocity = dir.normalized * Random.Range(speed * 0.35f, speed);
                bit.gravity = gravity;
                bit.maxLife = bit.life = Random.Range(0.42f, 0.95f);
                bit.size = Random.Range(minSize, maxSize);
                bit.r.sharedMaterial = mat;
                bit.t.position = position;
                bit.t.rotation = Random.rotation;
                bit.t.localScale = Vector3.one * bit.size;
                bit.t.gameObject.SetActive(true);
            }
        }

        public void Tick(float dt)
        {
            clock += dt;

            for (int i = 0; i < BurstPool; i++)
            {
                Bit bit = bits[i];
                if (bit.life <= 0f) continue;
                bit.life -= dt;
                if (bit.life <= 0f)
                {
                    bit.t.gameObject.SetActive(false);
                    continue;
                }
                bit.velocity += Vector3.down * (bit.gravity * dt);
                bit.t.position += bit.velocity * dt;
                if (bit.t.position.y < 0.05f && bit.velocity.y < 0f)
                {
                    bit.t.position = new Vector3(bit.t.position.x, 0.05f, bit.t.position.z);
                    bit.velocity.y *= -0.35f;
                    bit.velocity.x *= 0.7f;
                    bit.velocity.z *= 0.7f;
                }
                bit.t.localScale = Vector3.one * (bit.size * (bit.life / bit.maxLife));
            }

            for (int i = 0; i < MoteCount; i++)
            {
                float p = clock * 0.45f + i * 1.13f;
                if (risingEmbers)
                {
                    float y = Mathf.Repeat(moteHome[i].y + clock * (0.9f + (i % 5) * 0.25f), 6.2f) + 0.3f;
                    motes[i].position = new Vector3(
                        moteHome[i].x + Mathf.Sin(p) * 0.8f,
                        y,
                        moteHome[i].z + Mathf.Cos(p * 0.8f) * 0.8f);
                }
                else
                {
                    motes[i].position = moteHome[i] + new Vector3(
                        Mathf.Sin(p) * 1.1f,
                        Mathf.Sin(p * 1.5f) * 0.55f,
                        Mathf.Cos(p * 0.7f) * 1.1f);
                }
                float wrap = arenaHalf * 1.2f;
                if (motes[i].position.x > wrap) moteHome[i].x -= wrap * 2f;
            }
        }

        private void OnDestroy()
        {
            Material[] mats = { foodMat, goldMat, crashMat, dustMat, moteMat };
            foreach (var m in mats) if (m != null) Destroy(m);
        }
    }
}
