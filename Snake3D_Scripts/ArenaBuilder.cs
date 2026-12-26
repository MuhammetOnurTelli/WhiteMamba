using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Snake3D
{
    /// <summary>
    /// 1000x1000m (dış uçurumlarla 1080x1080m) parçalı (12x12 chunk LOD) doğal arazi yöneticisi.
    /// Sıfır MeshCollider / Raycast: GetHeightAt, GetNormalAt ve SpatialGrid ile çalışır.
    /// </summary>
    public class ArenaBuilder : MonoBehaviour
    {
        public enum SurfaceType { Normal, Mud, Sand, Snow, RockLedge }

        public float HalfSize { get; private set; }
        public float WaterLevel { get { return TerrainField.WaterLevel + waterLevelOffset; } }
        public TerrainField Field { get; private set; }
        public Vector3[] CardinalLandmarks { get; private set; } = new Vector3[4];
        public Vector3[] HerdHotspots { get; private set; } = new Vector3[6];
        public Vector3[] RockyShelters { get; private set; } = new Vector3[4];

        private const int MacroTexSize = 512;

        private readonly SpatialGrid spatialGrid = new SpatialGrid(10f);
        private readonly List<Material> materials = new List<Material>();
        private readonly List<Mesh> meshes = new List<Mesh>();
        private readonly List<Texture2D> createdTextures = new List<Texture2D>();
        private readonly Dictionary<string, Material> terrainMatCache = new Dictionary<string, Material>();
        private readonly Dictionary<string, Texture2D> waterTexCache = new Dictionary<string, Texture2D>();

        private TerrainChunkManager chunkManager;
        private Material rockMat, boulderMat, cairnStoneMat;
        private Material barkMat, pineMat, leafMat, grassMat, bushMat, waterMat, shelterGlowMat;
        private Material activeTerrainMat;
        private Transform waterPlaneTransform;
        private float waterLevelOffset;
        private float baseTerrainSmoothness = 0.18f;
        private float rainWetness;
        private float waterScroll;

        public void Build(float halfSize, bool withObstacles, GameObject customRockPrefab = null)
        {
            HalfSize = halfSize;
            Field = new TerrainField(halfSize);
            spatialGrid.Clear();

            WorldZones.GetCardinalLandmarks(halfSize, CardinalLandmarks);
            for (int i = 0; i < CardinalLandmarks.Length; i++)
                CardinalLandmarks[i].y = GetHeightAt(CardinalLandmarks[i].x, CardinalLandmarks[i].z);

            WorldZones.GetHerdHotspots(halfSize, HerdHotspots);
            for (int i = 0; i < HerdHotspots.Length; i++)
                HerdHotspots[i].y = GetHeightAt(HerdHotspots[i].x, HerdHotspots[i].z);

            // PBR kaya ve doğa materyalleri (tümü enableInstancing = true)
            rockMat = VisualFactory.CreatePBRMaterial("Textures/Rock/rock", new Color(0.88f, 0.86f, 0.82f), 0.24f, 0f, 1.35f, new Vector2(2f, 2f));
            boulderMat = Resources.Load<Texture2D>("Textures/Props/boulder_albedo") != null
                ? VisualFactory.CreatePBRMaterial("Textures/Props/boulder", Color.white, 0.28f, 0f, 1.2f, Vector2.one)
                : rockMat;
            cairnStoneMat = VisualFactory.CreatePBRMaterial("Textures/Rock/rock", new Color(0.76f, 0.74f, 0.70f), 0.22f, 0f, 1.4f, new Vector2(1.5f, 2f));
            barkMat = VisualFactory.CreateMaterial(new Color(0.28f, 0.19f, 0.12f), 0f, 0.14f, 0f);
            pineMat = VisualFactory.CreateMaterial(new Color(0.14f, 0.30f, 0.14f), 0f, 0.18f, 0f);
            leafMat = VisualFactory.CreateMaterial(new Color(0.24f, 0.42f, 0.16f), 0f, 0.20f, 0f);
            grassMat = VisualFactory.CreateMaterial(new Color(0.32f, 0.50f, 0.20f), 0f, 0.16f, 0f);
            bushMat = VisualFactory.CreateMaterial(new Color(0.22f, 0.38f, 0.17f), 0f, 0.18f, 0f);
            waterMat = VisualFactory.CreateMaterial(new Color(0.11f, 0.39f, 0.48f), 0.04f, 0.94f, 0.32f);
            shelterGlowMat = VisualFactory.CreateMaterial(new Color(0.56f, 0.90f, 0.84f), 0.85f, 0.45f, 0f);

            materials.AddRange(new[] { rockMat, cairnStoneMat, barkMat, pineMat, leafMat, grassMat, bushMat, waterMat, shelterGlowMat });
            if (boulderMat != rockMat) materials.Add(boulderMat);

            // Tek parça yansıtıcı su düzlemi (oyulmuş nehir yatağı ve 2 göl çanağını doldurur)
            BuildWaterPlane();
            BuildCardinalCairns(customRockPrefab);
            BuildRockyShelters();

            Material initialTerrainMat = GetOrCreateBiomeTerrainMaterial("forest", false);
            activeTerrainMat = initialTerrainMat;
            baseTerrainSmoothness = 0.18f;
            var chunkRoot = new GameObject("TerrainChunks").transform;
            chunkRoot.SetParent(transform, false);

            chunkManager = new TerrainChunkManager(
                chunkRoot, Field, spatialGrid, initialTerrainMat,
                barkMat, pineMat, leafMat, grassMat, bushMat, boulderMat);
            chunkManager.WarmStart(new Vector3(0f, 0f, -4f));
        }

        private void BuildWaterPlane()
        {
            // Sabit kıyı köpüğü + derinlik haritası (_BaseMap 1x1) ve kayan dalga normal haritası (_DetailNormalMap 105x105).
            var waterFoam = GetOrCreateWaterTex("forest");
            var waterNormal = BakeWaterNormalMap(128);
            createdTextures.Add(waterNormal);

            if (waterMat != null)
            {
                if (waterMat.HasProperty("_BaseMap"))
                {
                    waterMat.SetTexture("_BaseMap", waterFoam);
                    waterMat.SetTextureScale("_BaseMap", Vector2.one);
                }
                if (waterMat.HasProperty("_MainTex"))
                {
                    waterMat.SetTexture("_MainTex", waterFoam);
                    waterMat.SetTextureScale("_MainTex", Vector2.one);
                }
                if (waterMat.HasProperty("_BaseColor")) waterMat.SetColor("_BaseColor", Color.white);
                if (waterMat.HasProperty("_Smoothness")) waterMat.SetFloat("_Smoothness", 0.96f);
                if (waterMat.HasProperty("_Metallic")) waterMat.SetFloat("_Metallic", 0.36f);
                if (waterMat.HasProperty("_DetailNormalMap"))
                {
                    waterMat.EnableKeyword("_DETAIL_MULX2");
                    waterMat.SetTexture("_DetailNormalMap", waterNormal);
                    waterMat.SetTextureScale("_DetailAlbedoMap", new Vector2(105f, 105f));
                    if (waterMat.HasProperty("_DetailNormalMapScale")) waterMat.SetFloat("_DetailNormalMapScale", 0.45f);
                }
            }

            float size = Field.TotalHalfSize * 1.98f;
            var mesh = VisualFactory.CreateTiledPlaneMesh("WaterSurfaceMesh", size, 28, size);
            meshes.Add(mesh);
            var waterGo = new GameObject("WaterPlane");
            waterGo.transform.SetParent(transform, false);
            waterGo.transform.localPosition = new Vector3(0f, TerrainField.WaterLevel + waterLevelOffset, 0f);
            waterPlaneTransform = waterGo.transform;
            waterGo.AddComponent<MeshFilter>().sharedMesh = mesh;
            var wr = waterGo.AddComponent<MeshRenderer>();
            wr.sharedMaterial = waterMat;
            wr.shadowCastingMode = ShadowCastingMode.Off;
            wr.receiveShadows = true;
        }

        private Texture2D GetOrCreateWaterTex(string biomeKey)
        {
            Texture2D tex;
            if (waterTexCache.TryGetValue(biomeKey, out tex)) return tex;
            tex = Field.BakeWaterDepthAndFoamTexture(384, biomeKey);
            waterTexCache[biomeKey] = tex;
            createdTextures.Add(tex);
            return tex;
        }

        private static Texture2D BakeWaterNormalMap(int size)
        {
            var heights = new float[size * size];
            for (int y = 0; y < size; y++)
            {
                float v = ((float)y / size) * Mathf.PI * 2f;
                for (int x = 0; x < size; x++)
                {
                    float u = ((float)x / size) * Mathf.PI * 2f;
                    float w = Mathf.Sin(u * 3f + v * 2f) * 0.35f
                            + Mathf.Sin(u * 5f - v * 4f + 1.1f) * 0.25f
                            + Mathf.Cos(u * 2f + v * 6f - 0.6f) * 0.22f
                            + Mathf.Sin(u * 9f + v * 7f) * 0.12f;
                    heights[y * size + x] = w;
                }
            }

            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true, true)
            {
                name = "WaterRippleNormal",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear
            };
            var cols = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                int ym = (y - 1 + size) % size;
                int yp = (y + 1) % size;
                for (int x = 0; x < size; x++)
                {
                    int xm = (x - 1 + size) % size;
                    int xp = (x + 1) % size;
                    float dx = (heights[y * size + xp] - heights[y * size + xm]) * 1.8f;
                    float dy = (heights[yp * size + x] - heights[ym * size + x]) * 1.8f;
                    Vector3 n = new Vector3(-dx, -dy, 1f).normalized;
                    cols[y * size + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
                }
            }
            tex.SetPixels(cols);
            tex.Apply(true, false);
            return tex;
        }

        private void BuildCardinalCairns(GameObject customRockPrefab)
        {
            var root = new GameObject("NaturalLandmarks").transform;
            root.SetParent(transform, false);

            for (int i = 0; i < CardinalLandmarks.Length; i++)
            {
                Vector3 pos = CardinalLandmarks[i];
                var cairn = new GameObject("StoneCairn_" + i).transform;
                cairn.SetParent(root, false);
                cairn.localPosition = new Vector3(pos.x, pos.y - 0.5f, pos.z);

                VisualFactory.Part(PrimitiveType.Cylinder, "BaseStone", cairn, new Vector3(0f, 1.4f, 0f), new Vector3(6.0f, 1.6f, 6.0f), cairnStoneMat);
                VisualFactory.Part(PrimitiveType.Cube, "Monolith", cairn, new Vector3(0f, 8.0f, 0f), new Vector3(2.8f, 13.0f, 2.2f), cairnStoneMat)
                    .transform.localRotation = Quaternion.Euler(0f, i * 45f, (i % 2 == 0 ? 4f : -4f));
                VisualFactory.Part(PrimitiveType.Sphere, "CapStone", cairn, new Vector3(0f, 15.0f, 0f), new Vector3(2.4f, 1.3f, 2.4f), cairnStoneMat);

                spatialGrid.Add(new Vector3(pos.x, 0f, pos.z), 3.3f);
                if (customRockPrefab != null)
                    VisualFactory.InstantiateNormalizedModel(null, cairn, 3.8f, true, boulderMat, customRockPrefab);
            }
        }

        private void BuildRockyShelters()
        {
            var root = new GameObject("RockyShelters").transform;
            root.SetParent(transform, false);

            Vector2[] offsets =
            {
                new Vector2(36f, 42f),
                new Vector2(-118f, 66f),
                new Vector2(142f, -38f),
                new Vector2(-84f, -112f)
            };

            for (int i = 0; i < offsets.Length; i++)
            {
                float sx = Mathf.Clamp(offsets[i].x, -HalfSize + 40f, HalfSize - 40f);
                float sz = Mathf.Clamp(offsets[i].y, -HalfSize + 40f, HalfSize - 40f);
                float sy = Mathf.Max(GetHeightAt(sx, sz), WaterLevel + 0.4f);
                RockyShelters[i] = new Vector3(sx, sy, sz);

                var alcove = new GameObject("RockyShelter_" + i).transform;
                alcove.SetParent(root, false);
                alcove.localPosition = new Vector3(sx, sy - 0.3f, sz);
                alcove.localRotation = Quaternion.Euler(0f, i * 87f, 0f);

                // Kemerli kaya kovuğu (oyuncunun içine girip deri değiştirmesi için çarpışmasız açıklık)
                VisualFactory.Part(PrimitiveType.Sphere, "LeftPillar", alcove, new Vector3(-3.8f, 1.5f, -0.4f), new Vector3(3.2f, 3.6f, 3.8f), cairnStoneMat);
                VisualFactory.Part(PrimitiveType.Sphere, "RightPillar", alcove, new Vector3(3.8f, 1.5f, -0.4f), new Vector3(3.2f, 3.6f, 3.8f), cairnStoneMat);
                VisualFactory.Part(PrimitiveType.Sphere, "BackWall", alcove, new Vector3(0f, 1.8f, -3.4f), new Vector3(6.8f, 4.0f, 2.8f), cairnStoneMat);
                var arch = VisualFactory.Part(PrimitiveType.Sphere, "Overhang", alcove, new Vector3(0f, 3.7f, -0.8f), new Vector3(8.8f, 2.2f, 5.6f), cairnStoneMat);
                arch.transform.localRotation = Quaternion.Euler(8f, 0f, 0f);

                var pad = VisualFactory.Part(PrimitiveType.Cylinder, "ShelterRing", alcove, new Vector3(0f, 0.34f, 0.6f), new Vector3(6.8f, 0.02f, 6.8f), shelterGlowMat);
                var pr = pad.GetComponent<Renderer>();
                pr.shadowCastingMode = ShadowCastingMode.Off;
                pr.receiveShadows = false;
            }
        }

        public bool IsNearRockyShelter(Vector3 pos, float radius = 7.5f)
        {
            return FindNearestRockyShelterIndex(pos, radius) >= 0;
        }

        public int FindNearestRockyShelterIndex(Vector3 pos, float maxRadius = 8.0f)
        {
            float bestSq = maxRadius * maxRadius;
            int bestIdx = -1;
            for (int i = 0; i < RockyShelters.Length; i++)
            {
                float dx = pos.x - RockyShelters[i].x;
                float dz = pos.z - RockyShelters[i].z;
                float sq = dx * dx + dz * dz;
                if (sq <= bestSq)
                {
                    bestSq = sq;
                    bestIdx = i;
                }
            }
            return bestIdx;
        }

        /// <summary>Ağaç veya kayaların çevrelediği dar pusu koridorlarını algılar (sıfır-collider).</summary>
        public bool IsInAmbushCorridor(Vector3 pos)
        {
            return spatialGrid.GetAvoidanceVector(pos, 5.6f).sqrMagnitude > 0.04f;
        }

        public void SetWaterLevelOffset(float offset)
        {
            waterLevelOffset = Mathf.Clamp(offset, -0.35f, 1.25f);
            if (waterPlaneTransform != null)
                waterPlaneTransform.localPosition = new Vector3(0f, TerrainField.WaterLevel + waterLevelOffset, 0f);
        }

        /// <summary>Sıfır-collider deterministik uzun çim/çalı gizlenme alanı sorgusu.</summary>
        public bool IsInTallGrass(Vector3 pos)
        {
            ZoneType z = GetZoneAt(pos);
            if (z != ZoneType.Meadow && z != ZoneType.ForestClearing) return false;
            float gy = GetHeightAt(pos.x, pos.z);
            if (gy <= WaterLevel + 0.6f) return false;
            if (GetNormalAt(pos.x, pos.z).y <= 0.84f) return false;
            return Mathf.PerlinNoise(pos.x * 0.045f + 19f, pos.z * 0.045f + 19f) > 0.46f;
        }

        public void SetRainWetness(float rainAmount)
        {
            rainWetness = Mathf.Clamp01(rainAmount);
            if (activeTerrainMat != null)
            {
                Color tint = Color.Lerp(Color.white, new Color(0.78f, 0.81f, 0.86f), rainWetness);
                if (activeTerrainMat.HasProperty("_BaseColor")) activeTerrainMat.SetColor("_BaseColor", tint);
                if (activeTerrainMat.HasProperty("_Color")) activeTerrainMat.SetColor("_Color", tint);
                if (activeTerrainMat.HasProperty("_Smoothness"))
                    activeTerrainMat.SetFloat("_Smoothness", Mathf.Lerp(baseTerrainSmoothness, 0.62f, rainWetness));
            }
        }

        public SurfaceType GetSurfaceType(Vector3 pos, string biomeKey, float rainIntensity)
        {
            if (GetNormalAt(pos.x, pos.z).y < 0.83f) return SurfaceType.RockLedge;
            float gy = GetHeightAt(pos.x, pos.z);
            if (gy < WaterLevel + 1.15f || (rainIntensity > 0.45f && biomeKey == "forest" && gy < 1.8f))
                return SurfaceType.Mud;
            if (biomeKey == "desert") return SurfaceType.Sand;
            if (biomeKey == "ice") return SurfaceType.Snow;
            return SurfaceType.Normal;
        }

        public void Tick(Vector3 focusPos, float windStrength = 0f)
        {
            if (chunkManager != null) chunkManager.Tick(focusPos);
            if (waterMat != null && waterMat.HasProperty("_DetailAlbedoMap"))
            {
                waterScroll += Time.deltaTime * Mathf.Lerp(0.055f, 0.115f, rainWetness) * (1f + windStrength * 0.6f);
                waterMat.SetTextureOffset("_DetailAlbedoMap", new Vector2(waterScroll, waterScroll * 0.63f));
            }
            if (windStrength > 0.1f && grassMat != null && bushMat != null)
            {
                float gust = 0.94f + Mathf.Sin(Time.time * 5.2f) * 0.06f * windStrength;
                Color gc = new Color(0.32f, 0.50f, 0.20f) * gust;
                Color bc = new Color(0.22f, 0.38f, 0.17f) * gust;
                if (grassMat.HasProperty("_BaseColor")) grassMat.SetColor("_BaseColor", gc);
                if (bushMat.HasProperty("_BaseColor")) bushMat.SetColor("_BaseColor", bc);
            }
        }

        private Material GetOrCreateBiomeTerrainMaterial(string biomeKey, bool emissiveGround)
        {
            Material tm;
            if (terrainMatCache.TryGetValue(biomeKey, out tm)) return tm;

            var macroTex = Field.BakeMacroAlbedoTexture(MacroTexSize, biomeKey);
            createdTextures.Add(macroTex);

            var template = Resources.Load<Material>("SnakeBase");
            Shader shader = GraphicsSettings.currentRenderPipeline != null
                ? Shader.Find("Universal Render Pipeline/Lit")
                : Shader.Find("Standard");
            tm = template != null ? new Material(template) : new Material(shader);
            tm.enableInstancing = true;

            if (tm.HasProperty("_BaseMap")) tm.SetTexture("_BaseMap", macroTex);
            if (tm.HasProperty("_MainTex")) tm.SetTexture("_MainTex", macroTex);
            if (tm.HasProperty("_BaseColor")) tm.SetColor("_BaseColor", Color.white);
            if (tm.HasProperty("_Color")) tm.SetColor("_Color", Color.white);
            if (tm.HasProperty("_Smoothness")) tm.SetFloat("_Smoothness", biomeKey == "ice" ? 0.56f : 0.18f);
            if (tm.HasProperty("_Metallic")) tm.SetFloat("_Metallic", 0f);

            // CC0 PBR detail dokusunu dev arazide keskin kalması için 160x160 döşe
            string detailPrefix = "Textures/Ground/" + biomeKey;
            var detailAlb = Resources.Load<Texture2D>(detailPrefix + "_albedo");
            var detailNorm = Resources.Load<Texture2D>(detailPrefix + "_normal");
            if (detailAlb != null && tm.HasProperty("_DetailAlbedoMap"))
            {
                tm.EnableKeyword("_DETAIL_MULX2");
                tm.SetTexture("_DetailAlbedoMap", detailAlb);
                tm.SetTextureScale("_DetailAlbedoMap", new Vector2(160f, 160f));
                if (tm.HasProperty("_DetailAlbedoMapScale")) tm.SetFloat("_DetailAlbedoMapScale", 0.55f);
            }
            if (detailNorm != null && tm.HasProperty("_DetailNormalMap"))
            {
                tm.EnableKeyword("_DETAIL_MULX2");
                tm.SetTexture("_DetailNormalMap", detailNorm);
                tm.SetTextureScale("_DetailNormalMap", new Vector2(160f, 160f));
                if (tm.HasProperty("_DetailNormalMapScale")) tm.SetFloat("_DetailNormalMapScale", 0.85f);
            }

            var emis = Resources.Load<Texture2D>(detailPrefix + "_emission");
            if (emissiveGround && emis != null && tm.HasProperty("_EmissionMap"))
            {
                tm.SetTexture("_EmissionMap", emis);
                tm.SetTextureScale("_EmissionMap", new Vector2(90f, 90f));
                tm.SetColor("_EmissionColor", new Color(1f, 0.42f, 0.12f) * 1.15f);
                tm.EnableKeyword("_EMISSION");
            }
            else
            {
                tm.DisableKeyword("_EMISSION");
            }

            terrainMatCache[biomeKey] = tm;
            materials.Add(tm);
            return tm;
        }

        public void ApplyBiome(string biomeKey, Color groundTint, Color borderAccent, float emissionIntensity, bool emissiveGround)
        {
            Material tm = GetOrCreateBiomeTerrainMaterial(biomeKey, emissiveGround);
            activeTerrainMat = tm;
            baseTerrainSmoothness = biomeKey == "ice" ? 0.56f : 0.18f;
            SetRainWetness(rainWetness);
            if (chunkManager != null) chunkManager.SetTerrainMaterial(tm);

            if (waterMat != null)
            {
                var wt = GetOrCreateWaterTex(biomeKey);
                if (waterMat.HasProperty("_BaseMap")) waterMat.SetTexture("_BaseMap", wt);
                if (waterMat.HasProperty("_MainTex")) waterMat.SetTexture("_MainTex", wt);
                if (waterMat.HasProperty("_BaseColor")) waterMat.SetColor("_BaseColor", Color.white);
                if (biomeKey == "lava")
                {
                    waterMat.EnableKeyword("_EMISSION");
                    waterMat.SetColor("_EmissionColor", new Color(1f, 0.36f, 0.08f) * 1.45f);
                }
                else
                {
                    waterMat.DisableKeyword("_EMISSION");
                    if (waterMat.HasProperty("_EmissionColor")) waterMat.SetColor("_EmissionColor", Color.black);
                }
            }
            if (pineMat != null)
            {
                Color pc = biomeKey == "ice" ? new Color(0.46f, 0.58f, 0.60f)
                         : biomeKey == "desert" ? new Color(0.44f, 0.42f, 0.22f)
                         : biomeKey == "lava" ? new Color(0.24f, 0.18f, 0.16f)
                         : new Color(0.14f, 0.30f, 0.14f);
                if (pineMat.HasProperty("_BaseColor")) pineMat.SetColor("_BaseColor", pc);
            }
            if (leafMat != null)
            {
                Color lc = biomeKey == "ice" ? new Color(0.68f, 0.76f, 0.82f)
                         : biomeKey == "desert" ? new Color(0.58f, 0.48f, 0.24f)
                         : biomeKey == "lava" ? new Color(0.38f, 0.20f, 0.14f)
                         : new Color(0.24f, 0.42f, 0.16f);
                if (leafMat.HasProperty("_BaseColor")) leafMat.SetColor("_BaseColor", lc);
            }
        }

        public float GetHeightAt(float x, float z)
        {
            return Field != null ? Field.GetHeightAt(x, z) : 0f;
        }

        public Vector3 GetNormalAt(float x, float z)
        {
            return Field != null ? Field.GetNormalAt(x, z) : Vector3.up;
        }

        public bool IsBlocked(Vector3 p, float radius)
        {
            if (Mathf.Abs(p.x) + radius > HalfSize || Mathf.Abs(p.z) + radius > HalfSize) return true;
            return spatialGrid.IsBlocked(p, radius);
        }

        public Vector3 GetAvoidanceVector(Vector3 p, float checkRadius)
        {
            return spatialGrid.GetAvoidanceVector(p, checkRadius);
        }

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
            if (chunkManager != null) chunkManager.Dispose();
            foreach (var m in materials) if (m != null) Destroy(m);
            foreach (var mesh in meshes) if (mesh != null) Destroy(mesh);
            foreach (var tex in createdTextures) if (tex != null) Destroy(tex);
        }
    }
}
