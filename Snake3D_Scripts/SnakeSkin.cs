using UnityEngine;

namespace Snake3D
{
    /// <summary>Resources/Textures/Snake altındaki yüksek çözünürlüklü PBR yılan derisi dokularını yükler (yoksa prosedürel üretir).</summary>
    public static class SnakeSkin
    {
        public static Material CreateSnakeMaterial(out Texture2D[] createdFallbacks)
        {
            createdFallbacks = null;
            var albedoCheck = Resources.Load<Texture2D>("Textures/Snake/snake_albedo");
            if (albedoCheck != null)
            {
                return VisualFactory.CreatePBRMaterial(
                    "Textures/Snake/snake",
                    Color.white,
                    smoothness: 0.68f,
                    metallic: 0.05f,
                    bumpScale: 1.35f,
                    tiling: Vector2.one,
                    occlusionStrength: 0.85f);
            }

            // Dokular eksikse çalışma zamanında yedek albedo + normal haritası üret.
            const int size = 256;
            const float cell = 32f;
            var albedo = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat };
            var normal = new Texture2D(size, size, TextureFormat.RGBA32, true, true) { wrapMode = TextureWrapMode.Repeat };
            var heights = new float[size * size];
            var colors = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                int row = y / (int)cell;
                float v = (float)y / size;
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size;
                    float duBelly = Mathf.Abs(u - 0.75f);
                    if (duBelly > 0.5f) duBelly = 1f - duBelly;
                    bool belly = duBelly < 0.11f;

                    if (belly)
                    {
                        float bv = (v * 16f) % 1f;
                        float seam = Mathf.Sin(bv * Mathf.PI);
                        heights[y * size + x] = 0.4f + 0.5f * seam;
                        float s = 0.7f + 0.3f * seam;
                        colors[y * size + x] = new Color(0.68f * s, 0.62f * s, 0.42f * s, 1f);
                    }
                    else
                    {
                        float su = (((x + (row % 2) * cell * 0.5f) % cell) / cell) - 0.5f;
                        float sv = ((y % cell) / cell) - 0.5f;
                        float d = Mathf.Sqrt(su * su + sv * sv) * 2f;
                        float h = Mathf.Clamp01(1f - d * d);
                        heights[y * size + x] = h;
                        float shade = Mathf.Lerp(0.4f, 1.0f, h);
                        float duBack = Mathf.Abs(u - 0.25f);
                        if (duBack > 0.5f) duBack = 1f - duBack;
                        bool diamond = duBack * 3f + Mathf.Abs(((v * 2f) % 1f) - 0.5f) * 1.4f < 0.42f;
                        Color c = diamond ? new Color(0.08f, 0.16f, 0.08f) : new Color(0.18f, 0.42f, 0.16f);
                        colors[y * size + x] = c * shade;
                    }
                }
            }

            var normColors = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                int ym = (y - 1 + size) % size, yp = (y + 1) % size;
                for (int x = 0; x < size; x++)
                {
                    int xm = (x - 1 + size) % size, xp = (x + 1) % size;
                    float dx = (heights[y * size + xp] - heights[y * size + xm]) * 3f;
                    float dy = (heights[yp * size + x] - heights[ym * size + x]) * 3f;
                    Vector3 n = new Vector3(-dx, -dy, 1f).normalized;
                    normColors[y * size + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
                }
            }

            albedo.SetPixels(colors);
            albedo.Apply();
            normal.SetPixels(normColors);
            normal.Apply();
            createdFallbacks = new[] { albedo, normal };

            var mat = VisualFactory.CreateMaterial(Color.white, 0f, 0.65f, 0.05f);
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", albedo);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", albedo);
            if (mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap", normal);
                mat.SetFloat("_BumpScale", 1.1f);
                mat.EnableKeyword("_NORMALMAP");
            }
            return mat;
        }
    }
}
