using UnityEngine;
using UnityEngine.Rendering;

namespace Snake3D
{
    /// <summary>
    /// Sıfır-GC titreşim/akustik yer halkaları (Vibration Pulses) ve Çukur Organı
    /// termal ayak izi havuzu (Pit-Organ Heat Footprints — yalnızca Viper Vision'da parlar).
    /// </summary>
    public class SensorySenseSystem : MonoBehaviour
    {
        private const int VibPoolSize = 18;
        private const int PrintPoolSize = 40;

        private class VibRing
        {
            public bool active;
            public float age;
            public float duration;
            public float maxRadius;
            public Transform t;
            public Renderer r;
        }

        private class HeatPrint
        {
            public bool active;
            public float age;
            public float duration;
            public Transform t;
            public Renderer r;
        }

        public bool HasUrgentVibration { get { return UrgentVibTimer > 0f; } }
        public Vector3 UrgentVibPos { get; private set; }
        public float UrgentVibTimer { get; private set; }

        private readonly VibRing[] vibs = new VibRing[VibPoolSize];
        private readonly HeatPrint[] prints = new HeatPrint[PrintPoolSize];
        private ArenaBuilder arena;
        private Material vibNormalMat, vibThreatMat, vibPlayerMat, printMat;
        private int nextVib;
        private int nextPrint;
        private Color cachedPrintColor;

        public void Init(ArenaBuilder arenaRef)
        {
            arena = arenaRef;
            vibNormalMat = VisualFactory.CreateMaterial(new Color(0.76f, 0.88f, 0.96f), 0.72f, 0.35f, 0f);
            vibThreatMat = VisualFactory.CreateMaterial(new Color(1.0f, 0.28f, 0.16f), 1.65f, 0.4f, 0f);
            vibPlayerMat = VisualFactory.CreateMaterial(new Color(0.38f, 0.96f, 0.78f), 1.15f, 0.4f, 0f);
            printMat = VisualFactory.CreateMaterial(new Color(1.0f, 0.44f, 0.08f), 2.1f, 0.5f, 0f);
            cachedPrintColor = new Color(1.0f, 0.44f, 0.08f);

            for (int i = 0; i < VibPoolSize; i++)
            {
                var go = VisualFactory.Part(PrimitiveType.Cylinder, "VibRing_" + i, transform, Vector3.zero, new Vector3(1f, 0.015f, 1f), vibNormalMat);
                var rr = go.GetComponent<Renderer>();
                rr.shadowCastingMode = ShadowCastingMode.Off;
                rr.receiveShadows = false;
                go.SetActive(false);
                vibs[i] = new VibRing { t = go.transform, r = rr };
            }

            for (int i = 0; i < PrintPoolSize; i++)
            {
                var go = VisualFactory.Part(PrimitiveType.Sphere, "HeatPrint_" + i, transform, Vector3.zero, new Vector3(0.42f, 0.06f, 0.54f), printMat);
                var rr = go.GetComponent<Renderer>();
                rr.shadowCastingMode = ShadowCastingMode.Off;
                rr.receiveShadows = false;
                go.SetActive(false);
                prints[i] = new HeatPrint { t = go.transform, r = rr };
            }
        }

        public void ResetAll()
        {
            UrgentVibTimer = 0f;
            for (int i = 0; i < VibPoolSize; i++)
                if (vibs[i] != null && vibs[i].t != null) { vibs[i].active = false; vibs[i].t.gameObject.SetActive(false); }
            for (int i = 0; i < PrintPoolSize; i++)
                if (prints[i] != null && prints[i].t != null) { prints[i].active = false; prints[i].t.gameObject.SetActive(false); }
        }

        public void EmitVibration(Vector3 pos, float maxRadius = 8.5f, bool urgentThreat = false, bool playerOrigin = false)
        {
            var v = vibs[nextVib];
            nextVib = (nextVib + 1) % VibPoolSize;
            if (v == null || v.t == null) return;

            float gy = arena != null ? arena.GetHeightAt(pos.x, pos.z) : 0f;
            Vector3 gn = arena != null ? arena.GetNormalAt(pos.x, pos.z) : Vector3.up;
            v.active = true;
            v.age = 0f;
            v.duration = urgentThreat ? 0.95f : 0.85f;
            v.maxRadius = Mathf.Clamp(maxRadius, 3f, 22f);
            v.r.sharedMaterial = playerOrigin ? vibPlayerMat : (urgentThreat ? vibThreatMat : vibNormalMat);
            v.t.position = new Vector3(pos.x, gy + 0.08f, pos.z);
            v.t.rotation = Quaternion.FromToRotation(Vector3.up, gn);
            v.t.localScale = new Vector3(0.6f, 0.015f, 0.6f);
            v.t.gameObject.SetActive(true);

            if (urgentThreat)
            {
                UrgentVibPos = pos;
                UrgentVibTimer = 1.6f;
            }
        }

        public void EmitThermalFootprint(Vector3 pos, float duration = 9.0f)
        {
            var p = prints[nextPrint];
            nextPrint = (nextPrint + 1) % PrintPoolSize;
            if (p == null || p.t == null) return;

            float gy = arena != null ? arena.GetHeightAt(pos.x, pos.z) : 0f;
            p.active = true;
            p.age = 0f;
            p.duration = Mathf.Clamp(duration, 3f, 22f);
            p.t.position = new Vector3(pos.x, gy + 0.09f, pos.z);
            p.t.localScale = new Vector3(0.45f, 0.06f, 0.56f);
        }

        public void Tick(float dt, bool viperVisionActive)
        {
            if (UrgentVibTimer > 0f) UrgentVibTimer = Mathf.Max(0f, UrgentVibTimer - dt);

            for (int i = 0; i < VibPoolSize; i++)
            {
                var v = vibs[i];
                if (v == null || !v.active) continue;
                v.age += dt;
                if (v.age >= v.duration)
                {
                    v.active = false;
                    v.t.gameObject.SetActive(false);
                    continue;
                }
                float u = v.age / v.duration;
                float r = Mathf.Lerp(0.6f, v.maxRadius, u);
                float thick = Mathf.Lerp(0.022f, 0.004f, u);
                v.t.localScale = new Vector3(r, thick, r);
            }

            if (viperVisionActive && printMat != null)
            {
                Color targetCol = GameSettings.Current.GetPreyThermalColor();
                if (targetCol != cachedPrintColor)
                {
                    cachedPrintColor = targetCol;
                    if (printMat.HasProperty("_BaseColor")) printMat.SetColor("_BaseColor", targetCol * 0.45f);
                    if (printMat.HasProperty("_EmissionColor"))
                    {
                        printMat.EnableKeyword("_EMISSION");
                        printMat.SetColor("_EmissionColor", targetCol);
                    }
                }
            }

            for (int i = 0; i < PrintPoolSize; i++)
            {
                var p = prints[i];
                if (p == null || !p.active) continue;
                p.age += dt;
                if (p.age >= p.duration)
                {
                    p.active = false;
                    p.t.gameObject.SetActive(false);
                    continue;
                }
                p.t.gameObject.SetActive(viperVisionActive);
                if (viperVisionActive)
                {
                    float fade = 1f - (p.age / p.duration);
                    p.t.localScale = new Vector3(0.45f * fade, 0.06f, 0.56f * fade);
                }
            }
        }

        private void OnDestroy()
        {
            Material[] all = { vibNormalMat, vibThreatMat, vibPlayerMat, printMat };
            foreach (var m in all) if (m != null) Destroy(m);
        }
    }
}
