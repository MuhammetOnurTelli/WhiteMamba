using UnityEngine;

namespace Snake3D
{
    /// <summary>
    /// Resources/Textures/Snake altındaki yüksek çözünürlüklü PBR yılan derisi dokularını yükler
    /// (yoksa prosedürel üretir) ve K tuşuyla değiştirilebilen 4 gerçekçi sürüngen derisi ön ayarı sunar.
    /// </summary>
    public static class SnakeSkin
    {
        public struct SkinPreset
        {
            public string name;
            public Color baseTint;
            public float smoothnessScale;
            public float metallic;
            public Color subtleEmission;
        }

        private static readonly SkinPreset[] Presets =
        {
            new SkinPreset
            {
                name = "Zümrüt Engerek",
                baseTint = Color.white,
                smoothnessScale = 0.92f,
                metallic = 0.05f,
                subtleEmission = Color.black
            },
            new SkinPreset
            {
                name = "Beyaz Mamba",
                baseTint = new Color(1.55f, 1.52f, 1.44f),
                smoothnessScale = 1.0f,
                metallic = 0.14f,
                subtleEmission = new Color(0.11f, 0.12f, 0.11f)
            },
            new SkinPreset
            {
                name = "Altın Piton",
                baseTint = new Color(1.36f, 0.98f, 0.36f),
                smoothnessScale = 0.98f,
                metallic = 0.22f,
                subtleEmission = new Color(0.06f, 0.04f, 0.01f)
            },
            new SkinPreset
            {
                name = "Kara Mamba",
                baseTint = new Color(0.28f, 0.30f, 0.34f),
                smoothnessScale = 1.0f,
                metallic = 0.26f,
                subtleEmission = new Color(0.02f, 0.02f, 0.03f)
            }
        };

        public static int PresetCount { get { return Presets.Length; } }

        public static string GetPresetName(int index)
        {
            return Presets[Mathf.Abs(index) % Presets.Length].name;
        }

        public static void ApplyPreset(Material mat, int index)
        {
            if (mat == null) return;
            var p = Presets[Mathf.Abs(index) % Presets.Length];
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", p.baseTint);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", p.baseTint);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", p.smoothnessScale);
            if (mat.HasProperty("_GlossMapScale")) mat.SetFloat("_GlossMapScale", p.smoothnessScale);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", p.metallic);
            if (mat.HasProperty("_EmissionColor"))
            {
                if (p.subtleEmission.maxColorComponent > 0.001f)
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", p.subtleEmission);
                }
                else
                {
                    mat.DisableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", Color.black);
                }
            }
        }

        /// <summary>Boost, av çılgınlığı, sindirim nabzı, ıslak parlaklık, matlaşma ve evrim mutasyon yansıması.</summary>
        public static void UpdateDynamicPulse(Material mat, int index, float glowIntensity, float wetness = 0f, float dullness = 0f, int mutationTint = 0)
        {
            if (mat == null) return;
            var p = Presets[Mathf.Abs(index) % Presets.Length];
            float wet = Mathf.Clamp01(wetness);
            float dull = Mathf.Clamp01(dullness);

            Color tint = Color.Lerp(p.baseTint, new Color(0.76f, 0.78f, 0.79f), dull * 0.48f);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);

            float hydroBoost = mutationTint == 1 ? 0.12f : 0f;
            float targetSmooth = Mathf.Clamp01(Mathf.Lerp(p.smoothnessScale, 1.0f, wet) + hydroBoost - dull * 0.38f);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", targetSmooth);
            if (mat.HasProperty("_GlossMapScale")) mat.SetFloat("_GlossMapScale", targetSmooth);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", Mathf.Lerp(p.metallic, Mathf.Max(p.metallic, 0.34f), wet) * (1f - dull * 0.5f));

            if (!mat.HasProperty("_EmissionColor")) return;
            Color pulseColor = p.baseTint.r > 1.2f && p.baseTint.g > 1.2f
                ? new Color(0.75f, 0.92f, 0.88f)
                : new Color(0.45f, 0.95f, 0.55f);
            if (index == 2) pulseColor = new Color(1.0f, 0.78f, 0.22f);
            else if (index == 3) pulseColor = new Color(0.72f, 0.28f, 0.42f);

            Color mutSheen = Color.black;
            if (mutationTint == 1) mutSheen = new Color(0.06f, 0.22f, 0.28f) * 0.45f;      // Hidrodinamik Pullar
            else if (mutationTint == 2) mutSheen = new Color(0.26f, 0.16f, 0.05f) * 0.40f; // Boğucu Kas Sarmalı
            else if (mutationTint == 3) mutSheen = new Color(0.08f, 0.30f, 0.06f) * 0.45f; // Zehir Bezi
            else if (mutationTint == 4) mutSheen = new Color(0.10f, 0.14f, 0.32f) * 0.42f; // Çukur Organ

            Color wetSheen = new Color(0.06f, 0.14f, 0.18f) * (wet * 0.55f);
            Color finalEmis = p.subtleEmission + pulseColor * Mathf.Clamp01(glowIntensity) * 0.45f + wetSheen + mutSheen;
            if (finalEmis.maxColorComponent > 0.001f)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", finalEmis);
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", Color.black);
            }
        }

        public static Material CreateSnakeMaterial(out Texture2D[] createdFallbacks)
        {
            createdFallbacks = null;
            var albedoCheck = Resources.Load<Texture2D>("Textures/Snake/snake_albedo");
            if (albedoCheck != null)
            {
                return VisualFactory.CreatePBRMaterial(
                    "Textures/Snake/snake",
                    Color.white,
                    smoothness: 0.72f,
                    metallic: 0.05f,
                    bumpScale: 1.35f,
                    tiling: Vector2.one,
                    occlusionStrength: 0.85f);
            }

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
