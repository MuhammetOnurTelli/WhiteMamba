using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Snake3D
{
    /// <summary>
    /// Dünya ölçekli PBR zemin, taş bordürlü arena sınırı, gerçek CC0 3D kaya engelleri ve dış dekor kayaları.
    /// </summary>
    public class ArenaBuilder : MonoBehaviour
    {
        public float HalfSize { get; private set; }

        private struct Obstacle { public Vector3 position; public float radius; }
        private readonly List<Obstacle> obstacles = new List<Obstacle>();
        private readonly List<Material> materials = new List<Material>();
        private readonly List<Mesh> meshes = new List<Mesh>();
        private readonly Dictionary<string, Material> groundCache = new Dictionary<string, Material>();

        private Renderer groundRenderer;
        private Material borderAccentMat;
        private Material rockMat;
        private Material boulderMat;
        private Material boulderBMat;

        public void Build(float halfSize, bool withObstacles, GameObject customRockPrefab = null)
        {
            HalfSize = halfSize;
            float size = halfSize * 2f;

            // Kaya PBR materyalleri
            rockMat = VisualFactory.CreatePBRMaterial("Textures/Rock/rock", new Color(0.92f, 0.90f, 0.88f), 0.25f, 0f, 1.35f, new Vector2(2f, 2f));
            materials.Add(rockMat);

            boulderMat = Resources.Load<Texture2D>("Textures/Props/boulder_albedo") != null
                ? VisualFactory.CreatePBRMaterial("Textures/Props/boulder", Color.white, 0.28f, 0f, 1.2f, Vector2.one)
                : rockMat;
            if (boulderMat != rockMat) materials.Add(boulderMat);

            boulderBMat = Resources.Load<Texture2D>("Textures/Props/boulder_b_albedo") != null
                ? VisualFactory.CreatePBRMaterial("Textures/Props/boulder_b", Color.white, 0.28f, 0f, 1.2f, Vector2.one)
                : boulderMat;
            if (boulderBMat != boulderMat && boulderBMat != rockMat) materials.Add(boulderBMat);

            // Doğal ama seçilir sınır vurgu şeridi
            borderAccentMat = VisualFactory.CreateMaterial(new Color(0.25f, 0.82f, 0.72f), 1.35f, 0.6f, 0.2f);
            materials.Add(borderAccentMat);

            // Dünya ölçekli UV döşemeli PBR zemin (1K doku keskin görünür)
            var groundMesh = VisualFactory.CreateTiledPlaneMesh("ArenaGroundMesh", size + 2f, 12, 4.5f);
            meshes.Add(groundMesh);
            var groundGo = new GameObject("Ground");
            groundGo.transform.SetParent(transform, false);
            groundGo.AddComponent<MeshFilter>().sharedMesh = groundMesh;
            groundRenderer = groundGo.AddComponent<MeshRenderer>();
            groundRenderer.shadowCastingMode = ShadowCastingMode.Off;
            groundRenderer.receiveShadows = true;

            // Alt ada kaya tabanı (kamera açıldığında boşlukta yüzen düz kâğıt gibi durmasın)
            var baseMat = VisualFactory.CreatePBRMaterial("Textures/Rock/rock", new Color(0.45f, 0.40f, 0.37f), 0.15f, 0f, 1.4f, new Vector2(8f, 1.5f));
            materials.Add(baseMat);
            var island = VisualFactory.Part(PrimitiveType.Cube, "IslandBase", transform,
                new Vector3(0f, -1.85f, 0f), new Vector3(size + 3.2f, 3.65f, size + 3.2f), baseMat);
            island.GetComponent<Renderer>().receiveShadows = true;

            // Taş bordür duvarlar + ince parlayan tehlike çizgisi
            float edge = halfSize + 0.42f;
            float stoneLen = size + 1.4f;
            var wallN = VisualFactory.Part(PrimitiveType.Cube, "StoneWallN", transform, new Vector3(0f, 0.28f, edge), new Vector3(stoneLen, 0.62f, 0.72f), rockMat);
            var wallS = VisualFactory.Part(PrimitiveType.Cube, "StoneWallS", transform, new Vector3(0f, 0.28f, -edge), new Vector3(stoneLen, 0.62f, 0.72f), rockMat);
            var wallE = VisualFactory.Part(PrimitiveType.Cube, "StoneWallE", transform, new Vector3(edge, 0.28f, 0f), new Vector3(0.72f, 0.62f, stoneLen), rockMat);
            var wallW = VisualFactory.Part(PrimitiveType.Cube, "StoneWallW", transform, new Vector3(-edge, 0.28f, 0f), new Vector3(0.72f, 0.62f, stoneLen), rockMat);
            wallN.GetComponent<Renderer>().receiveShadows = true;
            wallS.GetComponent<Renderer>().receiveShadows = true;
            wallE.GetComponent<Renderer>().receiveShadows = true;
            wallW.GetComponent<Renderer>().receiveShadows = true;

            float lineEdge = halfSize + 0.04f;
            VisualFactory.Part(PrimitiveType.Cube, "RimAccentN", transform, new Vector3(0f, 0.03f, lineEdge), new Vector3(size + 0.16f, 0.06f, 0.10f), borderAccentMat);
            VisualFactory.Part(PrimitiveType.Cube, "RimAccentS", transform, new Vector3(0f, 0.03f, -lineEdge), new Vector3(size + 0.16f, 0.06f, 0.10f), borderAccentMat);
            VisualFactory.Part(PrimitiveType.Cube, "RimAccentE", transform, new Vector3(lineEdge, 0.03f, 0f), new Vector3(0.10f, 0.06f, size + 0.16f), borderAccentMat);
            VisualFactory.Part(PrimitiveType.Cube, "RimAccentW", transform, new Vector3(-lineEdge, 0.03f, 0f), new Vector3(0.10f, 0.06f, size + 0.16f), borderAccentMat);

            // Köşe sütun kayaları ve dış dekoratif kaya çerçevesi (çarpışmasız, atmosfer için)
            BuildPerimeterDecor(halfSize, customRockPrefab);

            // İlk varsayılan zemin
            ApplyBiome("forest", new Color(0.95f, 0.98f, 0.92f), new Color(0.25f, 0.90f, 0.68f), 1.1f, false);

            if (!withObstacles) return;
            float d = halfSize * 0.5f;
            AddRock(new Vector3(-d, 0f, d), 1.35f, 11, customRockPrefab, false);
            AddRock(new Vector3(d, 0f, d * 0.6f), 1.05f, 23, customRockPrefab, true);
            AddRock(new Vector3(-d * 0.7f, 0f, -d), 1.15f, 37, customRockPrefab, true);
            AddRock(new Vector3(d, 0f, -d), 1.50f, 51, customRockPrefab, false);
        }

        private void BuildPerimeterDecor(float halfSize, GameObject customRockPrefab)
        {
            var decorRoot = new GameObject("PerimeterDecor").transform;
            decorRoot.SetParent(transform, false);

            float corner = halfSize + 0.55f;
            Vector3[] corners =
            {
                new Vector3(-corner, 0f,  corner),
                new Vector3( corner, 0f,  corner),
                new Vector3(-corner, 0f, -corner),
                new Vector3( corner, 0f, -corner)
            };
            for (int i = 0; i < corners.Length; i++)
                SpawnBoulderVisual(decorRoot, corners[i], 2.2f, 100 + i * 17, customRockPrefab, i % 2 == 1, -0.22f);

            // Arena dış kenarlarında birkaç iri kaya (ufka derinlik katar)
            var rng = new System.Random(2026);
            float outer = halfSize + 2.2f;
            for (int i = 0; i < 12; i++)
            {
                float angle = (i / 12f) * Mathf.PI * 2f + 0.25f;
                float r = outer + (float)rng.NextDouble() * 1.4f;
                float px = Mathf.Clamp(Mathf.Cos(angle) * r, -halfSize - 2.6f, halfSize + 2.6f);
                float pz = Mathf.Clamp(Mathf.Sin(angle) * r, -halfSize - 2.6f, halfSize + 2.6f);
                if (Mathf.Abs(px) < halfSize + 1.2f && Mathf.Abs(pz) < halfSize + 1.2f) continue;
                float diam = 1.6f + (float)rng.NextDouble() * 1.8f;
                SpawnBoulderVisual(decorRoot, new Vector3(px, 0f, pz), diam, 200 + i * 29, customRockPrefab, i % 2 == 0, -0.45f);
            }
        }

        private void AddRock(Vector3 pos, float radius, int seed, GameObject customRockPrefab, bool altVariant)
        {
            var root = new GameObject("RockObstacle").transform;
            root.SetParent(transform, false);
            root.localPosition = pos;
            SpawnBoulderVisual(root, Vector3.zero, radius * 2.15f, seed, customRockPrefab, altVariant, -0.14f);
            obstacles.Add(new Obstacle { position = pos, radius = radius });
        }

        private void SpawnBoulderVisual(Transform parent, Vector3 localPos, float diameter, int seed, GameObject customRockPrefab, bool altVariant, float sinkY)
        {
            var holder = new GameObject("Boulder").transform;
            holder.SetParent(parent, false);
            holder.localPosition = new Vector3(localPos.x, sinkY, localPos.z);
            holder.localRotation = Quaternion.Euler(0f, (seed * 73) % 360, 0f);

            string resPath = altVariant && Resources.Load<GameObject>("Models/rock_boulder_b") != null
                ? "Models/rock_boulder_b"
                : "Models/rock_boulder";
            Material mat = altVariant ? boulderBMat : boulderMat;

            var model = VisualFactory.InstantiateNormalizedModel(resPath, holder, diameter, true, mat, customRockPrefab);
            if (model != null) return;

            // Hazır FBX yoksa yüksek detaylı organik kaya mesh'i üret.
            var mesh = VisualFactory.CreateIcosphereMesh("RockMesh_" + seed, diameter * 0.48f, 3, diameter * 0.14f, 0f, seed);
            meshes.Add(mesh);
            var go = new GameObject("ProceduralRock");
            go.transform.SetParent(holder, false);
            go.transform.localPosition = Vector3.up * (diameter * 0.28f);
            go.transform.localScale = new Vector3(1.05f, 0.78f, 0.96f);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = rockMat;
            mr.shadowCastingMode = ShadowCastingMode.On;
            mr.receiveShadows = true;
        }

        /// <summary>Bölüm teması: gerçek PBR zemin dokusunu ve sınır vurgusunu değiştirir.</summary>
        public void ApplyBiome(string biomeKey, Color groundTint, Color borderAccent, float emissionIntensity, bool emissiveGround)
        {
            Material gm;
            if (!groundCache.TryGetValue(biomeKey, out gm))
            {
                string prefix = "Textures/Ground/" + biomeKey;
                bool hasTex = Resources.Load<Texture2D>(prefix + "_albedo") != null;
                if (hasTex)
                {
                    gm = VisualFactory.CreatePBRMaterial(
                        prefix,
                        groundTint,
                        smoothness: biomeKey == "ice" ? 0.65f : 0.25f,
                        metallic: 0f,
                        bumpScale: biomeKey == "lava" ? 1.5f : 1.25f,
                        tiling: Vector2.one,
                        emissionTint: emissiveGround ? new Color(1f, 0.45f, 0.12f) : (Color?)null,
                        emissionIntensity: emissiveGround ? 1.65f : 0f,
                        occlusionStrength: 0.9f);
                }
                else
                {
                    gm = VisualFactory.CreateMaterial(groundTint * 0.4f, 0f, biomeKey == "ice" ? 0.6f : 0.15f);
                }
                groundCache[biomeKey] = gm;
                materials.Add(gm);
            }

            if (groundRenderer != null) groundRenderer.sharedMaterial = gm;

            if (borderAccentMat != null)
            {
                if (borderAccentMat.HasProperty("_BaseColor")) borderAccentMat.SetColor("_BaseColor", borderAccent);
                if (borderAccentMat.HasProperty("_Color")) borderAccentMat.SetColor("_Color", borderAccent);
                borderAccentMat.EnableKeyword("_EMISSION");
                borderAccentMat.SetColor("_EmissionColor", borderAccent * emissionIntensity);
            }
        }

        /// <summary>Verilen daire duvara veya engele değiyor mu?</summary>
        public bool IsBlocked(Vector3 p, float radius)
        {
            if (Mathf.Abs(p.x) + radius > HalfSize || Mathf.Abs(p.z) + radius > HalfSize) return true;
            for (int i = 0; i < obstacles.Count; i++)
            {
                float dx = p.x - obstacles[i].position.x;
                float dz = p.z - obstacles[i].position.z;
                float r = radius + obstacles[i].radius;
                if (dx * dx + dz * dz < r * r) return true;
            }
            return false;
        }

        private void OnDestroy()
        {
            foreach (var m in materials) if (m != null) Destroy(m);
            foreach (var mesh in meshes) if (mesh != null) Destroy(mesh);
        }
    }
}
