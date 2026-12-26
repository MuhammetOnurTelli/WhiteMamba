using UnityEngine;
using UnityEngine.Rendering;

namespace Snake3D
{
    /// <summary>
    /// 1000x1000m (dış uçurum/dağ sırtlarıyla 1080x1080m) deterministik çok-oktav fBm yükseklik alanı.
    /// Chunk mesh üretimi ve çalışma zamanı fizik sorguları (GetHeightAt / GetNormalAt) aynı
    /// matematiksel formülü kullanır; MeshCollider veya Physics.Raycast gerekmez.
    /// </summary>
    public sealed class TerrainField
    {
        public const float WaterLevel = -0.50f;
        public const float RimPadding = 40f;

        public float PlayableHalfSize { get; private set; }
        public float TotalHalfSize { get; private set; }

        private const float NormalEps = 0.65f;
        private readonly float seedX;
        private readonly float seedZ;

        public TerrainField(float playableHalfSize, int seed = 2026)
        {
            PlayableHalfSize = playableHalfSize;
            TotalHalfSize = playableHalfSize + RimPadding;
            seedX = (seed % 97) * 13.37f + 41.2f;
            seedZ = (seed % 53) * 19.73f + 87.9f;
        }

        /// <summary>Verilen XZ koordinatındaki deterministik arazi yüksekliği (metre).</summary>
        public float GetHeightAt(float x, float z)
        {
            // 1. Geniş makro tepeler ve derin vadiler (4-oktav fBm)
            float macro = Fbm(x * 0.0042f + seedX, z * 0.0042f + seedZ, 4);
            float h = macro * 18.0f - 4.0f;

            // Orta ölçekli engebe
            h += (Mathf.PerlinNoise(x * 0.017f + seedX * 0.4f, z * 0.017f + seedZ * 0.4f) - 0.5f) * 2.8f;

            // 2. Başlangıç çayırı (oyuncu (0, -4) civarında yumuşak düz alan)
            float distCenter = Mathf.Sqrt(x * x + z * z);
            float startBlend = 1f - Smoothstep(26f, 74f, distCenter);
            h = Mathf.Lerp(h, 0.85f + (h - 0.85f) * 0.16f, startBlend);

            // 3. Batı / Kuzeybatı dağ sırtları (ridged multifractal)
            float ridgeZone = Smoothstep(-PlayableHalfSize * 0.05f, -PlayableHalfSize * 0.46f, x)
                            * Smoothstep(-PlayableHalfSize * 0.25f, PlayableHalfSize * 0.18f, z);
            if (ridgeZone > 0.001f)
            {
                float r1 = 1f - Mathf.Abs(Mathf.PerlinNoise(x * 0.0095f + 13.1f, z * 0.0095f + 29.7f) * 2f - 1f);
                float r2 = 1f - Mathf.Abs(Mathf.PerlinNoise(x * 0.022f + 51.4f, z * 0.022f + 11.3f) * 2f - 1f);
                h += ridgeZone * (r1 * r1 * 18.5f + r2 * 4.5f);
            }

            // 4. Kıvrımlı ana nehir yatağı
            float riverZ = WorldZones.RiverCenterZ(x, PlayableHalfSize);
            float distRiver = Mathf.Abs(z - riverZ);
            float riverCarve = 1f - Smoothstep(WorldZones.RiverHalfWidth * 0.55f, WorldZones.RiverHalfWidth * 2.8f, distRiver);
            if (riverCarve > 0.001f)
            {
                h = Mathf.Lerp(h, Mathf.Min(h, WaterLevel - 2.2f), riverCarve * 0.96f);
            }

            // 5. İki doğal göl çanağı (A ve B)
            Vector2 p2 = new Vector2(x, z);
            Vector2 lA = WorldZones.LakeCenterA(PlayableHalfSize);
            float rA = WorldZones.LakeRadiusA(PlayableHalfSize);
            float carveA = 1f - Smoothstep(rA * 0.40f, rA * 1.48f, Vector2.Distance(p2, lA));
            if (carveA > 0.001f)
                h = Mathf.Lerp(h, WaterLevel - 3.2f, carveA * 0.96f);

            Vector2 lB = WorldZones.LakeCenterB(PlayableHalfSize);
            float rB = WorldZones.LakeRadiusB(PlayableHalfSize);
            float carveB = 1f - Smoothstep(rB * 0.40f, rB * 1.50f, Vector2.Distance(p2, lB));
            if (carveB > 0.001f)
                h = Mathf.Lerp(h, WaterLevel - 2.9f, carveB * 0.96f);

            // 6. Dış çevre yüksek uçurum ve dağ duvarları (doğal dünya sınırı)
            float edgeDist = Mathf.Max(Mathf.Abs(x), Mathf.Abs(z));
            float rimStart = PlayableHalfSize - 20f;
            float rimBlend = Smoothstep(rimStart, TotalHalfSize - 4f, edgeDist);
            if (rimBlend > 0.001f)
            {
                float crag = 1f - Mathf.Abs(Mathf.PerlinNoise(x * 0.018f + 77f, z * 0.018f + 91f) * 2f - 1f);
                float peak = 28f + crag * 22f + Fbm(x * 0.01f, z * 0.01f, 2) * 14f;
                h += rimBlend * rimBlend * peak;
            }

            return h;
        }

        /// <summary>Merkezi sonlu fark ile pürüzsüz yüzey normali.</summary>
        public Vector3 GetNormalAt(float x, float z)
        {
            float hL = GetHeightAt(x - NormalEps, z);
            float hR = GetHeightAt(x + NormalEps, z);
            float hD = GetHeightAt(x, z - NormalEps);
            float hU = GetHeightAt(x, z + NormalEps);
            return new Vector3(hL - hR, 2f * NormalEps, hD - hU).normalized;
        }

        /// <summary>Yükseklik, eğim ve kıyı mesafesine göre biyom yüzey rengi.</summary>
        public Color EvaluateSurfaceColor(float x, float z, float height, Vector3 normal, string biomeKey)
        {
            Color valleyCol, hillCol, shoreCol, rockCol, peakCol;

            switch (biomeKey)
            {
                case "desert":
                    valleyCol = new Color(0.84f, 0.72f, 0.46f);
                    hillCol   = new Color(0.76f, 0.58f, 0.34f);
                    shoreCol  = new Color(0.90f, 0.80f, 0.56f);
                    rockCol   = new Color(0.56f, 0.38f, 0.25f);
                    peakCol   = new Color(0.46f, 0.32f, 0.24f);
                    break;
                case "ice":
                    valleyCol = new Color(0.86f, 0.91f, 0.96f);
                    hillCol   = new Color(0.72f, 0.80f, 0.88f);
                    shoreCol  = new Color(0.62f, 0.70f, 0.78f);
                    rockCol   = new Color(0.44f, 0.48f, 0.56f);
                    peakCol   = new Color(0.96f, 0.98f, 1.00f);
                    break;
                case "lava":
                    valleyCol = new Color(0.28f, 0.16f, 0.14f);
                    hillCol   = new Color(0.18f, 0.12f, 0.12f);
                    shoreCol  = new Color(0.46f, 0.18f, 0.10f);
                    rockCol   = new Color(0.14f, 0.12f, 0.13f);
                    peakCol   = new Color(0.26f, 0.14f, 0.12f);
                    break;
                default:
                    valleyCol = new Color(0.32f, 0.50f, 0.24f);
                    hillCol   = new Color(0.22f, 0.36f, 0.18f);
                    shoreCol  = new Color(0.64f, 0.55f, 0.36f);
                    rockCol   = new Color(0.44f, 0.42f, 0.40f);
                    peakCol   = new Color(0.68f, 0.68f, 0.66f);
                    break;
            }

            float nNoise = Mathf.PerlinNoise(x * 0.022f + 5.2f, z * 0.022f + 8.7f);
            float moisture = Mathf.PerlinNoise(x * 0.011f + 31.4f, z * 0.011f + 19.2f);
            Color col = Color.Lerp(valleyCol, hillCol, Smoothstep(2.0f, 10.5f, height + nNoise * 3.5f));

            float shoreBlend = 1f - Smoothstep(WaterLevel - 0.15f, WaterLevel + 2.2f, height);
            col = Color.Lerp(col, shoreCol, shoreBlend * 0.88f);
            col = Color.Lerp(col, col * new Color(0.84f, 1.04f, 0.86f), moisture * 0.30f * (1f - Smoothstep(6f, 16f, height)));
            float wetZone = 1f - Smoothstep(WaterLevel - 0.10f, WaterLevel + 1.05f, height);
            col = Color.Lerp(col, col * new Color(0.56f, 0.58f, 0.62f), wetZone * 0.72f);

            float slopeRock = 1f - Smoothstep(0.66f, 0.89f, normal.y);
            col = Color.Lerp(col, rockCol, Mathf.Clamp01(slopeRock * 1.18f));

            float peakBlend = Smoothstep(18f, 36f, height);
            col = Color.Lerp(col, peakCol, peakBlend * 0.58f);

            float vary = 0.92f + nNoise * 0.16f;
            col.r = Mathf.Clamp01(col.r * vary);
            col.g = Mathf.Clamp01(col.g * vary);
            col.b = Mathf.Clamp01(col.b * vary);
            col.a = 1f;
            return col;
        }

        /// <summary>
        /// LOD geçişlerinde dikiş/boşluk görünmesini önleyen alt etekli (skirt) chunk mesh üretir.
        /// </summary>
        public Mesh BuildChunkMesh(float minX, float minZ, float chunkSize, int gridRes, string biomeKey, float skirtDepth = 2.6f)
        {
            int res = Mathf.Clamp(gridRes, 4, 64);
            int stride = res + 1;
            int coreVerts = stride * stride;
            int edgeVerts = stride * 4;
            int totalVerts = coreVerts + edgeVerts;

            var verts = new Vector3[totalVerts];
            var norms = new Vector3[totalVerts];
            var tans = new Vector4[totalVerts];
            var uvs = new Vector2[totalVerts];
            var cols = new Color[totalVerts];
            var tris = new int[res * res * 6 + res * 4 * 6];

            float totalSpan = TotalHalfSize * 2f;
            int vi = 0;
            for (int iz = 0; iz <= res; iz++)
            {
                float lz = (float)iz / res;
                float wz = minZ + lz * chunkSize;
                float vz = (wz + TotalHalfSize) / totalSpan;
                for (int ix = 0; ix <= res; ix++)
                {
                    float lx = (float)ix / res;
                    float wx = minX + lx * chunkSize;
                    float vx = (wx + TotalHalfSize) / totalSpan;

                    float wy = GetHeightAt(wx, wz);
                    Vector3 n = GetNormalAt(wx, wz);
                    Vector3 tan = Vector3.Cross(n, Vector3.forward);
                    if (tan.sqrMagnitude < 0.0001f) tan = Vector3.right;
                    else tan.Normalize();

                    verts[vi] = new Vector3(wx - minX, wy, wz - minZ);
                    norms[vi] = n;
                    tans[vi] = new Vector4(tan.x, tan.y, tan.z, -1f);
                    uvs[vi] = new Vector2(vx, vz);
                    cols[vi] = EvaluateSurfaceColor(wx, wz, wy, n, biomeKey);
                    vi++;
                }
            }

            int ti = 0;
            for (int iz = 0; iz < res; iz++)
            {
                for (int ix = 0; ix < res; ix++)
                {
                    int i0 = iz * stride + ix;
                    int i1 = i0 + 1;
                    int i2 = i0 + stride;
                    int i3 = i2 + 1;
                    tris[ti++] = i0; tris[ti++] = i2; tris[ti++] = i1;
                    tris[ti++] = i1; tris[ti++] = i2; tris[ti++] = i3;
                }
            }

            // Alt etek (LOD0 <-> LOD1 sınır çatlaklarını kapatır)
            int sBase = coreVerts;
            // Alt (z=0), Üst (z=res), Sol (x=0), Sağ (x=res)
            AddSkirtEdge(verts, norms, tans, uvs, cols, tris, ref sBase, ref ti, stride, 0, 1, res, skirtDepth, true);
            AddSkirtEdge(verts, norms, tans, uvs, cols, tris, ref sBase, ref ti, stride, res * stride, 1, res, skirtDepth, false);
            AddSkirtEdge(verts, norms, tans, uvs, cols, tris, ref sBase, ref ti, stride, 0, stride, res, skirtDepth, false);
            AddSkirtEdge(verts, norms, tans, uvs, cols, tris, ref sBase, ref ti, stride, res, stride, res, skirtDepth, true);

            var mesh = new Mesh { name = "TerrainChunk_" + res };
            mesh.indexFormat = totalVerts > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.tangents = tans;
            mesh.uv = uvs;
            mesh.colors = cols;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void AddSkirtEdge(
            Vector3[] verts, Vector3[] norms, Vector4[] tans, Vector2[] uvs, Color[] cols, int[] tris,
            ref int sIdx, ref int ti, int stride, int startCoreIdx, int stepCore, int segments, float depth, bool flip)
        {
            int edgeStart = sIdx;
            for (int i = 0; i <= segments; i++)
            {
                int ci = startCoreIdx + i * stepCore;
                Vector3 v = verts[ci];
                verts[sIdx] = new Vector3(v.x, v.y - depth, v.z);
                norms[sIdx] = norms[ci];
                tans[sIdx] = tans[ci];
                uvs[sIdx] = uvs[ci];
                cols[sIdx] = cols[ci];
                sIdx++;
            }

            for (int i = 0; i < segments; i++)
            {
                int c0 = startCoreIdx + i * stepCore;
                int c1 = c0 + stepCore;
                int b0 = edgeStart + i;
                int b1 = b0 + 1;
                if (flip)
                {
                    tris[ti++] = c0; tris[ti++] = c1; tris[ti++] = b0;
                    tris[ti++] = c1; tris[ti++] = b1; tris[ti++] = b0;
                }
                else
                {
                    tris[ti++] = c0; tris[ti++] = b0; tris[ti++] = c1;
                    tris[ti++] = c1; tris[ti++] = b0; tris[ti++] = b1;
                }
            }
        }

        /// <summary>URP/Lit _BaseMap için yükseklik/eğim tabanlı makro biyom dokusu pişirir.</summary>
        public Texture2D BakeMacroAlbedoTexture(int texSize, string biomeKey)
        {
            int size = Mathf.Clamp(texSize, 128, 512);
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                name = "TerrainMacro_" + biomeKey,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color[size * size];

            for (int iz = 0; iz < size; iz++)
            {
                float vz = (float)iz / (size - 1);
                float wz = Mathf.Lerp(-TotalHalfSize, TotalHalfSize, vz);
                for (int ix = 0; ix < size; ix++)
                {
                    float vx = (float)ix / (size - 1);
                    float wx = Mathf.Lerp(-TotalHalfSize, TotalHalfSize, vx);
                    float wy = GetHeightAt(wx, wz);
                    Vector3 n = GetNormalAt(wx, wz);
                    pixels[iz * size + ix] = EvaluateSurfaceColor(wx, wz, wy, n, biomeKey);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(true, false);
            return tex;
        }

        /// <summary>Su derinliği ve kıyı köpüğü (shore foam) için dünya ölçekli renk haritası pişirir.</summary>
        public Texture2D BakeWaterDepthAndFoamTexture(int texSize, string biomeKey)
        {
            int size = Mathf.Clamp(texSize, 128, 512);
            Color shallow, deep, foam;
            switch (biomeKey)
            {
                case "desert":
                    shallow = new Color(0.28f, 0.56f, 0.50f);
                    deep = new Color(0.12f, 0.30f, 0.30f);
                    foam = new Color(0.86f, 0.88f, 0.82f);
                    break;
                case "ice":
                    shallow = new Color(0.58f, 0.82f, 0.94f);
                    deep = new Color(0.24f, 0.44f, 0.62f);
                    foam = new Color(0.95f, 0.98f, 1.0f);
                    break;
                case "lava":
                    shallow = new Color(1.0f, 0.48f, 0.12f);
                    deep = new Color(0.52f, 0.10f, 0.04f);
                    foam = new Color(1.0f, 0.82f, 0.34f);
                    break;
                default:
                    shallow = new Color(0.18f, 0.56f, 0.60f);
                    deep = new Color(0.06f, 0.22f, 0.30f);
                    foam = new Color(0.82f, 0.94f, 0.95f);
                    break;
            }

            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                name = "WaterDepthFoam_" + biomeKey,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color[size * size];

            for (int iz = 0; iz < size; iz++)
            {
                float vz = (float)iz / (size - 1);
                float wz = Mathf.Lerp(-TotalHalfSize, TotalHalfSize, vz);
                for (int ix = 0; ix < size; ix++)
                {
                    float vx = (float)ix / (size - 1);
                    float wx = Mathf.Lerp(-TotalHalfSize, TotalHalfSize, vx);
                    float depth = Mathf.Max(0f, WaterLevel - GetHeightAt(wx, wz));
                    float tDepth = Smoothstep(0f, 2.8f, depth);
                    Color c = Color.Lerp(shallow, deep, tDepth);

                    float nFoam = Mathf.PerlinNoise(wx * 0.16f + 7f, wz * 0.16f + 13f);
                    float foamBand = 1f - Smoothstep(0.05f, 0.88f, depth + (nFoam - 0.5f) * 0.42f);
                    c = Color.Lerp(c, foam, Mathf.Clamp01(foamBand * 0.78f));
                    c.a = 1f;
                    pixels[iz * size + ix] = c;
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(true, false);
            return tex;
        }

        private static float Fbm(float x, float z, int octaves)
        {
            float sum = 0f, amp = 0.5f, freq = 1f, norm = 0f;
            for (int i = 0; i < octaves; i++)
            {
                sum += amp * Mathf.PerlinNoise(x * freq, z * freq);
                norm += amp;
                amp *= 0.5f;
                freq *= 2.05f;
            }
            return sum / norm;
        }

        private static float Smoothstep(float e0, float e1, float x)
        {
            float t = Mathf.Clamp01((x - e0) / (e1 - e0));
            return t * t * (3f - 2f * t);
        }
    }
}
