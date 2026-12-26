using UnityEngine;

namespace Snake3D
{
    public enum ZoneType
    {
        Meadow,
        ForestClearing,
        RiverEdge,
        RockyRidge,
        OuterRim
    }

    /// <summary>
    /// 1000x1000m vahşi doğa haritasındaki makro bölgeleri, kıvrımlı nehri,
    /// iki doğal göl çanağını, uzak sürü odak noktalarını ve dağ geçidi anıtlarını tanımlar.
    /// </summary>
    public static class WorldZones
    {
        public const float RiverHalfWidth = 10.0f;
        public const float OuterRimBand = 24.0f;

        /// <summary>X konumuna göre güney vadisi boyunca kıvrılan ana nehir yatağının Z ekseni.</summary>
        public static float RiverCenterZ(float x, float halfSize)
        {
            float baseOffset = -halfSize * 0.28f;
            float wave = Mathf.Sin(x * 0.011f + 0.35f) * (halfSize * 0.14f);
            float bend = Mathf.Cos(x * 0.0055f) * (halfSize * 0.07f);
            return baseOffset + wave + bend;
        }

        /// <summary>Güneydoğudaki ana göl çanağı (A).</summary>
        public static Vector2 LakeCenterA(float halfSize)
        {
            float px = halfSize * 0.36f;
            return new Vector2(px, RiverCenterZ(px, halfSize) + 8f);
        }

        public static float LakeRadiusA(float halfSize)
        {
            return Mathf.Max(34f, halfSize * 0.11f);
        }

        /// <summary>Kuzeydoğu orman havzasındaki ikinci göl çanağı (B).</summary>
        public static Vector2 LakeCenterB(float halfSize)
        {
            return new Vector2(halfSize * 0.44f, halfSize * 0.38f);
        }

        public static float LakeRadiusB(float halfSize)
        {
            return Mathf.Max(28f, halfSize * 0.085f);
        }

        public static Vector2 PondCenter(float halfSize) { return LakeCenterA(halfSize); }
        public static float PondRadius(float halfSize) { return LakeRadiusA(halfSize); }

        public static bool IsInRiver(Vector3 pos, float halfSize)
        {
            float distRiver = Mathf.Abs(pos.z - RiverCenterZ(pos.x, halfSize));
            if (distRiver <= RiverHalfWidth) return true;
            Vector2 p2 = new Vector2(pos.x, pos.z);
            float ra = LakeRadiusA(halfSize);
            if ((p2 - LakeCenterA(halfSize)).sqrMagnitude <= ra * ra) return true;
            float rb = LakeRadiusB(halfSize);
            return (p2 - LakeCenterB(halfSize)).sqrMagnitude <= rb * rb;
        }

        public static bool IsNearRiverBank(Vector3 pos, float halfSize, float margin = 8.0f)
        {
            float distRiver = Mathf.Abs(pos.z - RiverCenterZ(pos.x, halfSize));
            if (distRiver <= RiverHalfWidth + margin) return true;
            Vector2 p2 = new Vector2(pos.x, pos.z);
            float ra = LakeRadiusA(halfSize) + margin;
            if ((p2 - LakeCenterA(halfSize)).sqrMagnitude <= ra * ra) return true;
            float rb = LakeRadiusB(halfSize) + margin;
            return (p2 - LakeCenterB(halfSize)).sqrMagnitude <= rb * rb;
        }

        public static ZoneType GetZoneAt(Vector3 pos, float halfSize)
        {
            if (Mathf.Abs(pos.x) > halfSize - OuterRimBand || Mathf.Abs(pos.z) > halfSize - OuterRimBand)
                return ZoneType.OuterRim;

            if (IsNearRiverBank(pos, halfSize, 10.0f))
                return ZoneType.RiverEdge;

            float distCenter = new Vector2(pos.x, pos.z).magnitude;
            if (distCenter < halfSize * 0.24f)
                return ZoneType.Meadow;

            if (pos.x < -halfSize * 0.14f && pos.z > -halfSize * 0.18f)
                return ZoneType.RockyRidge;

            if (pos.z > halfSize * 0.08f || (pos.x > halfSize * 0.20f && pos.z > -halfSize * 0.16f))
                return ZoneType.ForestClearing;

            return ZoneType.Meadow;
        }

        public static string GetZoneName(ZoneType zone)
        {
            switch (zone)
            {
                case ZoneType.Meadow: return "Açık Bozkır";
                case ZoneType.ForestClearing: return "Orman Havzası";
                case ZoneType.RiverEdge: return "Nehir & Göl";
                case ZoneType.RockyRidge: return "Dağ Sırtı";
                case ZoneType.OuterRim: return "Sınır Uçurumları";
                default: return "Açık Bozkır";
            }
        }

        /// <summary>Haritadaki 4 ana yön dağ geçidi taş anıtının konumları.</summary>
        public static void GetCardinalLandmarks(float halfSize, Vector3[] outPositions)
        {
            float d = halfSize - 32f;
            outPositions[0] = new Vector3(0f, 0f, d);   // Kuzey (K)
            outPositions[1] = new Vector3(d, 0f, 0f);   // Doğu (D)
            outPositions[2] = new Vector3(0f, 0f, -d);  // Güney (G)
            outPositions[3] = new Vector3(-d, 0f, 0f);  // Batı (B)
        }

        /// <summary>Uzak sürü odak noktaları (1000x1000m radarda gösterilen av bölgeleri).</summary>
        public static void GetHerdHotspots(float halfSize, Vector3[] outHerds)
        {
            outHerds[0] = new Vector3(halfSize * 0.06f, 0f, halfSize * 0.42f);
            outHerds[1] = new Vector3(halfSize * 0.56f, 0f, halfSize * 0.16f);
            outHerds[2] = new Vector3(-halfSize * 0.42f, 0f, halfSize * 0.36f);
            outHerds[3] = new Vector3(-halfSize * 0.50f, 0f, -halfSize * 0.12f);
            outHerds[4] = new Vector3(halfSize * 0.22f, 0f, -halfSize * 0.58f);
            outHerds[5] = new Vector3(-halfSize * 0.18f, 0f, -halfSize * 0.62f);
        }
    }
}
