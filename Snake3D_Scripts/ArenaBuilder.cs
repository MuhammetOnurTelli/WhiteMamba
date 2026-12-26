using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Snake3D
{
    /// <summary>
    /// Geniş harita (120x120m) oluşturucu: SpatialGrid ile O(1) çarpışma, çayır/orman açıklığı/
    /// nehir kıyısı/kayalık sırt/kanyon sınırı bölgeleri, CC0 kaya oluşumları ve 4 yön anıtı.
    /// </summary>
    public class ArenaBuilder : MonoBehaviour
    {
        public float HalfSize { get; private set; }
        public Vector3[] CardinalLandmarks { get; private set; } = new Vector3[4];

        private readonly SpatialGrid spatialGrid = new SpatialGrid(6f);
        private readonly List<Material> materials = new List<Material>();
        private readonly List<Mesh> meshes = new List<Mesh>();
        private readonly Dictionary<string, Material> groundCache = new Dictionary<string, Material>();

        private Renderer groundRenderer;
        private Material borderAccentMat;
        private Material rockMat, boulderMat, boulderBMat;
        private Material barkMat, leafMatA, leafMatB, waterMat, reedMat, landmarkCrystalMat;

        public void Build(float halfSize, bool withObstacles, GameObject customRockPrefab = null)
        {
            HalfSize = halfSize;
            float size = halfSize * 2f;
            spatialGrid.Clear();
            WorldZones.GetCardinalLandmarks(halfSize, CardinalLandmarks);

            // PBR Kaya materyalleri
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

            // Doğa bölgesi materyalleri (URP/SnakeBase uyumlu)
            barkMat = VisualFactory.CreateMaterial(new Color(0.29f, 0.20f, 0.13f), 0f, 0.14f, 0f);
            leafMatA = VisualFactory.CreateMaterial(new Color(0.16f, 0.36f, 0.14f), 0f, 0.22f, 0f);
            leafMatB = VisualFactory.CreateMaterial(new Color(0.24f, 0.44f, 0.16f), 0f, 0.20f, 0f);
            waterMat = VisualFactory.CreateMaterial(new Color(0.12f, 0.42f, 0.50f), 0.08f, 0.94f, 0.35f);
            reedMat = VisualFactory.CreateMaterial(new Color(0.36f, 0.48f, 0.18f), 0f, 0.18f, 0f);
            landmarkCrystalMat = VisualFactory.CreateMaterial(new Color(0.32f, 0.90f, 0.80f), 2.1f, 0.9f, 0.3f);
            borderAccentMat = VisualFactory.CreateMaterial(new Color(0.25f, 0.86f, 0.70f), 1.35f, 0.6f, 0.2f);
            materials.AddRange(new[] { barkMat, leafMatA, leafMatB, waterMat, reedMat, landmarkCrystalMat, borderAccentMat });

            // Dünya ölçekli UV döşemeli PBR zemin
            var groundMesh = VisualFactory.CreateTiledPlaneMesh("ArenaGroundMesh", size + 6f, 24, 5.5f);
            meshes.Add(groundMesh);
            var groundGo = new GameObject("Ground");
            groundGo.transform.SetParent(transform, false);
            groundGo.AddComponent<MeshFilter>().sharedMesh = groundMesh;
            groundRenderer = groundGo.AddComponent<MeshRenderer>();
            groundRenderer.shadowCastingMode = ShadowCastingMode.Off;
            groundRenderer.receiveShadows = true;

            // Alt ada kaya tabanı
            var baseMat = VisualFactory.CreatePBRMaterial("Textures/Rock/rock", new Color(0.42f, 0.38f, 0.34f), 0.15f, 0f, 1.4f, new Vector2(14f, 2f));
            materials.Add(baseMat);
            var island = VisualFactory.Part(PrimitiveType.Cube, "IslandBase", transform,
                new Vector3(0f, -2.5f, 0f), new Vector3(size + 8f, 4.8f, size + 8f), baseMat);
            island.GetComponent<Renderer>().receiveShadows = true;

            // Dış kanyon bordür duvarı + uyarı şeridi
            float edge = halfSize + 0.85f;
            float stoneLen = size + 3.2f;
            VisualFactory.Part(PrimitiveType.Cube, "StoneWallN", transform, new Vector3(0f, 1.2f, edge), new Vector3(stoneLen, 2.5f, 1.4f), rockMat);
            VisualFactory.Part(PrimitiveType.Cube, "StoneWallS", transform, new Vector3(0f, 1.2f, -edge), new Vector3(stoneLen, 2.5f, 1.4f), rockMat);
            VisualFactory.Part(PrimitiveType.Cube, "StoneWallE", transform, new Vector3(edge, 1.2f, 0f), new Vector3(1.4f, 2.5f, stoneLen), rockMat);
            VisualFactory.Part(PrimitiveType.Cube, "StoneWallW", transform, new Vector3(-edge, 1.2f, 0f), new Vector3(1.4f, 2.5f, stoneLen), rockMat);

            float lineEdge = halfSize + 0.08f;
            VisualFactory.Part(PrimitiveType.Cube, "RimAccentN", transform, new Vector3(0f, 0.06f, lineEdge), new Vector3(size + 0.3f, 0.12f, 0.18f), borderAccentMat);
            VisualFactory.Part(PrimitiveType.Cube, "RimAccentS", transform, new Vector3(0f, 0.06f, -lineEdge), new Vector3(size + 0.3f, 0.12f, 0.18f), borderAccentMat);
            VisualFactory.Part(PrimitiveType.Cube, "RimAccentE", transform, new Vector3(lineEdge, 0.06f, 0f), new Vector3(0.18f, 0.12f, size + 0.3f), borderAccentMat);
            VisualFactory.Part(PrimitiveType.Cube, "RimAccentW", transform, new Vector3(-lineEdge, 0.06f, 0f), new Vector3(0.18f, 0.12f, size + 0.3f), borderAccentMat);

            BuildRiverEdge(halfSize);
            BuildCardinalLandmarks(customRockPrefab);
            BuildPerimeterDecor(halfSize, customRockPrefab);

            ApplyBiome("forest", new Color(0.95f, 1.0f, 0.92f), new Color(0.24f, 0.92f, 0.65f), 1.2f, false);

            if (!withObstacles) return;
            BuildForestClearings(halfSize);
            BuildRockyRidges(halfSize, customRockPrefab);
            BuildMeadowAnchors(halfSize, customRockPrefab);
        }

        private void BuildRiverEdge(float halfSize)
        {
            var riverRoot = new GameObject("RiverEdge").transform;
            riverRoot.SetParent(transform, false);

            const int segs = 38;
            var verts = new Vector3[(segs + 1) * 2];
            var norms = new Vector3[verts.Length];
            var uvs = new Vector2[verts.Length];
            var tris = new int[segs * 6];

            for (int i = 0; i <= segs; i++)
            {
                float t = (float)i / segs;
                float x = Mathf.Lerp(-halfSize + 1.2f, halfSize - 1.2f, t);
                float zc = WorldZones.RiverCenterZ(x, halfSize);
                verts[i * 2] = new Vector3(x, 0.03f, zc - WorldZones.RiverHalfWidth);
                verts[i * 2 + 1] = new Vector3(x, 0.03f, zc + WorldZones.RiverHalfWidth);
                norms[i * 2] = Vector3.up;
                norms[i * 2 + 1] = Vector3.up;
                uvs[i * 2] = new Vector2(t * 10f, 0f);
                uvs[i * 2 + 1] = new Vector2(t * 10f, 1f);
            }

            int ti = 0;
            for (int i = 0; i < segs; i++)
            {
                int a = i * 2, b = a + 1, c = a + 2, d = a + 3;
                tris[ti++] = a; tris[ti++] = b; tris[ti++] = c;
                tris[ti++] = b; tris[ti++] = d; tris[ti++] = c;
            }

            var riverMesh = new Mesh { name = "RiverSurfaceMesh" };
            riverMesh.vertices = verts;
            riverMesh.normals = norms;
            riverMesh.uv = uvs;
            riverMesh.triangles = tris;
            riverMesh.RecalculateBounds();
            meshes.Add(riverMesh);

            var waterGo = new GameObject("ShallowRiver");
            waterGo.transform.SetParent(riverRoot, false);
            waterGo.AddComponent<MeshFilter>().sharedMesh = riverMesh;
            var wr = waterGo.AddComponent<MeshRenderer>();
            wr.sharedMaterial = waterMat;
            wr.shadowCastingMode = ShadowCastingMode.Off;
            wr.receiveShadows = true;

            // Sığ nehir kıyısında dekoratif sazlık kümeleri (çarpışmasız)
            var rng = new System.Random(77);
            for (int i = 0; i < 28; i++)
            {
                float x = Mathf.Lerp(-halfSize + 6f, halfSize - 6f, (float)rng.NextDouble());
                float side = rng.NextDouble() < 0.5 ? -1f : 1f;
                float z = WorldZones.RiverCenterZ(x, halfSize) + side * (WorldZones.RiverHalfWidth + 0.55f + (float)rng.NextDouble() * 0.9f);
                for (int blade = 0; blade < 3; blade++)
                {
                    float h = 0.65f + (float)rng.NextDouble() * 0.6f;
                    var reed = VisualFactory.Part(PrimitiveType.Cylinder, "Reed", riverRoot,
                        new Vector3(x + (blade - 1) * 0.22f, h * 0.5f, z + ((float)rng.NextDouble() - 0.5f) * 0.25f),
                        new Vector3(0.08f, h * 0.5f, 0.08f), reedMat);
                    reed.transform.localRotation = Quaternion.Euler((float)(rng.NextDouble() - 0.5) * 18f, 0f, (float)(rng.NextDouble() - 0.5) * 18f);
                    reed.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                }
            }
        }

        private void BuildCardinalLandmarks(GameObject customRockPrefab)
        {
            var root = new GameObject("CardinalLandmarks").transform;
            root.SetParent(transform, false);

            for (int i = 0; i < CardinalLandmarks.Length; i++)
            {
                Vector3 pos = CardinalLandmarks[i];
                var obelisk = new GameObject("Landmark_" + i).transform;
                obelisk.SetParent(root, false);
                obelisk.localPosition = pos;

                VisualFactory.Part(PrimitiveType.Cylinder, "Pedestal", obelisk, new Vector3(0f, 0.6f, 0f), new Vector3(3.4f, 0.6f, 3.4f), rockMat);
                VisualFactory.Part(PrimitiveType.Cube, "Pillar", obelisk, new Vector3(0f, 4.4f, 0f), new Vector3(1.5f, 6.8f, 1.5f), rockMat);
                var crystal = VisualFactory.Part(PrimitiveType.Cube, "BeaconCrystal", obelisk, new Vector3(0f, 8.8f, 0f), Vector3.one * 1.15f, landmarkCrystalMat);
                crystal.transform.localRotation = Quaternion.Euler(45f, 0f, 45f);
                crystal.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

                spatialGrid.Add(pos, 1.9f);
                SpawnBoulderVisual(obelisk, new Vector3(1.8f, 0f, -1.2f), 1.9f, 500 + i * 19, customRockPrefab, i % 2 == 0, -0.2f);
            }
        }

        private void BuildForestClearings(float halfSize)
        {
            var forestRoot = new GameObject("ForestClearings").transform;
            forestRoot.SetParent(transform, false);

            var rng = new System.Random(1337);
            int placed = 0;
            for (int attempt = 0; attempt < 260 && placed < 32; attempt++)
            {
                float x = Mathf.Lerp(-halfSize + 10f, halfSize - 10f, (float)rng.NextDouble());
                float z = Mathf.Lerp(-halfSize + 10f, halfSize - 10f, (float)rng.NextDouble());
                Vector3 p = new Vector3(x, 0f, z);

                if (WorldZones.GetZoneAt(p, halfSize) != ZoneType.ForestClearing) continue;
                if (p.magnitude < 14f) continue;
                if (spatialGrid.IsBlocked(p, 5.2f)) continue;

                float scale = 0.85f + (float)rng.NextDouble() * 0.65f;
                SpawnTree(forestRoot, p, scale, rng);
                spatialGrid.Add(p, 0.72f * scale);
                placed++;
            }
        }

        private void SpawnTree(Transform parent, Vector3 pos, float scale, System.Random rng)
        {
            var tree = new GameObject("Tree").transform;
            tree.SetParent(parent, false);
            tree.localPosition = pos;
            tree.localRotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);

            float trunkH = 3.8f * scale;
            VisualFactory.Part(PrimitiveType.Cylinder, "Trunk", tree,
                new Vector3(0f, trunkH * 0.5f, 0f), new Vector3(0.68f * scale, trunkH * 0.5f, 0.68f * scale), barkMat);

            Material leaf = rng.NextDouble() < 0.5 ? leafMatA : leafMatB;
            // Katmanlı çam/meşe tacı
            var c1 = VisualFactory.Part(PrimitiveType.Sphere, "CanopyLow", tree,
                new Vector3(0f, trunkH + 0.3f * scale, 0f), new Vector3(3.4f * scale, 2.0f * scale, 3.4f * scale), leaf);
            var c2 = VisualFactory.Part(PrimitiveType.Sphere, "CanopyMid", tree,
                new Vector3(0.2f * scale, trunkH + 1.6f * scale, -0.15f * scale), new Vector3(2.6f * scale, 1.8f * scale, 2.6f * scale), leafMatB);
            var c3 = VisualFactory.Part(PrimitiveType.Sphere, "CanopyTop", tree,
                new Vector3(-0.15f * scale, trunkH + 2.7f * scale, 0.1f * scale), new Vector3(1.6f * scale, 1.4f * scale, 1.6f * scale), leafMatA);

            c1.GetComponent<Renderer>().receiveShadows = true;
            c2.GetComponent<Renderer>().receiveShadows = true;
            c3.GetComponent<Renderer>().receiveShadows = true;
        }

        private void BuildRockyRidges(float halfSize, GameObject customRockPrefab)
        {
            var ridgeRoot = new GameObject("RockyRidges").transform;
            ridgeRoot.SetParent(transform, false);

            var rng = new System.Random(4242);
            int placed = 0;
            for (int attempt = 0; attempt < 220 && placed < 18; attempt++)
            {
                float x = Mathf.Lerp(-halfSize + 10f, -halfSize * 0.16f, (float)rng.NextDouble());
                float z = Mathf.Lerp(-halfSize * 0.22f, halfSize - 10f, (float)rng.NextDouble());
                Vector3 p = new Vector3(x, 0f, z);

                if (WorldZones.IsNearRiverBank(p, halfSize, 3.5f)) continue;
                if (spatialGrid.IsBlocked(p, 5.8f)) continue;

                float r = 1.65f + (float)rng.NextDouble() * 1.45f;
                SpawnBoulderVisual(ridgeRoot, p, r * 2.15f, 300 + placed * 23, customRockPrefab, placed % 2 == 1, -0.22f);
                spatialGrid.Add(p, r);
                placed++;
            }
        }

        private void BuildMeadowAnchors(float halfSize, GameObject customRockPrefab)
        {
            float d = halfSize * 0.24f;
            AddRock(new Vector3(-d, 0f, d * 0.8f), 1.45f, 11, customRockPrefab, false);
            AddRock(new Vector3(d * 1.15f, 0f, d * 0.5f), 1.25f, 23, customRockPrefab, true);
            AddRock(new Vector3(d * 0.6f, 0f, -d * 0.45f), 1.30f, 37, customRockPrefab, true);
            AddRock(new Vector3(-d * 0.65f, 0f, -d * 0.5f), 1.50f, 51, customRockPrefab, false);
        }

        private void BuildPerimeterDecor(float halfSize, GameObject customRockPrefab)
        {
            var decorRoot = new GameObject("PerimeterDecor").transform;
            decorRoot.SetParent(transform, false);

            var rng = new System.Random(2026);
            float outer = halfSize + 2.8f;
            for (int i = 0; i < 24; i++)
            {
                float frac = (float)i / 24f;
                float angle = frac * Mathf.PI * 2f;
                float px = Mathf.Clamp(Mathf.Cos(angle) * outer * 1.35f, -outer, outer);
                float pz = Mathf.Clamp(Mathf.Sin(angle) * outer * 1.35f, -outer, outer);
                float diam = 3.2f + (float)rng.NextDouble() * 2.8f;
                SpawnBoulderVisual(decorRoot, new Vector3(px, 0f, pz), diam, 700 + i * 29, customRockPrefab, i % 2 == 0, -0.55f);
            }
        }

        private void AddRock(Vector3 pos, float radius, int seed, GameObject customRockPrefab, bool altVariant)
        {
            var root = new GameObject("RockObstacle").transform;
            root.SetParent(transform, false);
            root.localPosition = pos;
            SpawnBoulderVisual(root, Vector3.zero, radius * 2.15f, seed, customRockPrefab, altVariant, -0.14f);
            spatialGrid.Add(pos, radius);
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

        /// <summary>Bölüm atmosferi: PBR zemin dokusu, sınır ve yön anıtı vurgu renklerini günceller.</summary>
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
                        emissionIntensity: emissiveGround ? 1.45f : 0f,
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

            if (landmarkCrystalMat != null)
            {
                if (landmarkCrystalMat.HasProperty("_BaseColor")) landmarkCrystalMat.SetColor("_BaseColor", borderAccent);
                landmarkCrystalMat.EnableKeyword("_EMISSION");
                landmarkCrystalMat.SetColor("_EmissionColor", borderAccent * (emissionIntensity + 0.8f));
            }
        }

        /// <summary>Verilen daire duvara veya herhangi bir engele değiyor mu? (SpatialGrid O(1))</summary>
        public bool IsBlocked(Vector3 p, float radius)
        {
            if (Mathf.Abs(p.x) + radius > HalfSize || Mathf.Abs(p.z) + radius > HalfSize) return true;
            return spatialGrid.IsBlocked(p, radius);
        }

        public Vector3 GetAvoidanceVector(Vector3 p, float checkRadius)
        {
            return spatialGrid.GetAvoidanceVector(p, checkRadius);
        }

        /// <summary>0 (güvenli) ile 1 (sınır duvarına dayanmış) arası yakınlık uyarısı.</summary>
        public float GetBoundaryProximity(Vector3 p)
        {
            float distToWall = Mathf.Min(HalfSize - Mathf.Abs(p.x), HalfSize - Mathf.Abs(p.z));
            return Mathf.Clamp01(1f - distToWall / WorldZones.OuterRimBand);
        }

        public ZoneType GetZoneAt(Vector3 p)
        {
            return WorldZones.GetZoneAt(p, HalfSize);
        }

        private void OnDestroy()
        {
            foreach (var m in materials) if (m != null) Destroy(m);
            foreach (var mesh in meshes) if (mesh != null) Destroy(mesh);
        }
    }
}
