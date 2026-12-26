using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Snake3D
{
    /// <summary>
    /// Her 6 avda yeni av kademesi / biyom atmosferi (geniş haritada yön anıtlarının
    /// uzaktan seçilebilmesi için dengeli sis) ve devriye gezen dikenli tehlike küreleri.
    /// </summary>
    public class Levels : MonoBehaviour
    {
        private const int PreyPerLevel = 6;
        private const int MaxHazards = 8;
        private const float WarmUp = 2f;

        public string CurrentBiomeName { get; private set; }
        public string CurrentBiomeKey { get; private set; } = "forest";
        public int CurrentLevelNumber { get { return level + 1; } }

        private class Hazard
        {
            public Transform t;
            public Transform warnRing;
            public Vector3 center, axis;
            public float age;
        }

        private struct BiomePreset
        {
            public string name;
            public string groundKey;
            public Color groundTint;
            public Color borderAccent;
            public float borderEmission;
            public bool emissiveGround;
            public Color particleColor;
            public EnvironmentManager.Atmosphere atmosphere;
        }

        private static readonly BiomePreset[] Biomes =
        {
            new BiomePreset
            {
                name = "Orman",
                groundKey = "forest",
                groundTint = new Color(0.95f, 1.0f, 0.92f),
                borderAccent = new Color(0.24f, 0.92f, 0.65f),
                borderEmission = 1.2f,
                emissiveGround = false,
                particleColor = new Color(0.88f, 0.98f, 0.58f),
                atmosphere = new EnvironmentManager.Atmosphere
                {
                    skyResource = "Skyboxes/sky_forest",
                    sunEuler = new Vector3(44f, -38f, 0f),
                    sunColor = new Color(1.0f, 0.92f, 0.78f),
                    sunIntensity = 1.35f,
                    ambientColor = new Color(0.30f, 0.36f, 0.30f),
                    fogColor = new Color(0.45f, 0.52f, 0.44f),
                    fogDensity = 0.0026f,
                    skyExposure = 1.05f,
                    fallbackTop = new Color(0.14f, 0.25f, 0.34f),
                    fallbackHorizon = new Color(0.45f, 0.52f, 0.44f)
                }
            },
            new BiomePreset
            {
                name = "Çöl",
                groundKey = "desert",
                groundTint = new Color(1.0f, 0.93f, 0.80f),
                borderAccent = new Color(1.0f, 0.72f, 0.22f),
                borderEmission = 1.35f,
                emissiveGround = false,
                particleColor = new Color(0.95f, 0.78f, 0.48f),
                atmosphere = new EnvironmentManager.Atmosphere
                {
                    skyResource = "Skyboxes/sky_desert",
                    sunEuler = new Vector3(52f, -120f, 0f),
                    sunColor = new Color(1.0f, 0.86f, 0.66f),
                    sunIntensity = 1.65f,
                    ambientColor = new Color(0.46f, 0.38f, 0.28f),
                    fogColor = new Color(0.84f, 0.66f, 0.44f),
                    fogDensity = 0.0024f,
                    skyExposure = 1.1f,
                    fallbackTop = new Color(0.24f, 0.44f, 0.72f),
                    fallbackHorizon = new Color(0.84f, 0.66f, 0.44f)
                }
            },
            new BiomePreset
            {
                name = "Buzul",
                groundKey = "ice",
                groundTint = new Color(0.92f, 0.96f, 1.0f),
                borderAccent = new Color(0.45f, 0.86f, 1.0f),
                borderEmission = 1.4f,
                emissiveGround = false,
                particleColor = new Color(0.90f, 0.96f, 1.0f),
                atmosphere = new EnvironmentManager.Atmosphere
                {
                    skyResource = "Skyboxes/sky_ice",
                    sunEuler = new Vector3(36f, 45f, 0f),
                    sunColor = new Color(0.88f, 0.94f, 1.0f),
                    sunIntensity = 1.25f,
                    ambientColor = new Color(0.42f, 0.50f, 0.62f),
                    fogColor = new Color(0.74f, 0.84f, 0.94f),
                    fogDensity = 0.0029f,
                    skyExposure = 1.0f,
                    fallbackTop = new Color(0.28f, 0.46f, 0.70f),
                    fallbackHorizon = new Color(0.74f, 0.84f, 0.94f)
                }
            },
            new BiomePreset
            {
                name = "Volkan",
                groundKey = "lava",
                groundTint = new Color(0.95f, 0.90f, 0.88f),
                borderAccent = new Color(1.0f, 0.34f, 0.08f),
                borderEmission = 2.0f,
                emissiveGround = true,
                particleColor = new Color(1.0f, 0.42f, 0.12f),
                atmosphere = new EnvironmentManager.Atmosphere
                {
                    skyResource = "Skyboxes/sky_lava",
                    sunEuler = new Vector3(26f, -155f, 0f),
                    sunColor = new Color(1.0f, 0.55f, 0.32f),
                    sunIntensity = 1.35f,
                    ambientColor = new Color(0.32f, 0.15f, 0.12f),
                    fogColor = new Color(0.42f, 0.18f, 0.10f),
                    fogDensity = 0.0036f,
                    skyExposure = 0.85f,
                    fallbackTop = new Color(0.14f, 0.06f, 0.09f),
                    fallbackHorizon = new Color(0.62f, 0.22f, 0.10f)
                }
            }
        };

        private readonly List<Hazard> hazards = new List<Hazard>();
        private ArenaBuilder arena;
        private EnvironmentManager env;
        private ParticleFX fx;
        private GameObject customHazardPrefab;

        private Mesh hazardSpikeMesh;
        private Material hazardShellMat, hazardCoreMat, warnRingMat;
        private int eaten, level;
        private float bannerTimer;

        public void Init(ArenaBuilder arenaRef, EnvironmentManager envRef, ParticleFX fxRef, GameObject hazardPrefab = null)
        {
            arena = arenaRef;
            env = envRef;
            fx = fxRef;
            customHazardPrefab = hazardPrefab;

            hazardSpikeMesh = VisualFactory.CreateIcosphereMesh("SpikedHazardMesh", 0.56f, 3, 0.04f, 0.16f, 9);
            hazardShellMat = VisualFactory.CreatePBRMaterial("Textures/Rock/rock", new Color(0.24f, 0.22f, 0.26f), 0.55f, 0.65f, 1.3f, Vector2.one, new Color(1f, 0.18f, 0.06f), 0.35f);
            hazardCoreMat = VisualFactory.CreateMaterial(new Color(1f, 0.24f, 0.08f), 2.4f, 0.85f);
            warnRingMat = VisualFactory.CreateMaterial(new Color(1f, 0.30f, 0.12f), 1.6f, 0.4f);

            CurrentBiomeName = Biomes[0].name;
        }

        public void ResetLevels()
        {
            eaten = 0;
            level = 0;
            bannerTimer = 0f;
            foreach (var h in hazards) h.t.gameObject.SetActive(false);
            ApplyTheme(true);
        }

        public void OnFood(Vector3 head)
        {
            if (++eaten % PreyPerLevel != 0) return;
            level++;
            bannerTimer = 2.8f;
            ApplyTheme(false);
            if (level <= MaxHazards) Spawn(level - 1, head);
        }

        public bool Tick(float dt, Vector3 head)
        {
            if (bannerTimer > 0f) bannerTimer -= dt;
            foreach (var h in hazards)
            {
                if (!h.t.gameObject.activeSelf) continue;
                h.age += dt;
                Vector3 hp = h.center + h.axis * (Mathf.Sin(h.age * 1.05f) * 9f);
                float gy = arena != null ? arena.GetHeightAt(hp.x, hp.z) : 0f;
                Vector3 gn = arena != null ? arena.GetNormalAt(hp.x, hp.z) : Vector3.up;
                h.t.position = new Vector3(hp.x, gy + 0.85f, hp.z);
                Transform visual = h.t.GetChild(0);
                visual.Rotate(38f * dt, 85f * dt, 18f * dt);

                bool safe = h.age < WarmUp;
                if (safe)
                {
                    float blink = Mathf.Repeat(h.age * 4f, 1f);
                    float s = blink < 0.5f ? 0.62f : 0.92f;
                    visual.localScale = Vector3.one * s;
                    if (h.warnRing != null)
                    {
                        h.warnRing.gameObject.SetActive(true);
                        h.warnRing.localPosition = new Vector3(0f, -0.78f, 0f);
                        h.warnRing.rotation = Quaternion.FromToRotation(Vector3.up, gn);
                        float rs = Mathf.Lerp(0.8f, 1.45f, blink);
                        h.warnRing.localScale = new Vector3(rs, 0.02f, rs);
                    }
                }
                else
                {
                    visual.localScale = Vector3.one;
                    if (h.warnRing != null) h.warnRing.gameObject.SetActive(false);
                }

                Vector3 d = h.t.position - head;
                d.y = 0f;
                if (!safe && d.sqrMagnitude < 1.18f * 1.18f) return true;
            }
            return false;
        }

        private void Spawn(int index, Vector3 head)
        {
            if (index >= hazards.Count)
            {
                var root = new GameObject("Hazard").transform;
                root.SetParent(transform, false);

                var visual = new GameObject("Visual").transform;
                visual.SetParent(root, false);

                var custom = VisualFactory.InstantiateNormalizedModel(null, visual, 1.35f, false, null, customHazardPrefab);
                if (custom == null)
                {
                    var shell = new GameObject("ObsidianSpikes");
                    shell.transform.SetParent(visual, false);
                    shell.AddComponent<MeshFilter>().sharedMesh = hazardSpikeMesh;
                    var mr = shell.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = hazardShellMat;
                    mr.shadowCastingMode = ShadowCastingMode.On;
                    mr.receiveShadows = true;

                    var core = VisualFactory.Part(PrimitiveType.Sphere, "MagmaCore", visual, Vector3.zero, Vector3.one * 0.72f, hazardCoreMat);
                    core.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                }

                var warn = VisualFactory.Part(PrimitiveType.Cylinder, "WarnRing", root, new Vector3(0f, -0.58f, 0f), new Vector3(1.2f, 0.015f, 1.2f), warnRingMat);
                warn.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

                var glow = root.gameObject.AddComponent<Light>();
                glow.type = LightType.Point;
                glow.color = new Color(1f, 0.28f, 0.1f);
                glow.range = 4.6f;
                glow.intensity = 1.6f;

                hazards.Add(new Hazard { t = root, warnRing = warn.transform });
            }

            var h = hazards[index];
            float range = arena.HalfSize - 16f;
            for (int i = 0; i < 24; i++)
            {
                float cx = Random.Range(-range, range);
                float cz = Random.Range(-range, range);
                Vector3 candidate = new Vector3(cx, arena.GetHeightAt(cx, cz) + 0.85f, cz);
                if (!arena.IsBlocked(candidate, 1.8f) && (candidate - head).sqrMagnitude > 400f)
                {
                    h.center = candidate;
                    break;
                }
                h.center = candidate;
            }
            h.axis = index % 2 == 0 ? Vector3.right : Vector3.forward;
            h.age = 0f;
            h.t.position = h.center;
            h.t.gameObject.SetActive(true);
        }

        private void ApplyTheme(bool instant)
        {
            var preset = Biomes[level % Biomes.Length];
            CurrentBiomeName = preset.name;
            CurrentBiomeKey = preset.groundKey;
            arena.ApplyBiome(preset.groundKey, preset.groundTint, preset.borderAccent, preset.borderEmission, preset.emissiveGround);
            if (env != null) env.Apply(preset.atmosphere, instant);
            if (fx != null) fx.SetBiomeAtmosphere(preset.particleColor, preset.groundKey == "lava");
        }

        public float BannerAlpha
        {
            get
            {
                if (bannerTimer <= 0f) return 0f;
                float fadeIn = Mathf.Clamp01((2.8f - bannerTimer) / 0.35f);
                float fadeOut = Mathf.Clamp01(bannerTimer / 0.65f);
                return Mathf.Min(fadeIn, fadeOut);
            }
        }

        private void OnDestroy()
        {
            if (hazardSpikeMesh != null) Destroy(hazardSpikeMesh);
            if (hazardShellMat != null) Destroy(hazardShellMat);
            if (hazardCoreMat != null) Destroy(hazardCoreMat);
            if (warnRingMat != null) Destroy(warnRingMat);
        }
    }
}
