using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Snake3D
{
    /// <summary>
    /// Gerçek HDRI gökyüzü kutuları (Skybox/Panoramic), güneş ışığı, ortam yansıması (GI) ve sis yönetimi.
    /// </summary>
    public class EnvironmentManager : MonoBehaviour
    {
        public struct Atmosphere
        {
            public string skyResource;
            public Vector3 sunEuler;
            public Color sunColor;
            public float sunIntensity;
            public Color ambientColor;
            public Color fogColor;
            public float fogDensity;
            public float skyExposure;
            public Color fallbackTop;
            public Color fallbackHorizon;
        }

        private Light sun;
        private Material panoSkyMat;
        private Material fallbackSkyMat;
        private readonly Dictionary<string, Texture> skyCache = new Dictionary<string, Texture>();

        private Atmosphere target;
        private bool initialized;

        public void Init(Light directionalSun)
        {
            sun = directionalSun;
            if (sun == null)
            {
                sun = FindAnyObjectByType<Light>(FindObjectsInactive.Exclude);
                if (sun == null || sun.type != LightType.Directional)
                {
                    var go = new GameObject("Sun");
                    go.transform.SetParent(transform, false);
                    sun = go.AddComponent<Light>();
                    sun.type = LightType.Directional;
                }
            }
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.88f;
            sun.shadowBias = 0.03f;
            sun.shadowNormalBias = 0.35f;

            // Panoramik HDRI skybox materyali (Resources şablonu varsa build'de shader korunur)
            var skyTemplate = Resources.Load<Material>("SnakeSkyMat");
            var panoShader = Shader.Find("Skybox/Panoramic");
            if (skyTemplate != null) panoSkyMat = new Material(skyTemplate);
            else if (panoShader != null) panoSkyMat = new Material(panoShader);

            var gradShader = Resources.Load<Shader>("SnakeSky");
            if (gradShader != null && gradShader.isSupported)
                fallbackSkyMat = new Material(gradShader);

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.sun = sun;
        }

        public void Apply(Atmosphere atm, bool instant)
        {
            target = atm;

            Texture hdri = LoadSkyTexture(atm.skyResource);
            if (hdri != null && panoSkyMat != null)
            {
                if (panoSkyMat.HasProperty("_MainTex")) panoSkyMat.SetTexture("_MainTex", hdri);
                if (panoSkyMat.HasProperty("_Exposure")) panoSkyMat.SetFloat("_Exposure", atm.skyExposure);
                if (panoSkyMat.HasProperty("_Tint")) panoSkyMat.SetColor("_Tint", new Color(0.5f, 0.5f, 0.5f, 1f));
                RenderSettings.skybox = panoSkyMat;
                RenderSettings.ambientMode = AmbientMode.Skybox;
                RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
                DynamicGI.UpdateEnvironment();
            }
            else if (fallbackSkyMat != null)
            {
                fallbackSkyMat.SetColor("_Top", atm.fallbackTop);
                fallbackSkyMat.SetColor("_Horizon", atm.fallbackHorizon);
                fallbackSkyMat.SetColor("_SunColor", atm.sunColor);
                Vector3 sunDir = -(Quaternion.Euler(atm.sunEuler) * Vector3.forward);
                fallbackSkyMat.SetVector("_SunDir", new Vector4(sunDir.x, sunDir.y, sunDir.z, 0f));
                RenderSettings.skybox = fallbackSkyMat;
                RenderSettings.ambientMode = AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = atm.fallbackTop * 1.4f;
                RenderSettings.ambientEquatorColor = atm.fallbackHorizon * 0.85f;
                RenderSettings.ambientGroundColor = new Color(0.12f, 0.11f, 0.10f);
            }

            if (instant || !initialized)
            {
                sun.transform.rotation = Quaternion.Euler(atm.sunEuler);
                sun.color = atm.sunColor;
                sun.intensity = atm.sunIntensity;
                RenderSettings.fogColor = atm.fogColor;
                RenderSettings.fogDensity = atm.fogDensity;
                if (RenderSettings.ambientMode != AmbientMode.Skybox)
                    RenderSettings.ambientLight = atm.ambientColor;
                initialized = true;
            }
        }

        private Texture LoadSkyTexture(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath)) return null;
            Texture tex;
            if (skyCache.TryGetValue(resourcePath, out tex)) return tex;
            tex = Resources.Load<Texture>(resourcePath);
            if (tex != null)
            {
                tex.wrapMode = TextureWrapMode.Clamp;
                skyCache[resourcePath] = tex;
            }
            return tex;
        }

        public void Tick(float dt)
        {
            if (!initialized || sun == null) return;
            float k = 1f - Mathf.Exp(-1.8f * dt);
            sun.transform.rotation = Quaternion.Slerp(sun.transform.rotation, Quaternion.Euler(target.sunEuler), k);
            sun.color = Color.Lerp(sun.color, target.sunColor, k);
            sun.intensity = Mathf.Lerp(sun.intensity, target.sunIntensity, k);
            RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor, target.fogColor, k);
            RenderSettings.fogDensity = Mathf.Lerp(RenderSettings.fogDensity, target.fogDensity, k);
            if (panoSkyMat != null && RenderSettings.skybox == panoSkyMat && panoSkyMat.HasProperty("_Exposure"))
                panoSkyMat.SetFloat("_Exposure", Mathf.Lerp(panoSkyMat.GetFloat("_Exposure"), target.skyExposure, k));
        }

        private void OnDestroy()
        {
            if (panoSkyMat != null) Destroy(panoSkyMat);
            if (fallbackSkyMat != null) Destroy(fallbackSkyMat);
        }
    }
}
