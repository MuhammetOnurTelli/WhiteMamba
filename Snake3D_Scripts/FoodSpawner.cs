using UnityEngine;
using UnityEngine.Rendering;

namespace Snake3D
{
    /// <summary>
    /// Gerçek CC0 taranmış elma modeli (food_apple.fbx) + metalik altın elma bonus küresi.
    /// Yemler tekrar kullanılır; zemin üzerinde yumuşak temas ışığı ve ince halo halkası vardır.
    /// </summary>
    public class FoodSpawner : MonoBehaviour
    {
        public float pickupRadius = 0.65f;
        public float goldenLifetime = 8f;
        public Vector2 goldenDelay = new Vector2(10f, 18f);

        public Vector3 NearestFoodPosition
        {
            get
            {
                if (golden != null && golden.gameObject.activeSelf && snake != null)
                {
                    float df = (food.position - snake.Head.position).sqrMagnitude;
                    float dg = (golden.position - snake.Head.position).sqrMagnitude;
                    return dg < df ? golden.position : food.position;
                }
                return food != null ? food.position : Vector3.zero;
            }
        }

        private ArenaBuilder arena;
        private SnakeController snake;
        private Transform food, golden;
        private Material appleMat, goldMat, ringFoodMat, ringGoldMat;
        private float goldenTimer;
        private float clock;

        public void Init(ArenaBuilder arenaRef, SnakeController snakeRef, GameObject customFoodPrefab = null, GameObject customGoldenPrefab = null)
        {
            arena = arenaRef;
            snake = snakeRef;

            if (Resources.Load<Texture2D>("Textures/Props/apple_albedo") != null)
                appleMat = VisualFactory.CreatePBRMaterial("Textures/Props/apple", Color.white, 0.72f, 0.02f, 1.0f, Vector2.one, new Color(0.8f, 0.12f, 0.08f), 0.12f);
            else
                appleMat = VisualFactory.CreateMaterial(new Color(0.88f, 0.12f, 0.10f), 0.25f, 0.85f, 0.05f);

            goldMat = VisualFactory.CreateMaterial(new Color(1.0f, 0.78f, 0.22f), 0.45f, 0.92f, 0.96f);
            ringFoodMat = VisualFactory.CreateMaterial(new Color(1.0f, 0.35f, 0.25f), 1.4f, 0.5f);
            ringGoldMat = VisualFactory.CreateMaterial(new Color(1.0f, 0.82f, 0.2f), 2.2f, 0.8f);

            food = BuildOrb("Food", appleMat, ringFoodMat, 0.92f, new Color(1f, 0.32f, 0.20f), 1.6f, customFoodPrefab);
            golden = BuildOrb("GoldenApple", goldMat, ringGoldMat, 1.15f, new Color(1f, 0.82f, 0.25f), 2.4f, customGoldenPrefab);
        }

        private Transform BuildOrb(string name, Material mat, Material ringMat, float diameter, Color lightColor, float lightIntensity, GameObject prefabOverride)
        {
            var root = new GameObject(name).transform;
            root.SetParent(transform, false);

            var visual = new GameObject("Visual").transform;
            visual.SetParent(root, false);

            var model = VisualFactory.InstantiateNormalizedModel("Models/food_apple", visual, diameter, false, mat, prefabOverride);
            if (model == null)
            {
                // Yedek elma silueti (gövde + sap)
                var body = VisualFactory.Part(PrimitiveType.Sphere, "AppleBody", visual, Vector3.zero, new Vector3(diameter, diameter * 0.9f, diameter), mat);
                body.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.On;
                var stem = VisualFactory.Part(PrimitiveType.Cylinder, "Stem", visual, new Vector3(0f, diameter * 0.52f, 0f), new Vector3(diameter * 0.1f, diameter * 0.2f, diameter * 0.1f), ringMat);
                stem.transform.localRotation = Quaternion.Euler(0f, 0f, 12f);
            }

            // Zemin temas halkası (meyvenin uzak kameradan bile net seçilmesini sağlar)
            var ring = VisualFactory.Part(PrimitiveType.Cylinder, "GroundHalo", root, new Vector3(0f, -0.55f, 0f), new Vector3(diameter * 1.15f, 0.015f, diameter * 1.15f), ringMat);
            ring.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            ring.GetComponent<Renderer>().receiveShadows = false;

            var glow = root.gameObject.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = lightColor;
            glow.range = 4.5f;
            glow.intensity = lightIntensity;
            return root;
        }

        public void ResetFood()
        {
            clock = 0f;
            golden.gameObject.SetActive(false);
            goldenTimer = Random.Range(goldenDelay.x, goldenDelay.y);
            Place(food);
        }

        public void Tick(float dt, out bool ateFood, out bool ateGolden)
        {
            clock += dt;
            Animate(food, 1.0f);
            ateFood = Touches(food);
            if (ateFood) Place(food);

            ateGolden = false;
            goldenTimer -= dt;
            if (golden.gameObject.activeSelf)
            {
                Animate(golden, 1.4f);
                bool visible = goldenTimer > 2f || Mathf.Repeat(clock * 6f, 1f) > 0.35f;
                golden.GetChild(0).gameObject.SetActive(visible);
                golden.GetChild(1).gameObject.SetActive(visible);
                golden.GetComponent<Light>().enabled = visible;
                ateGolden = Touches(golden);
                if (ateGolden || goldenTimer <= 0f)
                {
                    golden.gameObject.SetActive(false);
                    goldenTimer = Random.Range(goldenDelay.x, goldenDelay.y);
                }
            }
            else if (goldenTimer <= 0f)
            {
                golden.gameObject.SetActive(true);
                Place(golden);
                goldenTimer = goldenLifetime;
            }
        }

        private bool Touches(Transform orb)
        {
            Vector3 d = orb.position - snake.Head.position;
            d.y = 0f;
            float r = pickupRadius + snake.headRadius;
            return d.sqrMagnitude < r * r;
        }

        private void Animate(Transform orb, float speedMul)
        {
            Transform visual = orb.GetChild(0);
            visual.localRotation = Quaternion.Euler(Mathf.Sin(clock * 1.4f) * 8f, clock * 75f * speedMul, 0f);
            visual.localPosition = Vector3.up * (Mathf.Sin(clock * 3.0f * speedMul) * 0.11f);

            Transform halo = orb.GetChild(1);
            float pulse = 0.92f + Mathf.Sin(clock * 4f * speedMul) * 0.12f;
            halo.localScale = new Vector3(pulse * 1.05f, 0.012f, pulse * 1.05f);
        }

        private void Place(Transform orb)
        {
            float limit = arena.HalfSize - 1.5f;
            for (int attempt = 0; attempt < 100; attempt++)
            {
                var p = new Vector3(Random.Range(-limit, limit), 0.58f, Random.Range(-limit, limit));
                if (arena.IsBlocked(p, 1.25f)) continue;
                if (snake.IsNear(new Vector3(p.x, 0.46f, p.z), 1.35f)) continue;
                Transform other = orb == food ? golden : food;
                if (other.gameObject.activeSelf && (other.position - p).sqrMagnitude < 4f) continue;
                orb.position = p;
                return;
            }
            for (int attempt = 0; attempt < 100; attempt++)
            {
                var p = new Vector3(Random.Range(-limit, limit), 0.58f, Random.Range(-limit, limit));
                if (arena.IsBlocked(p, 0.85f)) continue;
                orb.position = p;
                return;
            }
        }

        private void OnDestroy()
        {
            Material[] mats = { appleMat, goldMat, ringFoodMat, ringGoldMat };
            foreach (var m in mats) if (m != null) Destroy(m);
        }
    }
}
