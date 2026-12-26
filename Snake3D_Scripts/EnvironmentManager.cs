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
        Night,
        Dawn
    }

    public enum WeatherType
    {
        Clear,
        Foggy,
        Rain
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
        public float NightFactor { get; private set; }
        public bool IsNight { get { return NightFactor > 0.55f; } }
        public WeatherType CurrentWeather { get; private set; } = WeatherType.Clear;
        public string WeatherLabel { get; private set; } = "Açık";
        public float RainIntensity { get; private set; }
        public float FogBoost { get; private set; }

        private Light sun;
        private Material panoSkyMat;
        private Material fallbackSkyMat;
        private readonly Dictionary<string, Texture> skyCache = new Dictionary<string, Texture>();

        private Atmosphere target;
        private float cyclePhase = 0.24f; // Gündüz/Altın saat geçişinde başlar (0..1 tam gün-gece döngüsü)
        private const float CycleDurationSeconds = 260f;
        private float weatherTimer = 78f;
        private float thermalOverride;
        private float eventFogMult = 1f;
        private float eventHeatTint;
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
            int next = ((int)Mode + 1) % 6;
            Mode = (LightingMode)next;
            UpdateTimeLabel();
        }

        public void CycleWeather()
        {
            int next = ((int)CurrentWeather + 1) % 3;
            CurrentWeather = (WeatherType)next;
            weatherTimer = Random.Range(75f, 110f);
            UpdateWeatherLabel();
        }

        public void SetThermalOverride(float amount)
        {
            thermalOverride = Mathf.Clamp01(amount);
        }

        public void SetWorldEventModifiers(float fogMultiplier, float heatShimmer)
        {
            eventFogMult = Mathf.Clamp(fogMultiplier, 1f, 3.0f);
            eventHeatTint = Mathf.Clamp01(heatShimmer);
        }

        private void UpdateWeatherLabel()
        {
            switch (CurrentWeather)
            {
                case WeatherType.Foggy: WeatherLabel = "Sisli"; break;
                case WeatherType.Rain: WeatherLabel = "Yağmurlu"; break;
                default: WeatherLabel = "Açık"; break;
            }
        }

        private void UpdateTimeLabel()
        {
            float p = GetEffectivePhase();
            if (Mode == LightingMode.GoldenHour) CurrentTimeLabel = "Altın Saat";
            else if (Mode == LightingMode.Noon) CurrentTimeLabel = "Gün Ortası";
            else if (Mode == LightingMode.Dusk) CurrentTimeLabel = "Alacakaranlık";
            else if (Mode == LightingMode.Night) CurrentTimeLabel = "Gece";
            else if (Mode == LightingMode.Dawn) CurrentTimeLabel = "Şafak";
            else
            {
                if (p < 0.16f) CurrentTimeLabel = "Şafak";
                else if (p < 0.52f) CurrentTimeLabel = "Gün Ortası";
                else if (p < 0.68f) CurrentTimeLabel = "Altın Saat";
                else if (p < 0.80f) CurrentTimeLabel = "Alacakaranlık";
                else CurrentTimeLabel = "Gece";
            }
        }

        private float GetEffectivePhase()
        {
            switch (Mode)
            {
                case LightingMode.Dawn: return 0.08f;
                case LightingMode.Noon: return 0.34f;
                case LightingMode.GoldenHour: return 0.60f;
                case LightingMode.Dusk: return 0.74f;
                case LightingMode.Night: return 0.90f;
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

            // Dinamik hava durumu döngüsü (Açık / Sisli / Yağmurlu)
            weatherTimer -= dt;
            if (weatherTimer <= 0f)
            {
                float r = Random.value;
                CurrentWeather = r < 0.48f ? WeatherType.Clear : (r < 0.76f ? WeatherType.Foggy : WeatherType.Rain);
                weatherTimer = Random.Range(65f, 110f);
                UpdateWeatherLabel();
            }
            float wk = 1f - Mathf.Exp(-0.85f * dt);
            RainIntensity = Mathf.Lerp(RainIntensity, CurrentWeather == WeatherType.Rain ? 1f : 0f, wk);
            FogBoost = Mathf.Lerp(FogBoost, CurrentWeather == WeatherType.Foggy ? 1f : (CurrentWeather == WeatherType.Rain ? 0.42f : 0f), wk);

            float p = GetEffectivePhase();
            float targetNight = 0f;
            if (p >= 0.76f) targetNight = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.76f, 0.88f, p));
            else if (p < 0.14f) targetNight = Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.02f, 0.14f, p));
            NightFactor = Mathf.Lerp(NightFactor, targetNight, 1f - Mathf.Exp(-1.6f * dt));

            // Güneş / Ay yayı: şafak -> öğle -> altın saat -> alacakaranlık -> gece
            float dayArc = Mathf.Clamp01(Mathf.Sin(Mathf.Clamp01(p / 0.78f) * Mathf.PI));
            float pitch = Mathf.Lerp(14f, 62f, Mathf.Max(dayArc, NightFactor * 0.48f));
            float yawOffset = Mathf.Lerp(-52f, 52f, p);
            Quaternion goalRot = Quaternion.Euler(pitch, target.sunEuler.y + yawOffset, 0f);

            Color warmTint = new Color(1.0f, 0.72f, 0.44f);
            Color noonTint = new Color(1.0f, 0.98f, 0.94f);
            Color duskTint = new Color(0.95f, 0.50f, 0.36f);
            Color moonTint = new Color(0.46f, 0.58f, 0.92f);
            Color moodColor = p < 0.40f
                ? Color.Lerp(warmTint, noonTint, Mathf.Clamp01(p / 0.40f))
                : Color.Lerp(noonTint, duskTint, Mathf.Clamp01((p - 0.40f) / 0.36f));
            moodColor = Color.Lerp(moodColor, moonTint, NightFactor);

            float weatherDim = Mathf.Lerp(1.0f, 0.78f, RainIntensity) * Mathf.Lerp(1.0f, 0.88f, FogBoost * 0.5f);
            Color goalSun = Color.Lerp(target.sunColor, target.sunColor * moodColor, Mathf.Lerp(0.58f, 0.92f, NightFactor));
            float goalIntensity = target.sunIntensity * Mathf.Lerp(0.76f, 1.12f, dayArc) * Mathf.Lerp(1f, 0.28f, NightFactor) * weatherDim;
            float goalExposure = target.skyExposure * Mathf.Lerp(0.76f, 1.08f, dayArc) * Mathf.Lerp(1f, 0.24f, NightFactor) * weatherDim;
            Color nightFog = new Color(0.06f, 0.08f, 0.16f);
            Color rainFog = new Color(0.32f, 0.38f, 0.46f);
            Color goalFog = Color.Lerp(target.fogColor * 0.72f, target.fogColor * moodColor, Mathf.Lerp(0.25f, 1.0f, dayArc));
            goalFog = Color.Lerp(goalFog, rainFog, RainIntensity * 0.45f * (1f - NightFactor * 0.5f));
            goalFog = Color.Lerp(goalFog, nightFog, NightFactor * 0.85f);
            if (eventHeatTint > 0.01f)
                goalSun = Color.Lerp(goalSun, new Color(1.0f, 0.78f, 0.42f), eventHeatTint * 0.55f);
            if (thermalOverride > 0.001f)
                goalFog = Color.Lerp(goalFog, new Color(0.06f, 0.08f, 0.24f), thermalOverride * 0.88f);

            float fogMul = Mathf.Lerp(1.0f, 1.35f, NightFactor) * Mathf.Lerp(1.0f, 2.1f, FogBoost) * eventFogMult;
            float goalFogDensity = target.fogDensity * fogMul;

            float k = 1f - Mathf.Exp(-1.8f * dt);
            sun.transform.rotation = Quaternion.Slerp(sun.transform.rotation, goalRot, k);
            sun.color = Color.Lerp(sun.color, goalSun, k);
            sun.intensity = Mathf.Lerp(sun.intensity, goalIntensity, k);
            RenderSettings.ambientIntensity = Mathf.Lerp(RenderSettings.ambientIntensity, Mathf.Lerp(0.94f, 0.36f, NightFactor), k);
            RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor, goalFog, k);
            RenderSettings.fogDensity = Mathf.Lerp(RenderSettings.fogDensity, goalFogDensity, k);
            if (panoSkyMat != null && RenderSettings.skybox == panoSkyMat)
            {
                if (panoSkyMat.HasProperty("_Exposure"))
                    panoSkyMat.SetFloat("_Exposure", Mathf.Lerp(panoSkyMat.GetFloat("_Exposure"), goalExposure, k));
                if (panoSkyMat.HasProperty("_Tint"))
                {
                    Color targetTint = Color.Lerp(new Color(0.5f, 0.5f, 0.5f, 1f), new Color(0.22f, 0.28f, 0.46f, 1f), NightFactor);
                    panoSkyMat.SetColor("_Tint", Color.Lerp(panoSkyMat.GetColor("_Tint"), targetTint, k));
                }
            }
            if (fallbackSkyMat != null && RenderSettings.skybox == fallbackSkyMat)
            {
                if (fallbackSkyMat.HasProperty("_NightFactor"))
                    fallbackSkyMat.SetFloat("_NightFactor", NightFactor);
                Color top = Color.Lerp(target.fallbackTop, new Color(0.02f, 0.03f, 0.10f), NightFactor);
                Color hor = Color.Lerp(target.fallbackHorizon, new Color(0.05f, 0.08f, 0.18f), NightFactor);
                fallbackSkyMat.SetColor("_Top", top);
                fallbackSkyMat.SetColor("_Horizon", hor);
            }
        }

        private void OnDestroy()
        {
            if (panoSkyMat != null) Destroy(panoSkyMat);
            if (fallbackSkyMat != null) Destroy(fallbackSkyMat);
        }
    }
}
