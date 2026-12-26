using UnityEngine;
using UnityEngine.Rendering;
#if UNITY_RENDER_PIPELINE_UNIVERSAL || UNITY_6000_0_OR_NEWER
using UnityEngine.Rendering.Universal;
#endif

namespace Snake3D
{
    /// <summary>
    /// Çalışma zamanında URP Global Volume kurar: ACES Tonemapping, Bloom, Vignette,
    /// Color Adjustments, Shadows/Midtones/Highlights, White Balance ve Chromatic Aberration.
    /// Boost, atılma (Strike) ve av yakalama/çarpışma anlarında ekran-uzayı tepkisi verir.
    /// </summary>
    public class PostProcessSetup : MonoBehaviour
    {
        private float crashFlash;
        private float impactFlash;
        private float strikePulse;
        private float boostAmount;
        private float thermalAmount;

#if UNITY_RENDER_PIPELINE_UNIVERSAL || UNITY_6000_0_OR_NEWER
        private Volume volume;
        private VolumeProfile profile;
        private Vignette vignette;
        private Bloom bloom;
        private ColorAdjustments colorAdj;
        private WhiteBalance wb;
        private ChromaticAberration chromatic;
#endif

        public void Init(Camera cam)
        {
#if UNITY_RENDER_PIPELINE_UNIVERSAL || UNITY_6000_0_OR_NEWER
            if (GraphicsSettings.currentRenderPipeline == null) return;

            if (cam != null)
            {
                var camData = cam.GetComponent<UniversalAdditionalCameraData>();
                if (camData == null) camData = cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
                camData.renderPostProcessing = true;
                camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                camData.antialiasingQuality = AntialiasingQuality.High;
            }

            volume = gameObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            volume.profile = profile;

            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);

            bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(1.06f);
            bloom.intensity.Override(0.36f);
            bloom.scatter.Override(0.68f);

            vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.18f);
            vignette.smoothness.Override(0.46f);
            vignette.color.Override(new Color(0.02f, 0.03f, 0.04f));

            colorAdj = profile.Add<ColorAdjustments>(true);
            colorAdj.postExposure.Override(0.14f);
            colorAdj.contrast.Override(13f);
            colorAdj.saturation.Override(9f);

            wb = profile.Add<WhiteBalance>(true);
            wb.temperature.Override(4f);
            wb.tint.Override(1f);

            // Doğal sıcak ışıklar / hafif serin gölgeler (sinematik derinlik)
            var smh = profile.Add<ShadowsMidtonesHighlights>(true);
            smh.shadows.Override(new Vector4(0.95f, 0.97f, 1.03f, 0f));
            smh.midtones.Override(new Vector4(1.0f, 1.0f, 1.0f, 0f));
            smh.highlights.Override(new Vector4(1.05f, 1.02f, 0.96f, 0f));

            chromatic = profile.Add<ChromaticAberration>(true);
            chromatic.intensity.Override(0.0f);
#endif
        }

        public void FlashCrash()
        {
            crashFlash = 1f;
        }

        public void TriggerImpactFlash(float strength = 0.7f)
        {
            impactFlash = Mathf.Max(impactFlash, Mathf.Clamp01(strength));
        }

        public void SetStrikePulse(float pulse)
        {
            strikePulse = Mathf.Max(strikePulse, Mathf.Clamp01(pulse));
        }

        public void Tick(float dt, bool boosting, bool striking = false, float viperVision = 0f, bool photoMode = false, bool inTunnel = false, float photoExposureOffset = 0f)
        {
            boostAmount = Mathf.Lerp(boostAmount, boosting ? 1f : 0f, 1f - Mathf.Exp(-8f * dt));
            strikePulse = Mathf.Lerp(strikePulse, striking ? 1f : 0f, 1f - Mathf.Exp(-14f * dt));
            thermalAmount = Mathf.Lerp(thermalAmount, Mathf.Clamp01(viperVision), 1f - Mathf.Exp(-9f * dt));
            impactFlash = Mathf.MoveTowards(impactFlash, 0f, dt * 3.8f);
            crashFlash = Mathf.MoveTowards(crashFlash, 0f, dt * 2.2f);

#if UNITY_RENDER_PIPELINE_UNIVERSAL || UNITY_6000_0_OR_NEWER
            if (vignette != null)
            {
                float photoVig = photoMode ? 0.22f : 0f;
                float caveVig = inTunnel ? 0.28f : 0f;
                float v = 0.18f + photoVig + caveVig + boostAmount * 0.12f + strikePulse * 0.10f + impactFlash * 0.08f + thermalAmount * 0.16f + crashFlash * 0.30f;
                vignette.intensity.Override(v);
                Color baseCol = new Color(0.02f, 0.03f, 0.04f);
                Color thermalCol = new Color(0.10f, 0.04f, 0.28f);
                Color hitCol = new Color(0.85f, 0.72f, 0.25f);
                Color hurtCol = new Color(0.55f, 0.05f, 0.03f);
                Color targetCol = Color.Lerp(baseCol, thermalCol, thermalAmount);
                targetCol = Color.Lerp(targetCol, hitCol, impactFlash * 0.35f);
                targetCol = Color.Lerp(targetCol, hurtCol, crashFlash);
                vignette.color.Override(targetCol);
            }
            if (bloom != null)
            {
                bloom.intensity.Override(0.36f + boostAmount * 0.12f + strikePulse * 0.14f + impactFlash * 0.28f + thermalAmount * 0.55f + crashFlash * 0.32f);
            }
            if (colorAdj != null)
            {
                float caveExp = inTunnel ? -0.25f : 0f;
                colorAdj.postExposure.Override(0.14f + caveExp + (photoMode ? photoExposureOffset : 0f) + boostAmount * 0.06f + impactFlash * 0.16f + thermalAmount * 0.22f - crashFlash * 0.12f);
                colorAdj.colorFilter.Override(Color.Lerp(Color.white, GameSettings.Current.GetWorldFilterColor(), thermalAmount));
            }
            if (wb != null)
            {
                wb.temperature.Override(Mathf.Lerp(4f, -58f, thermalAmount));
            }
            if (chromatic != null)
            {
                float ca = boostAmount * 0.05f + strikePulse * 0.18f + impactFlash * 0.24f + thermalAmount * 0.12f + crashFlash * 0.38f;
                chromatic.intensity.Override(Mathf.Clamp01(ca));
            }
#endif
        }

        private void OnDestroy()
        {
#if UNITY_RENDER_PIPELINE_UNIVERSAL || UNITY_6000_0_OR_NEWER
            if (profile != null) Destroy(profile);
#endif
        }
    }
}
