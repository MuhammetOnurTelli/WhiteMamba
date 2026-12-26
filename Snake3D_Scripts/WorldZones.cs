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
    /// Geniş av haritasındaki bölgeleri, sığ nehir kıvrımını ve yön işaretleyici anıt konumlarını tanımlar.
    /// </summary>
    public static class WorldZones
    {
        public const float RiverHalfWidth = 3.25f;
        public const float OuterRimBand = 7.5f;

        /// <summary>X konumuna göre güney/güneydoğu boyunca kıvrılan nehrin Z ekseni.</summary>
        public static float RiverCenterZ(float x, float halfSize)
        {
            float baseOffset = -halfSize * 0.36f;
            float wave = Mathf.Sin(x * 0.068f + 0.4f) * (halfSize * 0.14f);
            float bend = Mathf.Cos(x * 0.032f) * (halfSize * 0.06f);
            return baseOffset + wave + bend;
        }

        public static bool IsInRiver(Vector3 pos, float halfSize)
        {
            float dist = Mathf.Abs(pos.z - RiverCenterZ(pos.x, halfSize));
            return dist <= RiverHalfWidth;
        }

        public static bool IsNearRiverBank(Vector3 pos, float halfSize, float margin = 2.8f)
        {
            float dist = Mathf.Abs(pos.z - RiverCenterZ(pos.x, halfSize));
            return dist <= RiverHalfWidth + margin;
        }

        public static ZoneType GetZoneAt(Vector3 pos, float halfSize)
        {
            if (Mathf.Abs(pos.x) > halfSize - OuterRimBand || Mathf.Abs(pos.z) > halfSize - OuterRimBand)
                return ZoneType.OuterRim;

            if (IsNearRiverBank(pos, halfSize, 3.2f))
                return ZoneType.RiverEdge;

            float distCenter = new Vector2(pos.x, pos.z).magnitude;
            if (distCenter < halfSize * 0.36f)
                return ZoneType.Meadow;

            if (pos.x < -halfSize * 0.15f && pos.z > -halfSize * 0.25f)
                return ZoneType.RockyRidge;

            if (pos.z > halfSize * 0.12f || (pos.x > halfSize * 0.28f && pos.z > -halfSize * 0.2f))
                return ZoneType.ForestClearing;

            return ZoneType.Meadow;
        }

        public static string GetZoneName(ZoneType zone)
        {
            switch (zone)
            {
                case ZoneType.Meadow: return "Çayır";
                case ZoneType.ForestClearing: return "Orman Açıklığı";
                case ZoneType.RiverEdge: return "Nehir Kıyısı";
                case ZoneType.RockyRidge: return "Kayalık Sırt";
                case ZoneType.OuterRim: return "Kanyon Sınırı";
                default: return "Çayır";
            }
        }

        /// <summary>Haritadaki 4 ana yön anıtının konumları (pusula ve minimap için).</summary>
        public static void GetCardinalLandmarks(float halfSize, Vector3[] outPositions)
        {
            float d = halfSize - 3.6f;
            outPositions[0] = new Vector3(0f, 0f, d);   // Kuzey (K)
            outPositions[1] = new Vector3(d, 0f, 0f);   // Doğu (D)
            outPositions[2] = new Vector3(0f, 0f, -d);  // Güney (G)
            outPositions[3] = new Vector3(-d, 0f, 0f);  // Batı (B)
        }
    }
}
