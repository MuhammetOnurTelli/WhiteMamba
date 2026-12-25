using UnityEngine;
using UnityEngine.Rendering;
#if UNITY_RENDER_PIPELINE_UNIVERSAL || UNITY_6000_0_OR_NEWER
using UnityEngine.Rendering.Universal;
#endif

namespace Snake3D
{
    /// <summary>
    /// Çalışma zamanında URP Global Volume kurar: ACES Tonemapping, Bloom, Vignette ve Color Adjustments.
    /// Boost ve çarpışma anlarında dinamik sinematik tepki verir.
    /// </summary>
    public class PostProcessSetup : MonoBehaviour
    {
        private float crashFlash;
        private float boostAmount;

#if UNITY_RENDER_PIPELINE_UNIVERSAL || UNITY_6000_0_OR_NEWER
        private Volume volume;
        private VolumeProfile profile;
        private Vignette vignette;
        private Bloom bloom;
        private ColorAdjustments colorAdj;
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
            bloom.threshold.Override(1.08f);
            bloom.intensity.Override(0.35f);
            bloom.scatter.Override(0.65f);

            vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.20f);
            vignette.smoothness.Override(0.45f);
            vignette.color.Override(new Color(0.02f, 0.03f, 0.04f));

            colorAdj = profile.Add<ColorAdjustments>(true);
            colorAdj.postExposure.Override(0.12f);
            colorAdj.contrast.Override(12f);
            colorAdj.saturation.Override(8f);
#endif
        }

        public void FlashCrash()
        {
            crashFlash = 1f;
        }

        public void Tick(float dt, bool boosting)
        {
            boostAmount = Mathf.Lerp(boostAmount, boosting ? 1f : 0f, 1f - Mathf.Exp(-8f * dt));
            crashFlash = Mathf.MoveTowards(crashFlash, 0f, dt * 2.2f);

#if UNITY_RENDER_PIPELINE_UNIVERSAL || UNITY_6000_0_OR_NEWER
            if (vignette != null)
            {
                float v = 0.20f + boostAmount * 0.14f + crashFlash * 0.30f;
                vignette.intensity.Override(v);
                Color baseCol = new Color(0.02f, 0.03f, 0.04f);
                Color hurtCol = new Color(0.55f, 0.05f, 0.03f);
                vignette.color.Override(Color.Lerp(baseCol, hurtCol, crashFlash));
            }
            if (bloom != null)
            {
                bloom.intensity.Override(0.35f + boostAmount * 0.15f + crashFlash * 0.35f);
            }
            if (colorAdj != null)
            {
                colorAdj.postExposure.Override(0.12f + boostAmount * 0.08f - crashFlash * 0.12f);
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
