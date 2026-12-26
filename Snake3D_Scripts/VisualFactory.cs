using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Snake3D
{
    /// <summary>PBR materyal üretimi, normalize edilmiş hazır 3D model yükleme ve prosedürel mesh yardımcıları.</summary>
    public static class VisualFactory
    {
        private static Shader FindLitShader()
        {
            Shader shader = null;
            if (GraphicsSettings.currentRenderPipeline != null)
            {
                shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) shader = Shader.Find("Universal Render Pipeline/Simple Lit");
            }
            if (shader == null) shader = Shader.Find("Standard");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            return shader;
        }

        public static Material CreateMaterial(Color color, float emission = 0f, float smoothness = 0.35f, float metallic = 0f)
        {
            var template = Resources.Load<Material>("SnakeBase");
            var shader = FindLitShader();
            var mat = template != null ? new Material(template) : (shader != null ? new Material(shader) : new Material(Shader.Find("Hidden/InternalErrorShader")));
            mat.enableInstancing = true;
            ApplyColorAndSurface(mat, color, smoothness, metallic);
            if (emission > 0f && mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", color * emission);
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
                if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", Color.black);
            }
            return mat;
        }

        /// <summary>
        /// Resources içinden {prefix}_albedo, _normal, _mask, _ao ve _emission dokularını yükleyip tam URP PBR materyal kurar.
        /// </summary>
        public static Material CreatePBRMaterial(
            string resourcePrefix,
            Color tint,
            float smoothness = 0.5f,
            float metallic = 0f,
            float bumpScale = 1f,
            Vector2? tiling = null,
            Color? emissionTint = null,
            float emissionIntensity = 0f,
            float occlusionStrength = 0.85f)
        {
            var template = Resources.Load<Material>("SnakeBase");
            var shader = FindLitShader();
            var mat = template != null ? new Material(template) : (shader != null ? new Material(shader) : new Material(Shader.Find("Hidden/InternalErrorShader")));
            mat.enableInstancing = true;
            ApplyColorAndSurface(mat, tint, smoothness, metallic);

            Vector2 uvScale = tiling ?? Vector2.one;

            var albedo = Resources.Load<Texture2D>(resourcePrefix + "_albedo");
            if (albedo != null)
            {
                if (mat.HasProperty("_BaseMap"))
                {
                    mat.SetTexture("_BaseMap", albedo);
                    mat.SetTextureScale("_BaseMap", uvScale);
                }
                if (mat.HasProperty("_MainTex"))
                {
                    mat.SetTexture("_MainTex", albedo);
                    mat.SetTextureScale("_MainTex", uvScale);
                }
            }

            var normal = Resources.Load<Texture2D>(resourcePrefix + "_normal");
            if (normal != null && mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap", normal);
                mat.SetTextureScale("_BumpMap", uvScale);
                if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", bumpScale);
                mat.EnableKeyword("_NORMALMAP");
            }
            else
            {
                mat.DisableKeyword("_NORMALMAP");
            }

            var mask = Resources.Load<Texture2D>(resourcePrefix + "_mask");
            if (mask != null && mat.HasProperty("_MetallicGlossMap"))
            {
                mat.SetTexture("_MetallicGlossMap", mask);
                mat.SetTextureScale("_MetallicGlossMap", uvScale);
                // Smoothness Alpha kanalından gelsin (URP Lit Metallic Alpha).
                if (mat.HasProperty("_SmoothnessTextureChannel")) mat.SetFloat("_SmoothnessTextureChannel", 0f);
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 1f);
                if (mat.HasProperty("_GlossMapScale")) mat.SetFloat("_GlossMapScale", 1f);
                if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 1f);
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            else
            {
                mat.DisableKeyword("_METALLICSPECGLOSSMAP");
            }

            var ao = Resources.Load<Texture2D>(resourcePrefix + "_ao");
            if (ao != null && mat.HasProperty("_OcclusionMap"))
            {
                mat.SetTexture("_OcclusionMap", ao);
                mat.SetTextureScale("_OcclusionMap", uvScale);
                if (mat.HasProperty("_OcclusionStrength")) mat.SetFloat("_OcclusionStrength", occlusionStrength);
                mat.EnableKeyword("_OCCLUSIONMAP");
            }

            var emis = Resources.Load<Texture2D>(resourcePrefix + "_emission");
            if (emis != null && emissionIntensity > 0f && mat.HasProperty("_EmissionMap"))
            {
                mat.SetTexture("_EmissionMap", emis);
                mat.SetTextureScale("_EmissionMap", uvScale);
                mat.SetColor("_EmissionColor", (emissionTint ?? Color.white) * emissionIntensity);
                mat.EnableKeyword("_EMISSION");
#if UNITY_6000_7_OR_NEWER
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeIndirectEmission;
#else
#pragma warning disable CS0618
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
#pragma warning restore CS0618
#endif
            }
            else if (emissionIntensity > 0f && emissionTint.HasValue)
            {
                mat.SetColor("_EmissionColor", emissionTint.Value * emissionIntensity);
                mat.EnableKeyword("_EMISSION");
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
                if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", Color.black);
            }

            return mat;
        }

        private static void ApplyColorAndSurface(Material mat, Color color, float smoothness, float metallic)
        {
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_SpecularHighlights")) mat.SetFloat("_SpecularHighlights", 1f);
            if (mat.HasProperty("_EnvironmentReflections")) mat.SetFloat("_EnvironmentReflections", 1f);
        }

        /// <summary>
        /// Hazır prefab veya Resources modelini yükler, collider'ları temizler, materyal atar ve hedef çapa normalize eder.
        /// </summary>
        public static GameObject InstantiateNormalizedModel(
            string resourcePath,
            Transform parent,
            float targetDiameter,
            bool sitOnGround,
            Material overrideMat,
            GameObject prefabOverride = null)
        {
            GameObject source = prefabOverride != null ? prefabOverride : Resources.Load<GameObject>(resourcePath);
            if (source == null) return null;

            var wrapper = new GameObject(source.name + "_Root");
            wrapper.transform.SetParent(parent, false);

            var inst = Object.Instantiate(source, wrapper.transform, false);
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            inst.transform.localScale = Vector3.one;

            foreach (var col in inst.GetComponentsInChildren<Collider>(true))
                Object.Destroy(col);

            var renderers = inst.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
            {
                Object.Destroy(wrapper);
                return null;
            }

            for (int i = 0; i < renderers.Length; i++)
            {
                if (overrideMat != null)
                    renderers[i].sharedMaterial = overrideMat;
                renderers[i].shadowCastingMode = ShadowCastingMode.On;
                renderers[i].receiveShadows = true;
            }

            // World bounds'ı origin'de hesaplayıp normalize et.
            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);

            float maxXZ = Mathf.Max(b.size.x, b.size.z);
            float refSize = maxXZ > 0.0001f ? maxXZ : b.size.y;
            if (refSize < 0.0001f) refSize = 1f;

            float scale = targetDiameter / refSize;
            inst.transform.localScale = Vector3.one * scale;

            Vector3 scaledCenter = b.center * scale;
            float scaledMinY = b.min.y * scale;
            float yOffset = sitOnGround ? -scaledMinY : -scaledCenter.y;
            inst.transform.localPosition = new Vector3(-scaledCenter.x, yOffset, -scaledCenter.z);

            return wrapper;
        }

        /// <summary>Kaya veya dikenli tehlike küresi için organik alt-bölünmüş ikosfer mesh üretir.</summary>
        public static Mesh CreateIcosphereMesh(string meshName, float radius, int subdivisions, float noiseAmp, float spikeAmp, int seed = 1)
        {
            float t = (1f + Mathf.Sqrt(5f)) * 0.5f;
            var verts = new List<Vector3>
            {
                new Vector3(-1,  t,  0).normalized, new Vector3( 1,  t,  0).normalized,
                new Vector3(-1, -t,  0).normalized, new Vector3( 1, -t,  0).normalized,
                new Vector3( 0, -1,  t).normalized, new Vector3( 0,  1,  t).normalized,
                new Vector3( 0, -1, -t).normalized, new Vector3( 0,  1, -t).normalized,
                new Vector3( t,  0, -1).normalized, new Vector3( t,  0,  1).normalized,
                new Vector3(-t,  0, -1).normalized, new Vector3(-t,  0,  1).normalized
            };

            var tris = new List<int>
            {
                0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11,
                1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
                3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9,
                4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1
            };

            var midCache = new Dictionary<long, int>();
            for (int s = 0; s < subdivisions; s++)
            {
                var nextTris = new List<int>(tris.Count * 4);
                for (int i = 0; i < tris.Count; i += 3)
                {
                    int a = MidPoint(verts, midCache, tris[i], tris[i + 1]);
                    int b = MidPoint(verts, midCache, tris[i + 1], tris[i + 2]);
                    int c = MidPoint(verts, midCache, tris[i + 2], tris[i]);
                    nextTris.Add(tris[i]); nextTris.Add(a); nextTris.Add(c);
                    nextTris.Add(tris[i + 1]); nextTris.Add(b); nextTris.Add(a);
                    nextTris.Add(tris[i + 2]); nextTris.Add(c); nextTris.Add(b);
                    nextTris.Add(a); nextTris.Add(b); nextTris.Add(c);
                }
                tris = nextTris;
            }

            var finalVerts = new Vector3[verts.Count];
            var uvs = new Vector2[verts.Count];
            for (int i = 0; i < verts.Count; i++)
            {
                Vector3 n = verts[i].normalized;
                float r = radius;
                if (noiseAmp > 0f)
                {
                    float n1 = Mathf.PerlinNoise(n.x * 1.9f + seed * 3.1f, n.z * 1.9f + seed * 1.7f);
                    float n2 = Mathf.PerlinNoise(n.y * 3.2f + seed * 5.3f, (n.x + n.z) * 2.1f);
                    r += (n1 * 0.65f + n2 * 0.35f - 0.5f) * 2f * noiseAmp;
                }
                if (spikeAmp > 0f)
                {
                    // Keskin dikenli çıkıntılar için 3D trigonometrik tepeler
                    float sp = Mathf.Abs(Mathf.Sin(n.x * 4.5f) * Mathf.Sin(n.y * 4.5f) * Mathf.Sin(n.z * 4.5f));
                    r += Mathf.Pow(sp, 2.2f) * spikeAmp * 3.6f;
                }
                finalVerts[i] = n * r;
                uvs[i] = new Vector2(Mathf.Atan2(n.z, n.x) / (Mathf.PI * 2f) + 0.5f, Mathf.Asin(Mathf.Clamp(n.y, -1f, 1f)) / Mathf.PI + 0.5f);
            }

            var mesh = new Mesh { name = meshName };
            mesh.vertices = finalVerts;
            mesh.triangles = tris.ToArray();
            mesh.uv = uvs;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static int MidPoint(List<Vector3> verts, Dictionary<long, int> cache, int a, int b)
        {
            long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
            int idx;
            if (cache.TryGetValue(key, out idx)) return idx;
            idx = verts.Count;
            verts.Add((verts[a] + verts[b]).normalized);
            cache[key] = idx;
            return idx;
        }

        /// <summary>Collider'sız primitive üretir (yedek görseller ve efekt parçaları için).</summary>
        public static GameObject Part(PrimitiveType type, string name, Transform parent,
                                      Vector3 localPos, Vector3 localScale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            var col = go.GetComponent<Collider>();
            if (col != null) Object.Destroy(col);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        /// <summary>Dünya ölçekli UV döşemesine sahip düzlem mesh (zemin PBR dokusunu keskin tutar).</summary>
        public static Mesh CreateTiledPlaneMesh(string meshName, float size, int subdivisions, float uvMetersPerTile)
        {
            int count = subdivisions + 1;
            var verts = new Vector3[count * count];
            var norms = new Vector3[count * count];
            var tans = new Vector4[count * count];
            var uvs = new Vector2[count * count];
            var tris = new int[subdivisions * subdivisions * 6];

            float half = size * 0.5f;
            float invTile = 1f / Mathf.Max(0.1f, uvMetersPerTile);
            int vi = 0;
            for (int z = 0; z < count; z++)
            {
                float fz = (float)z / subdivisions;
                float pz = Mathf.Lerp(-half, half, fz);
                for (int x = 0; x < count; x++)
                {
                    float fx = (float)x / subdivisions;
                    float px = Mathf.Lerp(-half, half, fx);
                    verts[vi] = new Vector3(px, 0f, pz);
                    norms[vi] = Vector3.up;
                    tans[vi] = new Vector4(1f, 0f, 0f, -1f);
                    uvs[vi] = new Vector2((px + half) * invTile, (pz + half) * invTile);
                    vi++;
                }
            }

            int ti = 0;
            for (int z = 0; z < subdivisions; z++)
            {
                for (int x = 0; x < subdivisions; x++)
                {
                    int i0 = z * count + x;
                    int i1 = i0 + 1;
                    int i2 = i0 + count;
                    int i3 = i2 + 1;
                    tris[ti++] = i0; tris[ti++] = i2; tris[ti++] = i1;
                    tris[ti++] = i1; tris[ti++] = i2; tris[ti++] = i3;
                }
            }

            var mesh = new Mesh { name = meshName };
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.tangents = tans;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
