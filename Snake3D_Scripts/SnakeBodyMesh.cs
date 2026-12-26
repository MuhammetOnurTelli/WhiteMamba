using UnityEngine;
using UnityEngine.Rendering;

namespace Snake3D
{
    /// <summary>
    /// Sıfır-GC, kesintisiz ve organik tüp yılan gövde mesh'i.
    /// Karın kısmı yere düz basar, sırtı kaslıdır, düzgün normal + tangent + yay-uzunluğu UV üretir.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class SnakeBodyMesh : MonoBehaviour
    {
        private const int RadialSegments = 16;
        private const int VertsPerRing = RadialSegments + 1;
        private const float RingSpacing = 0.24f;
        private const float UvTileMeters = 2.15f;

        private Mesh mesh;
        private Vector3[] vertices;
        private Vector3[] normals;
        private Vector4[] tangents;
        private Vector2[] uvs;
        private int[] triangles;
        private Vector3[] spineBuffer;
        private float[] radiusBuffer;
        private float[] arcBuffer;
        private float[] cosTable;
        private float[] sinTable;
        private float[] bellyFlattenTable;
        private int maxRings;

        public void Init(Material skinMat, float maxBodyLength)
        {
            maxRings = Mathf.Clamp(Mathf.CeilToInt(maxBodyLength / RingSpacing) + 12, 32, 360);

            int maxVerts = maxRings * VertsPerRing + 1; // +1 kuyruk ucu kapağı
            int maxTris = (maxRings - 1) * RadialSegments * 6 + RadialSegments * 3;

            vertices = new Vector3[maxVerts];
            normals = new Vector3[maxVerts];
            tangents = new Vector4[maxVerts];
            uvs = new Vector2[maxVerts];
            triangles = new int[maxTris];
            spineBuffer = new Vector3[maxRings];
            radiusBuffer = new float[maxRings];
            arcBuffer = new float[maxRings];

            cosTable = new float[VertsPerRing];
            sinTable = new float[VertsPerRing];
            bellyFlattenTable = new float[VertsPerRing];
            for (int j = 0; j <= RadialSegments; j++)
            {
                float angle = ((float)j / RadialSegments) * Mathf.PI * 2f;
                cosTable[j] = Mathf.Cos(angle);
                sinTable[j] = Mathf.Sin(angle);
                // Alt yarıda (sin < 0) hafif düzleşmiş sürüngen karnı
                bellyFlattenTable[j] = sinTable[j] < 0f ? 0.68f : 1.0f;
            }

            mesh = new Mesh { name = "SnakeBodyProcedural" };
            mesh.MarkDynamic();
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 80f);

            var mf = GetComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = GetComponent<MeshRenderer>();
            mr.sharedMaterial = skinMat;
            mr.shadowCastingMode = ShadowCastingMode.On;
            mr.receiveShadows = true;
        }

        /// <summary>
        /// Halka tampon yolundan kesintisiz gövdeyi günceller.
        /// headPos: kafa merkezi, headForward: kafa yönü.
        /// </summary>
        public void Rebuild(
            Vector3 headPos,
            Vector3 headForward,
            Vector3[] path,
            int newest,
            float bodyLength,
            float baseRadius,
            float clock,
            float[] eatWaves,
            ArenaBuilder arena,
            float gaitFreqScale = 1f,
            float[] waveStrengths = null)
        {
            if (mesh == null || path == null || path.Length == 0) return;

            // Boyun kafa kafatasının içine yumuşakça gömülür.
            Vector3 neckAnchor = headPos - headForward * (baseRadius * 0.65f);
            float totalLen = Mathf.Max(1.0f, bodyLength);
            int ringCount = Mathf.Clamp(Mathf.CeilToInt(totalLen / RingSpacing) + 1, 6, maxRings);

            int pathLen = path.Length;
            Vector3 from = headPos;
            int read = 0;
            float walked = 0f;

            // 1. Halka merkezlerini sabit yay uzunluğu ile örnekle ve arazi yüksekliğine oturt
            for (int i = 0; i < ringCount; i++)
            {
                float t = (float)i / (ringCount - 1);
                float targetDist = t * totalLen + (baseRadius * 0.65f);
                arcBuffer[i] = t * totalLen;

                Vector3 pos;
                if (i == 0)
                {
                    pos = neckAnchor;
                }
                else
                {
                    pos = from;
                    while (read < pathLen)
                    {
                        Vector3 to = path[(newest - read + pathLen) % pathLen];
                        float segLen = Vector3.Distance(from, to);
                        if (walked + segLen >= targetDist && segLen > 0.0001f)
                        {
                            pos = Vector3.Lerp(from, to, (targetDist - walked) / segLen);
                            break;
                        }
                        walked += segLen;
                        from = to;
                        pos = to;
                        read++;
                    }
                }

                // Her gövde halkası GetHeightAt ile arazi eğimine tam oturur; derin göl/nehirde su yüzeyinde yüzer.
                float slitherLift = Mathf.Sin(clock * 6f - arcBuffer[i] * 2.1f) * 0.015f;
                float breathe = 1f + Mathf.Sin(clock * 2.6f - t * 2.0f) * 0.032f;
                float radius = ComputeRadius(t, arcBuffer[i], baseRadius, clock, eatWaves, waveStrengths) * breathe;
                float groundY = arena != null ? arena.GetHeightAt(pos.x, pos.z) : 0f;
                float surfY = arena != null ? Mathf.Max(groundY, arena.WaterLevel - 0.10f) : groundY;
                pos.y = surfY + radius * 0.66f + slitherLift;

                spineBuffer[i] = pos;
                radiusBuffer[i] = radius;
            }

            // 2. Arazi normaliyle hizalanmış paralel çerçeve + doğal yanal sürünme dalgası (slither undulation)
            Vector3 prevForward = headForward.normalized;
            int vIdx = 0;
            for (int i = 0; i < ringCount; i++)
            {
                Vector3 center = spineBuffer[i];
                Vector3 fwd;
                if (i == 0)
                    fwd = (center - spineBuffer[1]).sqrMagnitude > 0.00001f ? (center - spineBuffer[1]).normalized : prevForward;
                else if (i == ringCount - 1)
                    fwd = (spineBuffer[i - 1] - center).sqrMagnitude > 0.00001f ? (spineBuffer[i - 1] - center).normalized : prevForward;
                else
                    fwd = (spineBuffer[i - 1] - spineBuffer[i + 1]).sqrMagnitude > 0.00001f ? (spineBuffer[i - 1] - spineBuffer[i + 1]).normalized : prevForward;

                prevForward = fwd;
                bool inWater = arena != null && arena.GetHeightAt(center.x, center.z) < arena.WaterLevel;
                Vector3 surfaceUp = inWater
                    ? Vector3.up
                    : (arena != null ? arena.GetNormalAt(center.x, center.z) : Vector3.up);
                Vector3 right = Vector3.Cross(surfaceUp, fwd);
                if (right.sqrMagnitude < 0.0001f) right = Vector3.right;
                else right.Normalize();
                Vector3 up = Vector3.Cross(fwd, right).normalized;

                // Boyunda 0 olan, gövde ve kuyrukta eğime duyarlı concertina/serpentine S-kıvrımı
                float tNorm = (float)i / (ringCount - 1);
                float slitherEnv = Mathf.Clamp01(tNorm * 3.2f) * (1f - tNorm * 0.35f);
                float slopeSteep = Mathf.Clamp01(1f - surfaceUp.y);
                float freq = (inWater ? 5.6f : (7.2f + slopeSteep * 4.5f)) * Mathf.Max(0.6f, gaitFreqScale);
                float waveSpatial = inWater ? 1.25f : (1.45f + slopeSteep * 0.85f);
                float amp = inWater ? 0.24f : Mathf.Lerp(0.13f, 0.20f, slopeSteep);
                float slitherLat = Mathf.Sin(clock * freq - arcBuffer[i] * waveSpatial) * amp * slitherEnv;
                center += right * slitherLat;

                float r = radiusBuffer[i];
                // Negatif v: pulların sivri uçları kafadan kuyruğa doğru baksın.
                float vCoord = -arcBuffer[i] / UvTileMeters;

                for (int j = 0; j <= RadialSegments; j++)
                {
                    float c = cosTable[j];
                    float s = sinTable[j];
                    // Hafif yatay kas genişliği (yılan kesiti tam yuvarlak değil, hafif oval-düz karınlı)
                    float rx = r * 1.08f;
                    float ry = r * 0.94f * bellyFlattenTable[j];

                    Vector3 offset = right * (c * rx) + up * (s * ry);
                    Vector3 n = (right * c + up * (s / bellyFlattenTable[j])).normalized;
                    Vector3 tan = Vector3.Cross(fwd, n).normalized;

                    vertices[vIdx] = center + offset;
                    normals[vIdx] = n;
                    tangents[vIdx] = new Vector4(tan.x, tan.y, tan.z, -1f);
                    uvs[vIdx] = new Vector2((float)j / RadialSegments, vCoord);
                    vIdx++;
                }
            }

            // Kuyruk ucu kapatma köşesi
            Vector3 tailTipDir = (spineBuffer[ringCount - 1] - spineBuffer[ringCount - 2]);
            tailTipDir = tailTipDir.sqrMagnitude > 0.00001f ? tailTipDir.normalized : -prevForward;
            int tipIndex = vIdx;
            vertices[tipIndex] = spineBuffer[ringCount - 1] + tailTipDir * (radiusBuffer[ringCount - 1] * 1.4f);
            normals[tipIndex] = tailTipDir;
            tangents[tipIndex] = new Vector4(1f, 0f, 0f, -1f);
            uvs[tipIndex] = new Vector2(0.5f, -(totalLen + 0.1f) / UvTileMeters);
            vIdx++;

            // 3. Üçgen indisleri (dışa bakan doğru winding sırası)
            int ti = 0;
            for (int i = 0; i < ringCount - 1; i++)
            {
                int rowA = i * VertsPerRing;
                int rowB = (i + 1) * VertsPerRing;
                for (int j = 0; j < RadialSegments; j++)
                {
                    int a = rowA + j;
                    int b = rowA + j + 1;
                    int c = rowB + j;
                    int d = rowB + j + 1;

                    // Saat yönünde dışa bakan üçgenler (Unity sol-el koordinat sistemi)
                    triangles[ti++] = a;
                    triangles[ti++] = c;
                    triangles[ti++] = b;

                    triangles[ti++] = b;
                    triangles[ti++] = c;
                    triangles[ti++] = d;
                }
            }

            int lastRow = (ringCount - 1) * VertsPerRing;
            for (int j = 0; j < RadialSegments; j++)
            {
                triangles[ti++] = lastRow + j;
                triangles[ti++] = tipIndex;
                triangles[ti++] = lastRow + j + 1;
            }

            mesh.Clear(false);
            mesh.SetVertices(vertices, 0, vIdx);
            mesh.SetNormals(normals, 0, vIdx);
            mesh.SetTangents(tangents, 0, vIdx);
            mesh.SetUVs(0, uvs, 0, vIdx);
            mesh.SetTriangles(triangles, 0, ti, 0, false);
            mesh.bounds = new Bounds(headPos, Vector3.one * (totalLen * 2.2f + 10f));
        }

        private static float ComputeRadius(float t, float arcDist, float baseRadius, float clock, float[] eatWaves, float[] waveStrengths = null)
        {
            // Gerçekçi anatomik incelme: ince boyun (0.76x), kaslı orta gövde (1.12x), uzun kırbaç kuyruk (0.045x)
            float neckPinch = Mathf.Lerp(0.76f, 1.0f, Mathf.Clamp01(t / 0.11f));
            float bellyBulk = 1f + Mathf.Sin(Mathf.Clamp01(t / 0.72f) * Mathf.PI) * 0.12f;
            float tailT = Mathf.Clamp01((t - 0.62f) / 0.38f);
            float tailTaper = Mathf.Lerp(1.0f, 0.78f, Mathf.Clamp01(t / 0.62f)) * Mathf.Lerp(1.0f, 0.058f, tailT * tailT);
            float r = baseRadius * neckPinch * bellyBulk * tailTaper;

            // Yutulan avın boyun ve gövdeden yavaşça ilerleyen gerçekçi sindirim şişkinliği (bolus)
            if (eatWaves != null)
            {
                float waveBoost = 0f;
                for (int w = 0; w < eatWaves.Length; w++)
                {
                    float dist = arcDist - (clock - eatWaves[w]) * 8.2f;
                    if (Mathf.Abs(dist) < 3.0f)
                    {
                        float strength = (waveStrengths != null && w < waveStrengths.Length) ? waveStrengths[w] : 0.46f;
                        waveBoost = Mathf.Max(waveBoost, strength * Mathf.Exp(-dist * dist * 0.58f));
                    }
                }
                r *= 1f + waveBoost;
            }
            return Mathf.Max(0.022f, r);
        }

        private void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
        }
    }
}
