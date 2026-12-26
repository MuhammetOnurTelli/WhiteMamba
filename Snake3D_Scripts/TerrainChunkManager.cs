using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Snake3D
{
    /// <summary>
    /// 1080x1080m araziyi 12x12 (144 adet, 90x90m) chunk'a böler.
    /// Mesafeye göre LOD0 (28x28) / LOD1 (10x10) / culling uygular ve her chunk'taki
    /// ağaç/ot/çalı/kaya prop'larını yalnızca oyuncu yaklaşınca birleştirilmiş mesh (batch) olarak üretir.
    /// </summary>
    public sealed class TerrainChunkManager
    {
        public const int GridCount = 12;
        private const int Lod0Res = 28;
        private const int Lod1Res = 10;
        private const float Lod0Dist = 215f;
        private const float PropViewDist = 270f;
        private const float CullDist = 490f;
        private const int MaxChunkBuildsPerFrame = 3;

        private struct PropEntry
        {
            public byte kind; // 0 = pine, 1 = leaf, 2 = boulder
            public Vector3 pos;
            public float scale;
            public float yaw;
            public int seed;
        }

        private sealed class Chunk
        {
            public int cx, cz;
            public float minX, minZ;
            public Vector3 center;
            public GameObject root;
            public MeshFilter mf;
            public MeshRenderer mr;
            public Mesh lod0Mesh;
            public Mesh lod1Mesh;
            public GameObject propsRoot;
            public bool propsBuilt;
            public int currentLod = -1; // -1 unloaded, 0 high, 1 low
            public readonly List<PropEntry> props = new List<PropEntry>(12);
        }

        private readonly Chunk[,] chunks = new Chunk[GridCount, GridCount];
        private readonly List<Mesh> allMeshes = new List<Mesh>();
        private readonly Transform parent;
        private readonly TerrainField field;
        private readonly SpatialGrid grid;
        private readonly float chunkSize;

        private Material terrainMat;
        private Material barkMat, pineMat, leafMat, grassMat, bushMat, rockMat;
        private Mesh trunkUnit, pineUnit, sphereUnit, grassUnit, rockUnitA, rockUnitB;

        private Vector3 lastFocus = new Vector3(99999f, 0f, 99999f);
        private bool initialBuildDone;

        public TerrainChunkManager(
            Transform parentTransform,
            TerrainField terrainField,
            SpatialGrid spatialGrid,
            Material initialTerrainMat,
            Material bark,
            Material pine,
            Material leaf,
            Material grass,
            Material bush,
            Material rock)
        {
            parent = parentTransform;
            field = terrainField;
            grid = spatialGrid;
            terrainMat = initialTerrainMat;
            barkMat = bark;
            pineMat = pine;
            leafMat = leaf;
            grassMat = grass;
            bushMat = bush;
            rockMat = rock;
            chunkSize = (field.TotalHalfSize * 2f) / GridCount;

            BuildUnitPropMeshes();
            InitChunksAndScatter();
        }

        private void BuildUnitPropMeshes()
        {
            trunkUnit = CreateCylinderMesh(7);
            pineUnit = CreateConeMesh(7);
            sphereUnit = VisualFactory.CreateIcosphereMesh("ChunkLeafSphere", 0.5f, 1, 0.06f, 0f, 3);
            grassUnit = CreateGrassTuftMesh();
            rockUnitA = VisualFactory.CreateIcosphereMesh("ChunkBoulderA", 0.52f, 2, 0.14f, 0f, 11);
            rockUnitB = VisualFactory.CreateIcosphereMesh("ChunkBoulderB", 0.50f, 2, 0.16f, 0f, 29);
            allMeshes.AddRange(new[] { trunkUnit, pineUnit, sphereUnit, grassUnit, rockUnitA, rockUnitB });
        }

        private void InitChunksAndScatter()
        {
            float startMin = -field.TotalHalfSize;
            for (int cz = 0; cz < GridCount; cz++)
            {
                for (int cx = 0; cx < GridCount; cx++)
                {
                    float minX = startMin + cx * chunkSize;
                    float minZ = startMin + cz * chunkSize;
                    var go = new GameObject("Chunk_" + cx + "_" + cz);
                    go.transform.SetParent(parent, false);
                    go.transform.localPosition = new Vector3(minX, 0f, minZ);
                    var mf = go.AddComponent<MeshFilter>();
                    var mr = go.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = terrainMat;
                    mr.shadowCastingMode = ShadowCastingMode.On;
                    mr.receiveShadows = true;
                    go.SetActive(false);

                    chunks[cx, cz] = new Chunk
                    {
                        cx = cx,
                        cz = cz,
                        minX = minX,
                        minZ = minZ,
                        center = new Vector3(minX + chunkSize * 0.5f, 0f, minZ + chunkSize * 0.5f),
                        root = go,
                        mf = mf,
                        mr = mr
                    };
                }
            }

            // Tüm oynanabilir harita engellerini kare 0'da SpatialGrid'e kaydet (uzakta da IsBlocked doğru çalışsın).
            var rng = new System.Random(202612);
            float limit = field.PlayableHalfSize - 22f;

            // ~540 ağaç
            int trees = 0;
            for (int attempt = 0; attempt < 3600 && trees < 540; attempt++)
            {
                float x = Mathf.Lerp(-limit, limit, (float)rng.NextDouble());
                float z = Mathf.Lerp(-limit, limit, (float)rng.NextDouble());
                float y = field.GetHeightAt(x, z);
                if (y < TerrainField.WaterLevel + 0.9f) continue;
                Vector3 n = field.GetNormalAt(x, z);
                if (n.y < 0.78f) continue;
                Vector3 pXZ = new Vector3(x, 0f, z);
                if (pXZ.magnitude < 26f) continue;
                if (grid.IsBlocked(pXZ, 8.5f)) continue;

                ZoneType zone = WorldZones.GetZoneAt(pXZ, field.PlayableHalfSize);
                bool preferTree = zone == ZoneType.ForestClearing || (y > 2.4f && rng.NextDouble() < 0.55);
                if (!preferTree && rng.NextDouble() < 0.72) continue;

                float sc = 0.90f + (float)rng.NextDouble() * 1.1f;
                bool isPine = zone == ZoneType.RockyRidge || y > 4.2f || rng.NextDouble() < 0.58;
                AddPropToChunk(x, y, z, isPine ? (byte)0 : (byte)1, sc, (float)rng.NextDouble() * 360f, attempt);
                grid.Add(pXZ, 0.85f * sc);
                trees++;
            }

            // ~200 kaya oluşumu
            int boulders = 0;
            for (int attempt = 0; attempt < 1800 && boulders < 200; attempt++)
            {
                float x = Mathf.Lerp(-limit, limit, (float)rng.NextDouble());
                float z = Mathf.Lerp(-limit, limit, (float)rng.NextDouble());
                float y = field.GetHeightAt(x, z);
                if (y < TerrainField.WaterLevel + 0.25f) continue;
                Vector3 n = field.GetNormalAt(x, z);
                Vector3 pXZ = new Vector3(x, 0f, z);
                if (pXZ.magnitude < 24f) continue;
                ZoneType zone = WorldZones.GetZoneAt(pXZ, field.PlayableHalfSize);
                if (zone != ZoneType.RockyRidge && n.y >= 0.86f && rng.NextDouble() > 0.24) continue;
                if (grid.IsBlocked(pXZ, 10.5f)) continue;

                float r = 2.0f + (float)rng.NextDouble() * 2.8f;
                AddPropToChunk(x, y, z, 2, r, (float)rng.NextDouble() * 360f, 9000 + attempt);
                grid.Add(pXZ, r * 0.92f);
                boulders++;
            }
        }

        private void AddPropToChunk(float wx, float wy, float wz, byte kind, float scale, float yaw, int seed)
        {
            int cx = Mathf.Clamp(Mathf.FloorToInt((wx + field.TotalHalfSize) / chunkSize), 0, GridCount - 1);
            int cz = Mathf.Clamp(Mathf.FloorToInt((wz + field.TotalHalfSize) / chunkSize), 0, GridCount - 1);
            chunks[cx, cz].props.Add(new PropEntry
            {
                kind = kind,
                pos = new Vector3(wx - chunks[cx, cz].minX, wy, wz - chunks[cx, cz].minZ),
                scale = scale,
                yaw = yaw,
                seed = seed
            });
        }

        public void SetTerrainMaterial(Material mat)
        {
            terrainMat = mat;
            for (int cz = 0; cz < GridCount; cz++)
                for (int cx = 0; cx < GridCount; cx++)
                    if (chunks[cx, cz].mr != null) chunks[cx, cz].mr.sharedMaterial = mat;
        }

        /// <summary>Başlangıç çevresindeki chunk'ları senkron üretir (ilk karede boşluk olmaz).</summary>
        public void WarmStart(Vector3 focusPos)
        {
            initialBuildDone = false;
            Tick(focusPos);
            initialBuildDone = true;
        }

        public void Tick(Vector3 focusPos)
        {
            if (initialBuildDone && (focusPos - lastFocus).sqrMagnitude < 4f) return;
            lastFocus = focusPos;

            int builtThisFrame = 0;
            bool allowUnlimited = !initialBuildDone;

            for (int cz = 0; cz < GridCount; cz++)
            {
                for (int cx = 0; cx < GridCount; cx++)
                {
                    Chunk ch = chunks[cx, cz];
                    float dx = focusPos.x - ch.center.x;
                    float dz = focusPos.z - ch.center.z;
                    float dist = Mathf.Sqrt(dx * dx + dz * dz) - chunkSize * 0.6f;

                    if (dist > CullDist)
                    {
                        if (ch.root.activeSelf) ch.root.SetActive(false);
                        continue;
                    }

                    int desiredLod = dist <= Lod0Dist ? 0 : 1;
                    bool showProps = dist <= PropViewDist;

                    if (ch.currentLod != desiredLod)
                    {
                        if (desiredLod == 0 && ch.lod0Mesh == null)
                        {
                            if (!allowUnlimited && builtThisFrame >= MaxChunkBuildsPerFrame) continue;
                            ch.lod0Mesh = field.BuildChunkMesh(ch.minX, ch.minZ, chunkSize, Lod0Res, "forest", 2.8f);
                            allMeshes.Add(ch.lod0Mesh);
                            builtThisFrame++;
                        }
                        else if (desiredLod == 1 && ch.lod1Mesh == null)
                        {
                            if (!allowUnlimited && builtThisFrame >= MaxChunkBuildsPerFrame) continue;
                            ch.lod1Mesh = field.BuildChunkMesh(ch.minX, ch.minZ, chunkSize, Lod1Res, "forest", 3.4f);
                            allMeshes.Add(ch.lod1Mesh);
                            builtThisFrame++;
                        }

                        ch.mf.sharedMesh = desiredLod == 0 ? ch.lod0Mesh : ch.lod1Mesh;
                        ch.currentLod = desiredLod;
                    }

                    if (!ch.root.activeSelf) ch.root.SetActive(true);

                    if (showProps && !ch.propsBuilt)
                    {
                        if (!allowUnlimited && builtThisFrame >= MaxChunkBuildsPerFrame) continue;
                        BuildChunkProps(ch);
                        builtThisFrame++;
                    }
                    if (ch.propsRoot != null && ch.propsRoot.activeSelf != showProps)
                        ch.propsRoot.SetActive(showProps);
                }
            }
        }

        private void BuildChunkProps(Chunk ch)
        {
            ch.propsBuilt = true;
            var root = new GameObject("Props");
            root.transform.SetParent(ch.root.transform, false);
            ch.propsRoot = root;

            var trunkComb = new List<CombineInstance>(16);
            var pineComb = new List<CombineInstance>(36);
            var leafComb = new List<CombineInstance>(36);
            var rockComb = new List<CombineInstance>(8);
            var grassComb = new List<CombineInstance>(24);
            var bushComb = new List<CombineInstance>(12);

            for (int i = 0; i < ch.props.Count; i++)
            {
                PropEntry p = ch.props[i];
                if (p.kind == 0) // Çam
                {
                    float s = p.scale;
                    float th = 5.4f * s;
                    trunkComb.Add(CI(trunkUnit, p.pos + new Vector3(0f, th * 0.5f - 0.35f, 0f), Quaternion.Euler(0f, p.yaw, 0f), new Vector3(0.66f * s, th, 0.66f * s)));
                    pineComb.Add(CI(pineUnit, p.pos + new Vector3(0f, th * 0.58f, 0f), Quaternion.Euler(0f, p.yaw, 0f), new Vector3(3.8f * s, 4.4f * s, 3.8f * s)));
                    pineComb.Add(CI(pineUnit, p.pos + new Vector3(0f, th * 0.90f, 0f), Quaternion.Euler(0f, p.yaw + 25f, 0f), new Vector3(2.9f * s, 3.7f * s, 2.9f * s)));
                    pineComb.Add(CI(pineUnit, p.pos + new Vector3(0f, th * 1.18f, 0f), Quaternion.Euler(0f, p.yaw - 15f, 0f), new Vector3(1.9f * s, 2.9f * s, 1.9f * s)));
                }
                else if (p.kind == 1) // Yapraklı ağaç
                {
                    float s = p.scale;
                    float th = 4.4f * s;
                    trunkComb.Add(CI(trunkUnit, p.pos + new Vector3(0f, th * 0.5f - 0.35f, 0f), Quaternion.Euler(0f, p.yaw, 0f), new Vector3(0.72f * s, th, 0.72f * s)));
                    leafComb.Add(CI(sphereUnit, p.pos + new Vector3(0f, th + 0.5f * s, 0f), Quaternion.Euler(0f, p.yaw, 0f), new Vector3(4.0f * s, 2.9f * s, 4.0f * s)));
                    leafComb.Add(CI(sphereUnit, p.pos + new Vector3(1.0f * s, th + 1.5f * s, -0.6f * s), Quaternion.Euler(0f, p.yaw + 40f, 0f), new Vector3(2.8f * s, 2.2f * s, 2.8f * s)));
                    leafComb.Add(CI(sphereUnit, p.pos + new Vector3(-0.8f * s, th + 1.6f * s, 0.7f * s), Quaternion.Euler(0f, p.yaw - 35f, 0f), new Vector3(2.4f * s, 2.0f * s, 2.4f * s)));
                }
                else // Kaya
                {
                    Mesh rm = (p.seed % 2 == 0) ? rockUnitA : rockUnitB;
                    float d = p.scale * 2.15f;
                    rockComb.Add(CI(rm, p.pos + new Vector3(0f, d * 0.16f, 0f), Quaternion.Euler(0f, p.yaw, 0f), new Vector3(d * 1.08f, d * 0.74f, d * 0.96f)));
                }
            }

            // Çayır/vadi ot demetleri ve çalılar (yalnızca oynanabilir iç chunk'larda)
            if (Mathf.Abs(ch.center.x) < field.PlayableHalfSize && Mathf.Abs(ch.center.z) < field.PlayableHalfSize)
            {
                var rng = new System.Random(ch.cx * 7919 + ch.cz * 104729 + 13);
                for (int i = 0; i < 18; i++)
                {
                    float lx = (float)rng.NextDouble() * chunkSize;
                    float lz = (float)rng.NextDouble() * chunkSize;
                    float wx = ch.minX + lx;
                    float wz = ch.minZ + lz;
                    float wy = field.GetHeightAt(wx, wz);
                    if (wy < TerrainField.WaterLevel + 0.18f || wy > 9.5f) continue;
                    Vector3 n = field.GetNormalAt(wx, wz);
                    if (n.y < 0.85f) continue;
                    float sc = 0.8f + (float)rng.NextDouble() * 1.1f;
                    Quaternion rot = Quaternion.FromToRotation(Vector3.up, n) * Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                    grassComb.Add(CI(grassUnit, new Vector3(lx, wy - 0.05f, lz), rot, new Vector3(sc, sc * 1.1f, sc)));
                }
                for (int i = 0; i < 6; i++)
                {
                    float lx = (float)rng.NextDouble() * chunkSize;
                    float lz = (float)rng.NextDouble() * chunkSize;
                    float wx = ch.minX + lx;
                    float wz = ch.minZ + lz;
                    float wy = field.GetHeightAt(wx, wz);
                    if (wy < TerrainField.WaterLevel + 0.35f || wy > 10.5f) continue;
                    if (field.GetNormalAt(wx, wz).y < 0.82f) continue;
                    float sc = 0.9f + (float)rng.NextDouble() * 1.1f;
                    bushComb.Add(CI(sphereUnit, new Vector3(lx, wy + 0.35f * sc, lz), Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f), new Vector3(1.8f * sc, 1.1f * sc, 1.6f * sc)));
                }
            }

            CombineInto(root.transform, "Trunks", trunkComb, barkMat, true);
            CombineInto(root.transform, "Pines", pineComb, pineMat, true);
            CombineInto(root.transform, "Leaves", leafComb, leafMat, true);
            CombineInto(root.transform, "Rocks", rockComb, rockMat, true);
            CombineInto(root.transform, "Grass", grassComb, grassMat, false);
            CombineInto(root.transform, "Bushes", bushComb, bushMat, true);
        }

        private void CombineInto(Transform root, string name, List<CombineInstance> list, Material mat, bool castShadows)
        {
            if (list.Count == 0) return;
            var mesh = new Mesh { name = name + "_Batch" };
            mesh.indexFormat = IndexFormat.UInt32;
            mesh.CombineMeshes(list.ToArray(), true, true);
            mesh.RecalculateBounds();
            allMeshes.Add(mesh);

            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            mr.receiveShadows = true;
        }

        private static CombineInstance CI(Mesh m, Vector3 pos, Quaternion rot, Vector3 scale)
        {
            return new CombineInstance { mesh = m, transform = Matrix4x4.TRS(pos, rot, scale) };
        }

        /// <summary>Sıfır Collider'lı saf matematiksel silindir mesh.</summary>
        private static Mesh CreateCylinderMesh(int sides)
        {
            var verts = new Vector3[sides * 2 + 2];
            var norms = new Vector3[verts.Length];
            var tris = new int[sides * 12];
            int botC = sides * 2;
            int topC = sides * 2 + 1;
            verts[botC] = new Vector3(0f, -0.5f, 0f); norms[botC] = Vector3.down;
            verts[topC] = new Vector3(0f, 0.5f, 0f); norms[topC] = Vector3.up;

            for (int i = 0; i < sides; i++)
            {
                float a = ((float)i / sides) * Mathf.PI * 2f;
                float c = Mathf.Cos(a), s = Mathf.Sin(a);
                verts[i] = new Vector3(c * 0.5f, -0.5f, s * 0.5f);
                verts[i + sides] = new Vector3(c * 0.5f, 0.5f, s * 0.5f);
                Vector3 n = new Vector3(c, 0f, s);
                norms[i] = n; norms[i + sides] = n;
            }
            int ti = 0;
            for (int i = 0; i < sides; i++)
            {
                int nxt = (i + 1) % sides;
                tris[ti++] = i; tris[ti++] = i + sides; tris[ti++] = nxt;
                tris[ti++] = nxt; tris[ti++] = i + sides; tris[ti++] = nxt + sides;
                tris[ti++] = botC; tris[ti++] = i; tris[ti++] = nxt;
                tris[ti++] = topC; tris[ti++] = nxt + sides; tris[ti++] = i + sides;
            }
            var m = new Mesh { name = "PureCylinder_" + sides };
            m.vertices = verts; m.normals = norms; m.triangles = tris;
            m.RecalculateBounds();
            return m;
        }

        private static Mesh CreateConeMesh(int sides)
        {
            var verts = new Vector3[sides + 2];
            var tris = new int[sides * 6];
            verts[0] = new Vector3(0f, 1f, 0f);
            verts[sides + 1] = Vector3.zero;
            for (int i = 0; i < sides; i++)
            {
                float a = ((float)i / sides) * Mathf.PI * 2f;
                verts[i + 1] = new Vector3(Mathf.Cos(a) * 0.5f, 0f, Mathf.Sin(a) * 0.5f);
            }
            int ti = 0;
            for (int i = 0; i < sides; i++)
            {
                int cur = i + 1;
                int nxt = (i + 1) % sides + 1;
                tris[ti++] = 0; tris[ti++] = nxt; tris[ti++] = cur;
                tris[ti++] = sides + 1; tris[ti++] = cur; tris[ti++] = nxt;
            }
            var m = new Mesh { name = "UnitCone" };
            m.vertices = verts; m.triangles = tris; m.RecalculateNormals();
            return m;
        }

        private static Mesh CreateGrassTuftMesh()
        {
            var verts = new List<Vector3>(18);
            var tris = new List<int>(18);
            for (int i = 0; i < 3; i++)
            {
                float ang = i * 60f * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                Vector3 side = new Vector3(-dir.z, 0f, dir.x) * 0.16f;
                float h = 0.85f + (i % 2) * 0.28f;
                int b = verts.Count;
                verts.Add(dir * 0.14f - side);
                verts.Add(dir * 0.14f + side);
                verts.Add(dir * 0.34f + Vector3.up * h);
                tris.Add(b); tris.Add(b + 2); tris.Add(b + 1);
                tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
            }
            var m = new Mesh { name = "GrassTuft" };
            m.SetVertices(verts); m.SetTriangles(tris, 0); m.RecalculateNormals();
            return m;
        }

        public void Dispose()
        {
            for (int i = 0; i < allMeshes.Count; i++)
                if (allMeshes[i] != null) Object.Destroy(allMeshes[i]);
            allMeshes.Clear();
        }
    }
}
