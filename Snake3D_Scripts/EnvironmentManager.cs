using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Snake3D
{
    public enum LightingMode
    {
        AutoCycle,
        GoldenHour,
        Noon,
        Dusk,
        Dawn
    }

    /// <summary>
    /// Gerçek HDRI gökyüzü kutuları (Skybox/Panoramic), yaşayan gün döngüsü (T tuşu ile değiştirilebilir),
    /// güneş ışığı, ortam yansıması (GI) ve ufuk rengiyle uyumlu mesafe sisi yönetimi.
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

        public LightingMode Mode { get; private set; } = LightingMode.AutoCycle;
        public string CurrentTimeLabel { get; private set; } = "Altın Saat";

        private Light sun;
        private Material panoSkyMat;
        private Material fallbackSkyMat;
        private readonly Dictionary<string, Texture> skyCache = new Dictionary<string, Texture>();

        private Atmosphere target;
        private float cyclePhase = 0.14f; // Altın Saat civarında başlar (0..1 = tam gün döngüsü)
        private const float CycleDurationSeconds = 240f;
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
            sun.shadowBias = 0.025f;
            sun.shadowNormalBias = 0.32f;

            // Geniş 1000x1000m arazide keskin yakın gölgeler için kademeli yumuşak gölge ayarları
            QualitySettings.shadows = ShadowQuality.All;
            QualitySettings.shadowResolution = ShadowResolution.High;
            QualitySettings.shadowCascades = 4;
            QualitySettings.shadowDistance = 165f;
            RenderSettings.ambientIntensity = 0.94f;
            RenderSettings.reflectionIntensity = 1.08f;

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

        public void CycleLightingMode()
        {
            int next = ((int)Mode + 1) % 5;
            Mode = (LightingMode)next;
            UpdateTimeLabel();
        }

        private void UpdateTimeLabel()
        {
            float p = GetEffectivePhase();
            if (Mode == LightingMode.GoldenHour) CurrentTimeLabel = "Altın Saat";
            else if (Mode == LightingMode.Noon) CurrentTimeLabel = "Gün Ortası";
            else if (Mode == LightingMode.Dusk) CurrentTimeLabel = "Alacakaranlık";
            else if (Mode == LightingMode.Dawn) CurrentTimeLabel = "Şafak";
            else
            {
                if (p < 0.25f) CurrentTimeLabel = "Şafak";
                else if (p < 0.58f) CurrentTimeLabel = "Gün Ortası";
                else if (p < 0.80f) CurrentTimeLabel = "Altın Saat";
                else CurrentTimeLabel = "Alacakaranlık";
            }
        }

        private float GetEffectivePhase()
        {
            switch (Mode)
            {
                case LightingMode.Dawn: return 0.08f;
                case LightingMode.Noon: return 0.42f;
                case LightingMode.GoldenHour: return 0.72f;
                case LightingMode.Dusk: return 0.90f;
                default: return cyclePhase;
            }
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
                if (sun != null)
                {
                    sun.transform.rotation = Quaternion.Euler(atm.sunEuler);
                    sun.color = atm.sunColor;
                    sun.intensity = atm.sunIntensity;
                }
                RenderSettings.fogColor = atm.fogColor;
                RenderSettings.fogDensity = atm.fogDensity;
                if (RenderSettings.ambientMode != AmbientMode.Skybox)
                    RenderSettings.ambientLight = atm.ambientColor;
                UpdateTimeLabel();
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

            if (Mode == LightingMode.AutoCycle)
                cyclePhase = Mathf.Repeat(cyclePhase + dt / CycleDurationSeconds, 1f);
            UpdateTimeLabel();

            float p = GetEffectivePhase();
            // Güneş yayı: yumuşak şafak -> öğle -> altın saat -> alacakaranlık
            float arc = Mathf.Sin(p * Mathf.PI);
            float pitch = Mathf.Lerp(14f, 62f, arc);
            float yawOffset = Mathf.Lerp(-48f, 48f, p);
            Quaternion goalRot = Quaternion.Euler(pitch, target.sunEuler.y + yawOffset, 0f);

            Color warmTint = new Color(1.0f, 0.72f, 0.44f);
            Color noonTint = new Color(1.0f, 0.98f, 0.94f);
            Color duskTint = new Color(0.95f, 0.50f, 0.36f);
            Color moodColor = p < 0.5f
                ? Color.Lerp(warmTint, noonTint, Mathf.Clamp01(p * 2f))
                : Color.Lerp(noonTint, duskTint, Mathf.Clamp01((p - 0.5f) * 2f));

            Color goalSun = Color.Lerp(target.sunColor, target.sunColor * moodColor, 0.58f);
            float goalIntensity = target.sunIntensity * Mathf.Lerp(0.72f, 1.12f, arc);
            float goalExposure = target.skyExposure * Mathf.Lerp(0.74f, 1.08f, arc);
            Color goalFog = Color.Lerp(target.fogColor * 0.72f, target.fogColor * moodColor, Mathf.Lerp(0.25f, 1.0f, arc));

            float k = 1f - Mathf.Exp(-1.6f * dt);
            sun.transform.rotation = Quaternion.Slerp(sun.transform.rotation, goalRot, k);
            sun.color = Color.Lerp(sun.color, goalSun, k);
            sun.intensity = Mathf.Lerp(sun.intensity, goalIntensity, k);
            RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor, goalFog, k);
            RenderSettings.fogDensity = Mathf.Lerp(RenderSettings.fogDensity, target.fogDensity, k);
            if (panoSkyMat != null && RenderSettings.skybox == panoSkyMat && panoSkyMat.HasProperty("_Exposure"))
                panoSkyMat.SetFloat("_Exposure", Mathf.Lerp(panoSkyMat.GetFloat("_Exposure"), goalExposure, k));
        }

        private void OnDestroy()
        {
            if (panoSkyMat != null) Destroy(panoSkyMat);
            if (fallbackSkyMat != null) Destroy(fallbackSkyMat);
        }
    }
}
