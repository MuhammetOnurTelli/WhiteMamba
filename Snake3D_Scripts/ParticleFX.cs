using UnityEngine;
using UnityEngine.Rendering;

namespace Snake3D
{
    /// <summary>
    /// Havuzlanmış organik parçacık efektleri: av yakalama patlamaları, koşan av toz izleri,
    /// atılma (Strike) şok tozları ve oyuncu etrafında kayan biyom atmosfer parçacıkları.
    /// </summary>
    public class ParticleFX : MonoBehaviour
    {
        private const int BurstPool = 280;
        private const int RainPool = 84;
        private const int MoteCount = 72;
        private const float MoteBoxHalf = 24f;

        private class Bit
        {
            public Transform t;
            public Renderer r;
            public Vector3 velocity;
            public float life, maxLife, size, gravity;
            public bool isScent;
            public bool isEnvenomed;
        }

        private readonly Bit[] bits = new Bit[BurstPool];
        private readonly Bit[] rainBits = new Bit[RainPool];
        private readonly Transform[] motes = new Transform[MoteCount];
        private readonly Vector3[] moteOffset = new Vector3[MoteCount];
        private Material foodMat, goldMat, boarMat, crashMat, dustMat, strikeMat, waterSplashMat, scentMat, venomMat, rainMat, shedMat, bloodMat, wetDropMat, leafMat, windMat, moteMat;
        private ArenaBuilder arena;
        private int next;
        private int nextRain;
        private float clock;
        private float trailTimer;
        private float splashTimer;
        private float windTimer;
        private float rainSpawnTimer;
        private float rainRippleTimer;
        private float wetTrailTimer;
        private float scentReveal;
        private float rainIntensity;
        private bool risingEmbers;
        private bool initialized;

        public void Init(ArenaBuilder arenaRef)
        {
            arena = arenaRef;
            foodMat = VisualFactory.CreateMaterial(new Color(0.95f, 0.34f, 0.24f), 1.3f, 0.7f);
            goldMat = VisualFactory.CreateMaterial(new Color(1.0f, 0.82f, 0.18f), 2.5f, 0.9f, 0.9f);
            boarMat = VisualFactory.CreateMaterial(new Color(1.0f, 0.56f, 0.24f), 1.6f, 0.6f);
            crashMat = VisualFactory.CreateMaterial(new Color(0.32f, 0.68f, 0.24f), 0.7f, 0.6f);
            dustMat = VisualFactory.CreateMaterial(new Color(0.72f, 0.64f, 0.52f), 0.12f, 0.12f);
            strikeMat = VisualFactory.CreateMaterial(new Color(0.45f, 0.95f, 0.78f), 1.7f, 0.6f);
            waterSplashMat = VisualFactory.CreateMaterial(new Color(0.78f, 0.94f, 1.0f), 0.45f, 0.92f, 0.1f);
            scentMat = VisualFactory.CreateMaterial(new Color(0.55f, 0.96f, 0.68f), 1.45f, 0.3f, 0f);
            venomMat = VisualFactory.CreateMaterial(new Color(0.42f, 1.0f, 0.14f), 2.3f, 0.6f, 0f);
            rainMat = VisualFactory.CreateMaterial(new Color(0.74f, 0.86f, 1.0f), 0.38f, 0.95f, 0.1f);
            shedMat = VisualFactory.CreateMaterial(new Color(0.92f, 0.94f, 0.96f), 0.55f, 0.82f, 0.18f);
            bloodMat = VisualFactory.CreateMaterial(new Color(0.76f, 0.08f, 0.08f), 0.95f, 0.65f, 0f);
            wetDropMat = VisualFactory.CreateMaterial(new Color(0.45f, 0.68f, 0.84f), 0.15f, 0.94f, 0.1f);
            leafMat = VisualFactory.CreateMaterial(new Color(0.32f, 0.64f, 0.24f), 0.10f, 0.35f, 0f);
            windMat = VisualFactory.CreateMaterial(new Color(0.88f, 0.96f, 1.0f), 1.65f, 0.5f, 0f);
            moteMat = VisualFactory.CreateMaterial(new Color(0.88f, 0.98f, 0.58f), 1.25f, 0.4f);

            for (int i = 0; i < BurstPool; i++)
            {
                var bit = new Bit();
                bit.r = Create("Bit", foodMat, PrimitiveType.Sphere);
                bit.t = bit.r.transform;
                bit.t.gameObject.SetActive(false);
                bits[i] = bit;
            }

            for (int i = 0; i < RainPool; i++)
            {
                var rb = new Bit();
                rb.r = Create("Rain", rainMat, PrimitiveType.Cube);
                rb.t = rb.r.transform;
                rb.t.gameObject.SetActive(false);
                rainBits[i] = rb;
            }

            for (int i = 0; i < MoteCount; i++)
            {
                motes[i] = Create("Mote", moteMat, PrimitiveType.Sphere).transform;
                motes[i].localScale = Vector3.one * Random.Range(0.05f, 0.12f);
                moteOffset[i] = new Vector3(
                    Random.Range(-MoteBoxHalf, MoteBoxHalf),
                    Random.Range(0.6f, 6.2f),
                    Random.Range(-MoteBoxHalf, MoteBoxHalf));
                motes[i].position = moteOffset[i];
            }
            initialized = true;
        }

        private bool IsReady()
        {
            return initialized && bits != null && bits[0] != null && bits[0].t != null
                && motes != null && motes[0] != null;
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
                Color d = Color.Lerp(particleColor, new Color(0.50f, 0.44f, 0.36f), 0.68f);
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
        public void Golden(Vector3 position) { Burst(position, goldMat, 58, 9.5f, 10.5f, 0.12f, 0.28f); }
        public void Crash(Vector3 position) { Burst(position, crashMat, 65, 8.5f, 14f, 0.12f, 0.28f); }

        public void PreyCatch(Vector3 position, PreyArchetype archetype)
        {
            if (archetype == PreyArchetype.GoldenStag) Golden(position);
            else if (archetype == PreyArchetype.Boar) Burst(position, boarMat, 42, 8.2f, 12.5f, 0.12f, 0.26f);
            else if (archetype == PreyArchetype.RiverFrog) Burst(position, waterSplashMat, 30, 6.2f, 11.5f, 0.09f, 0.20f);
            else Burst(position, foodMat, 28, 6.8f, 13f, 0.10f, 0.22f);
        }

        public void WaterRipple(Vector3 pos)
        {
            if (!IsReady()) return;
            float surfY = (arena != null ? arena.WaterLevel : 0f) + 0.05f;
            for (int n = 0; n < 4; n++)
            {
                Bit bit = bits[next];
                next = (next + 1) % BurstPool;
                if (bit == null || bit.t == null) continue;
                float ang = (n / 4f) * Mathf.PI * 2f + Random.Range(-0.4f, 0.4f);
                bit.velocity = new Vector3(Mathf.Cos(ang) * 1.4f, Random.Range(0.9f, 1.8f), Mathf.Sin(ang) * 1.4f);
                bit.gravity = 7.5f;
                bit.maxLife = bit.life = Random.Range(0.24f, 0.42f);
                bit.size = Random.Range(0.08f, 0.15f);
                bit.r.sharedMaterial = waterSplashMat;
                bit.t.position = new Vector3(pos.x, surfY, pos.z);
                bit.t.localScale = Vector3.one * bit.size;
                bit.t.gameObject.SetActive(true);
            }
        }

        public void PreyDust(Vector3 pos)
        {
            if (!IsReady()) return;
            for (int n = 0; n < 3; n++)
            {
                Bit bit = bits[next];
                next = (next + 1) % BurstPool;
                if (bit == null || bit.t == null) continue;
                bit.velocity = new Vector3(Random.Range(-1.1f, 1.1f), Random.Range(0.7f, 1.6f), Random.Range(-1.1f, 1.1f));
                bit.gravity = 2.6f;
                bit.maxLife = bit.life = Random.Range(0.28f, 0.48f);
                bit.size = Random.Range(0.10f, 0.18f);
                bit.r.sharedMaterial = dustMat;
                bit.t.position = new Vector3(pos.x, (arena != null ? arena.GetHeightAt(pos.x, pos.z) : 0f) + 0.14f, pos.z);
                bit.t.localScale = Vector3.one * bit.size;
                bit.t.gameObject.SetActive(true);
            }
        }

        public void StrikeBurst(Vector3 pos, Vector3 forward)
        {
            if (!IsReady()) return;
            for (int n = 0; n < 18; n++)
            {
                Bit bit = bits[next];
                next = (next + 1) % BurstPool;
                if (bit == null || bit.t == null) continue;
                Vector3 spread = (-forward + Random.onUnitSphere * 0.65f).normalized;
                spread.y = Mathf.Abs(spread.y) * 0.5f + 0.15f;
                bit.velocity = spread * Random.Range(3.5f, 7.5f);
                bit.gravity = 7.5f;
                bit.maxLife = bit.life = Random.Range(0.22f, 0.42f);
                bit.size = Random.Range(0.09f, 0.19f);
                bit.r.sharedMaterial = (n % 3 == 0) ? strikeMat : dustMat;
                bit.t.position = new Vector3(pos.x, (arena != null ? arena.GetHeightAt(pos.x, pos.z) : 0f) + 0.28f, pos.z);
                bit.t.localScale = Vector3.one * bit.size;
                bit.t.gameObject.SetActive(true);
            }
        }

        public void SetSensoryState(float revealAmount, float rainAmount)
        {
            scentReveal = Mathf.Clamp01(revealAmount);
            rainIntensity = Mathf.Clamp01(rainAmount);
        }

        public void VenomBurst(Vector3 pos)
        {
            Burst(pos, venomMat, 36, 7.6f, 9.5f, 0.09f, 0.22f);
        }

        public void ShedBurst(Vector3 pos)
        {
            Burst(pos, shedMat, 48, 6.2f, 4.2f, 0.12f, 0.26f);
        }

        public void InjuryDrop(Vector3 pos)
        {
            if (!IsReady()) return;
            Bit bit = bits[next];
            next = (next + 1) % BurstPool;
            if (bit == null || bit.t == null) return;
            float gy = arena != null ? arena.GetHeightAt(pos.x, pos.z) : 0f;
            bit.isScent = true;
            bit.isEnvenomed = false;
            bit.velocity = new Vector3(Random.Range(-0.2f, 0.2f), 0.15f, Random.Range(-0.2f, 0.2f));
            bit.gravity = 1.6f;
            bit.maxLife = bit.life = 4.2f;
            bit.size = 0.16f;
            bit.r.sharedMaterial = bloodMat;
            bit.t.position = new Vector3(pos.x, gy + 0.14f, pos.z);
            bit.t.localScale = Vector3.one * bit.size;
            bit.t.gameObject.SetActive(true);
        }

        public void EmitWetTrail(Vector3 pos, float dt)
        {
            if (!IsReady()) return;
            wetTrailTimer -= dt;
            if (wetTrailTimer > 0f) return;
            wetTrailTimer = 0.16f;
            Bit bit = bits[next];
            next = (next + 1) % BurstPool;
            if (bit == null || bit.t == null) return;
            float gy = arena != null ? arena.GetHeightAt(pos.x, pos.z) : 0f;
            bit.isScent = false;
            bit.isEnvenomed = false;
            bit.velocity = new Vector3(Random.Range(-0.3f, 0.3f), 0.3f, Random.Range(-0.3f, 0.3f));
            bit.gravity = 4.2f;
            bit.maxLife = bit.life = 1.15f;
            bit.size = 0.12f;
            bit.r.sharedMaterial = wetDropMat;
            bit.t.position = new Vector3(pos.x, gy + 0.10f, pos.z);
            bit.t.localScale = new Vector3(0.16f, 0.04f, 0.16f);
            bit.t.gameObject.SetActive(true);
        }

        public void EmitRain(Vector3 focusPos, float dt, float intensity)
        {
            if (!IsReady() || intensity <= 0.05f) return;
            rainSpawnTimer -= dt;
            float interval = Mathf.Lerp(0.045f, 0.012f, intensity);
            if (rainSpawnTimer <= 0f)
            {
                rainSpawnTimer = interval;
                int drops = intensity > 0.5f ? 3 : 2;
                for (int n = 0; n < drops; n++)
                {
                    Bit rb = rainBits[nextRain];
                    nextRain = (nextRain + 1) % RainPool;
                    if (rb == null || rb.t == null) continue;
                    float rx = focusPos.x + Random.Range(-22f, 22f);
                    float rz = focusPos.z + Random.Range(-22f, 22f);
                    float gy = arena != null ? Mathf.Max(arena.GetHeightAt(rx, rz), arena.WaterLevel) : 0f;
                    rb.t.position = new Vector3(rx, gy + Random.Range(14f, 22f), rz);
                    rb.t.rotation = Quaternion.Euler(8f, 0f, 6f);
                    rb.t.localScale = new Vector3(0.025f, 1.35f, 0.025f);
                    rb.velocity = new Vector3(-2.6f, -26f, -1.8f);
                    rb.gravity = 0f;
                    rb.maxLife = rb.life = 0.72f;
                    rb.t.gameObject.SetActive(true);
                }
            }
            rainRippleTimer -= dt;
            if (rainRippleTimer <= 0f)
            {
                rainRippleTimer = Mathf.Lerp(0.32f, 0.10f, intensity);
                float rx = focusPos.x + Random.Range(-16f, 16f);
                float rz = focusPos.z + Random.Range(-16f, 16f);
                if (arena != null && arena.GetHeightAt(rx, rz) < arena.WaterLevel)
                    WaterRipple(new Vector3(rx, arena.WaterLevel, rz));
            }
        }

        public void PreyScent(Vector3 pos, bool rare)
        {
            PreyScent(pos, rare, false);
        }

        public void PreyScent(Vector3 pos, bool rare, bool envenomed)
        {
            if (!IsReady()) return;
            Bit bit = bits[next];
            next = (next + 1) % BurstPool;
            if (bit == null || bit.t == null) return;
            float gy = arena != null ? arena.GetHeightAt(pos.x, pos.z) : 0f;
            bit.isScent = true;
            bit.isEnvenomed = envenomed;
            bit.velocity = new Vector3(Random.Range(-0.35f, 0.35f), Random.Range(0.75f, 1.25f), Random.Range(-0.35f, 0.35f));
            bit.gravity = -0.15f;
            bit.maxLife = bit.life = envenomed ? 3.2f : (rare ? 2.5f : 1.9f);
            bit.size = envenomed ? 0.28f : (rare ? 0.22f : 0.16f);
            bit.r.sharedMaterial = envenomed ? venomMat : (rare ? goldMat : scentMat);
            bit.t.position = new Vector3(pos.x, gy + 0.55f, pos.z);
            bit.t.localScale = Vector3.one * bit.size;
            bit.t.gameObject.SetActive(true);
        }

        public void GrassLeafBurst(Vector3 pos)
        {
            if (!IsReady()) return;
            float gy = (arena != null ? arena.GetHeightAt(pos.x, pos.z) : 0f) + 0.18f;
            for (int n = 0; n < 10; n++)
            {
                Bit bit = bits[next];
                next = (next + 1) % BurstPool;
                if (bit == null || bit.t == null) continue;
                bit.velocity = new Vector3(Random.Range(-2.6f, 2.6f), Random.Range(2.0f, 4.4f), Random.Range(-2.6f, 2.6f));
                bit.gravity = 7.2f;
                bit.maxLife = bit.life = Random.Range(0.45f, 0.85f);
                bit.size = Random.Range(0.09f, 0.18f);
                bit.r.sharedMaterial = leafMat;
                bit.t.position = new Vector3(pos.x, gy, pos.z);
                bit.t.rotation = Random.rotation;
                bit.t.localScale = new Vector3(bit.size * 1.4f, bit.size * 0.35f, bit.size * 0.8f);
                bit.t.gameObject.SetActive(true);
            }
        }

        public void EmitWindStreak(Vector3 pos, Vector3 forward, float dt)
        {
            if (!IsReady()) return;
            windTimer -= dt;
            if (windTimer > 0f) return;
            windTimer = 0.032f;
            Bit bit = bits[next];
            next = (next + 1) % BurstPool;
            if (bit == null || bit.t == null) return;
            Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
            Vector3 spawn = pos + right * Random.Range(-1.4f, 1.4f) + Vector3.up * Random.Range(0.35f, 1.1f);
            bit.velocity = -forward * Random.Range(14f, 20f);
            bit.gravity = 0f;
            bit.maxLife = bit.life = Random.Range(0.14f, 0.24f);
            bit.size = 0.08f;
            bit.r.sharedMaterial = windMat;
            bit.t.position = spawn;
            bit.t.rotation = Quaternion.LookRotation(forward);
            bit.t.localScale = new Vector3(0.045f, 0.045f, Random.Range(1.0f, 1.8f));
            bit.t.gameObject.SetActive(true);
        }

        public void EmitWaterSplash(Vector3 pos, float dt)
        {
            if (!IsReady()) return;
            splashTimer -= dt;
            if (splashTimer > 0f) return;
            splashTimer = 0.055f;
            float surfY = (arena != null ? arena.WaterLevel : 0f) + 0.06f;
            for (int n = 0; n < 2; n++)
            {
                Bit bit = bits[next];
                next = (next + 1) % BurstPool;
                if (bit == null || bit.t == null) continue;
                bit.velocity = new Vector3(Random.Range(-1.8f, 1.8f), Random.Range(1.8f, 3.4f), Random.Range(-1.8f, 1.8f));
                bit.gravity = 10.5f;
                bit.maxLife = bit.life = Random.Range(0.28f, 0.50f);
                bit.size = Random.Range(0.08f, 0.16f);
                bit.r.sharedMaterial = waterSplashMat;
                bit.t.position = new Vector3(pos.x, surfY, pos.z);
                bit.t.localScale = Vector3.one * bit.size;
                bit.t.gameObject.SetActive(true);
            }
        }

        public void EmitBoostDust(Vector3 pos, float dt)
        {
            if (!IsReady()) return;
            trailTimer -= dt;
            if (trailTimer > 0f) return;
            trailTimer = 0.045f;
            Bit bit = bits[next];
            next = (next + 1) % BurstPool;
            if (bit == null || bit.t == null) return;
            bit.velocity = new Vector3(Random.Range(-0.9f, 0.9f), Random.Range(0.8f, 2.0f), Random.Range(-0.9f, 0.9f));
            bit.gravity = risingEmbers ? -1.5f : 2.2f;
            bit.maxLife = bit.life = Random.Range(0.28f, 0.55f);
            bit.size = Random.Range(0.10f, 0.20f);
            bit.r.sharedMaterial = risingEmbers ? goldMat : dustMat;
            bit.t.position = new Vector3(pos.x, (arena != null ? arena.GetHeightAt(pos.x, pos.z) : 0f) + 0.14f, pos.z);
            bit.t.localScale = Vector3.one * bit.size;
            bit.t.gameObject.SetActive(true);
        }

        public void Clear()
        {
            if (!IsReady()) return;
            for (int i = 0; i < BurstPool; i++)
            {
                if (bits[i] == null || bits[i].t == null) continue;
                bits[i].life = 0f;
                bits[i].isScent = false;
                bits[i].isEnvenomed = false;
                bits[i].t.gameObject.SetActive(false);
            }
            for (int i = 0; i < RainPool; i++)
            {
                if (rainBits[i] == null || rainBits[i].t == null) continue;
                rainBits[i].life = 0f;
                rainBits[i].t.gameObject.SetActive(false);
            }
        }

        private void Burst(Vector3 position, Material mat, int count, float speed, float gravity, float minSize, float maxSize)
        {
            if (!IsReady()) return;
            for (int n = 0; n < count; n++)
            {
                Bit bit = bits[next];
                next = (next + 1) % BurstPool;
                if (bit == null || bit.t == null) continue;
                Vector3 dir = Random.onUnitSphere;
                dir.y = Mathf.Abs(dir.y) * 0.95f + 0.15f;
                bit.velocity = dir.normalized * Random.Range(speed * 0.35f, speed);
                bit.gravity = gravity;
                bit.maxLife = bit.life = Random.Range(0.42f, 0.95f);
                bit.size = Random.Range(minSize, maxSize);
                bit.r.sharedMaterial = mat;
                bit.isScent = false;
                bit.isEnvenomed = false;
                bit.t.position = position;
                bit.t.rotation = Random.rotation;
                bit.t.localScale = Vector3.one * bit.size;
                bit.t.gameObject.SetActive(true);
            }
        }

        public void Tick(float dt, Vector3 focusPos)
        {
            if (!IsReady()) return;
            clock += dt;

            for (int i = 0; i < BurstPool; i++)
            {
                Bit bit = bits[i];
                if (bit == null || bit.t == null || bit.life <= 0f) continue;
                float decayMul = bit.isScent ? (1f + rainIntensity * 2.2f) : 1f;
                bit.life -= dt * decayMul;
                if (bit.life <= 0f)
                {
                    bit.isScent = false;
                    bit.isEnvenomed = false;
                    bit.t.gameObject.SetActive(false);
                    continue;
                }
                bit.velocity += Vector3.down * (bit.gravity * dt);
                bit.t.position += bit.velocity * dt;
                float groundFloor = (arena != null ? arena.GetHeightAt(bit.t.position.x, bit.t.position.z) : 0f) + 0.08f;
                if (bit.t.position.y < groundFloor && bit.velocity.y < 0f)
                {
                    bit.t.position = new Vector3(bit.t.position.x, groundFloor, bit.t.position.z);
                    bit.velocity.y *= -0.35f;
                    bit.velocity.x *= 0.7f;
                    bit.velocity.z *= 0.7f;
                }
                if (bit.isScent)
                {
                    float revealScale = Mathf.Lerp(1.0f, bit.isEnvenomed ? 2.15f : 1.85f, scentReveal);
                    bit.t.localScale = Vector3.one * (bit.size * revealScale * Mathf.Clamp01(bit.life / bit.maxLife));
                }
                else if (bit.gravity != 0f)
                    bit.t.localScale = Vector3.one * (bit.size * (bit.life / bit.maxLife));
            }

            for (int i = 0; i < RainPool; i++)
            {
                Bit rb = rainBits[i];
                if (rb == null || rb.t == null || rb.life <= 0f) continue;
                rb.life -= dt;
                if (rb.life <= 0f)
                {
                    rb.t.gameObject.SetActive(false);
                    continue;
                }
                rb.t.position += rb.velocity * dt;
                float floorY = arena != null ? Mathf.Max(arena.GetHeightAt(rb.t.position.x, rb.t.position.z), arena.WaterLevel) : 0f;
                if (rb.t.position.y <= floorY)
                {
                    rb.life = 0f;
                    rb.t.gameObject.SetActive(false);
                }
            }

            // Ortam parçacıklarını geniş haritada oyuncu etrafında sürekli sarmala
            float span = MoteBoxHalf * 2f;
            for (int i = 0; i < MoteCount; i++)
            {
                if (motes[i] == null) continue;
                float p = clock * 0.45f + i * 1.13f;
                Vector3 o = moteOffset[i];
                float dx = Mathf.Repeat(o.x - focusPos.x + MoteBoxHalf, span) - MoteBoxHalf;
                float dz = Mathf.Repeat(o.z - focusPos.z + MoteBoxHalf, span) - MoteBoxHalf;
                float wx = focusPos.x + dx + Mathf.Sin(p) * 1.1f;
                float wz = focusPos.z + dz + Mathf.Cos(p * 0.7f) * 1.1f;
                float gy = arena != null ? arena.GetHeightAt(wx, wz) : 0f;
                float wy = gy + (risingEmbers
                    ? Mathf.Repeat(o.y + clock * (0.9f + (i % 5) * 0.25f), 6.2f) + 0.3f
                    : o.y + Mathf.Sin(p * 1.5f) * 0.55f);
                motes[i].position = new Vector3(wx, wy, wz);
            }
        }

        private void OnDestroy()
        {
            Material[] mats = { foodMat, goldMat, boarMat, crashMat, dustMat, strikeMat, waterSplashMat, scentMat, venomMat, rainMat, shedMat, bloodMat, wetDropMat, leafMat, windMat, moteMat };
            foreach (var m in mats) if (m != null) Destroy(m);
        }
    }
}
