using System.Collections.Generic;
using UnityEngine;

namespace Snake3D
{
    /// <summary>
    /// Geniş haritada (120x120m) statik engeller (kayalar, ağaç gövdeleri, anıt kaideleri)
    /// için sıfır-GC, O(1) ortalama maliyetli XZ uzamsal karma (spatial hash) ızgarası.
    /// </summary>
    public sealed class SpatialGrid
    {
        public struct Obstacle
        {
            public Vector3 position;
            public float radius;
        }

        private readonly float cellSize;
        private readonly float invCellSize;
        private readonly List<Obstacle> obstacles = new List<Obstacle>(128);
        private readonly Dictionary<long, List<int>> cells = new Dictionary<long, List<int>>(256);

        public IReadOnlyList<Obstacle> Obstacles { get { return obstacles; } }

        public SpatialGrid(float cellSize = 6f)
        {
            this.cellSize = Mathf.Max(1f, cellSize);
            invCellSize = 1f / this.cellSize;
        }

        public void Clear()
        {
            obstacles.Clear();
            foreach (var kv in cells) kv.Value.Clear();
        }

        public void Add(Vector3 position, float radius)
        {
            int id = obstacles.Count;
            obstacles.Add(new Obstacle { position = position, radius = radius });

            int minX = CellCoord(position.x - radius);
            int maxX = CellCoord(position.x + radius);
            int minZ = CellCoord(position.z - radius);
            int maxZ = CellCoord(position.z + radius);

            for (int cz = minZ; cz <= maxZ; cz++)
            {
                for (int cx = minX; cx <= maxX; cx++)
                {
                    long key = Pack(cx, cz);
                    List<int> bucket;
                    if (!cells.TryGetValue(key, out bucket))
                    {
                        bucket = new List<int>(4);
                        cells[key] = bucket;
                    }
                    bucket.Add(id);
                }
            }
        }

        /// <summary>Verilen daire herhangi bir statik engele değiyor mu? (Tahsisatsız sorgu.)</summary>
        public bool IsBlocked(Vector3 p, float radius)
        {
            int minX = CellCoord(p.x - radius);
            int maxX = CellCoord(p.x + radius);
            int minZ = CellCoord(p.z - radius);
            int maxZ = CellCoord(p.z + radius);

            for (int cz = minZ; cz <= maxZ; cz++)
            {
                for (int cx = minX; cx <= maxX; cx++)
                {
                    List<int> bucket;
                    if (!cells.TryGetValue(Pack(cx, cz), out bucket)) continue;
                    for (int i = 0; i < bucket.Count; i++)
                    {
                        Obstacle o = obstacles[bucket[i]];
                        float dx = p.x - o.position.x;
                        float dz = p.z - o.position.z;
                        float r = radius + o.radius;
                        if (dx * dx + dz * dz < r * r) return true;
                    }
                }
            }
            return false;
        }

        /// <summary>En yakın engelin itme vektörünü döndürür (av AI kaçınma yönlendirmesi için).</summary>
        public Vector3 GetAvoidanceVector(Vector3 p, float checkRadius)
        {
            Vector3 push = Vector3.zero;
            int minX = CellCoord(p.x - checkRadius);
            int maxX = CellCoord(p.x + checkRadius);
            int minZ = CellCoord(p.z - checkRadius);
            int maxZ = CellCoord(p.z + checkRadius);

            for (int cz = minZ; cz <= maxZ; cz++)
            {
                for (int cx = minX; cx <= maxX; cx++)
                {
                    List<int> bucket;
                    if (!cells.TryGetValue(Pack(cx, cz), out bucket)) continue;
                    for (int i = 0; i < bucket.Count; i++)
                    {
                        Obstacle o = obstacles[bucket[i]];
                        float dx = p.x - o.position.x;
                        float dz = p.z - o.position.z;
                        float minDist = checkRadius + o.radius;
                        float sq = dx * dx + dz * dz;
                        if (sq > 0.0001f && sq < minDist * minDist)
                        {
                            float d = Mathf.Sqrt(sq);
                            float w = (minDist - d) / minDist;
                            push.x += (dx / d) * w;
                            push.z += (dz / d) * w;
                        }
                    }
                }
            }
            return push;
        }

        private int CellCoord(float v) { return Mathf.FloorToInt(v * invCellSize); }

        private static long Pack(int x, int z)
        {
            return ((long)x << 32) | (uint)z;
        }
    }
}
