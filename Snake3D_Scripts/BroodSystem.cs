using System;
using System.Collections.Generic;
using UnityEngine;

namespace Snake3D
{
    /// <summary>
    /// Olgun yılanın Ana Yuva'da yumurtadan çıkarabildiği 3 yavru yılan (Broodling).
    /// Yuvayı korurken çakal hırsızlığını %75 yavaşlatır; eşlik modunda yakındaki avları işaretler.
    /// </summary>
    public class BroodSystem : MonoBehaviour
    {
        public const int MaxBroodlings = 3;

        private class BroodUnit
        {
            public bool active;
            public float recoverTimer;
            public Vector3 pos;
            public Vector3 dir;
            public float clock;
            public Transform root;
            public Transform[] segments;
        }

        public int ActiveCount
        {
            get
            {
                int c = 0;
                for (int i = 0; i < units.Length; i++) if (units[i] != null && units[i].active) c++;
                return c;
            }
        }
        public bool EscortMode { get; private set; }
        public bool HasBroodPing { get { return BroodPingTimer > 0f; } }
        public Vector3 BroodPingPos { get; private set; }
        public float BroodPingTimer { get; private set; }

        private readonly BroodUnit[] units = new BroodUnit[MaxBroodlings];
        private ArenaBuilder arena;
        private Material bodyMat, eyeMat;
        private float pingCooldown = 4f;

        public void Init(ArenaBuilder arenaRef)
        {
            arena = arenaRef;
            bodyMat = VisualFactory.CreateMaterial(new Color(0.86f, 0.90f, 0.84f), 0.12f, 0.72f, 0.1f);
            eyeMat = VisualFactory.CreateMaterial(new Color(0.95f, 0.65f, 0.10f), 0.3f, 0.95f, 0.1f);

            for (int i = 0; i < MaxBroodlings; i++)
            {
                var root = new GameObject("Broodling_" + i).transform;
                root.SetParent(transform, false);
                VisualFactory.Part(PrimitiveType.Sphere, "Head", root, new Vector3(0f, 0.18f, 0.18f), new Vector3(0.32f, 0.22f, 0.42f), bodyMat);
                VisualFactory.Part(PrimitiveType.Sphere, "EyeL", root, new Vector3(-0.11f, 0.23f, 0.28f), Vector3.one * 0.06f, eyeMat);
                VisualFactory.Part(PrimitiveType.Sphere, "EyeR", root, new Vector3(0.11f, 0.23f, 0.28f), Vector3.one * 0.06f, eyeMat);

                var segs = new Transform[3];
                for (int s = 0; s < 3; s++)
                {
                    float sc = Mathf.Lerp(0.24f, 0.12f, s / 2f);
                    segs[s] = VisualFactory.Part(PrimitiveType.Sphere, "Seg_" + s, root,
                        new Vector3(0f, 0.14f, -0.18f - s * 0.26f), new Vector3(sc, sc * 0.82f, sc * 1.2f), bodyMat).transform;
                }
                root.gameObject.SetActive(false);
                units[i] = new BroodUnit { root = root, segments = segs, dir = Vector3.forward };
            }
        }

        public void ResetBrood()
        {
            EscortMode = false;
            BroodPingTimer = 0f;
            pingCooldown = 4f;
            for (int i = 0; i < units.Length; i++)
            {
                if (units[i] == null) continue;
                units[i].active = false;
                units[i].recoverTimer = 0f;
                if (units[i].root != null) units[i].root.gameObject.SetActive(false);
            }
        }

        public bool TryHatch(Vector3 denPos)
        {
            for (int i = 0; i < units.Length; i++)
            {
                if (units[i] != null && !units[i].active)
                {
                    float ang = i * 2.1f;
                    Vector3 sp = denPos + new Vector3(Mathf.Cos(ang) * 3.8f, 0f, Mathf.Sin(ang) * 3.8f);
                    if (arena != null) sp.y = arena.GetHeightAt(sp.x, sp.z);
                    units[i].pos = sp;
                    units[i].active = true;
                    units[i].recoverTimer = 0f;
                    units[i].clock = i * 1.7f;
                    units[i].root.position = sp;
                    units[i].root.gameObject.SetActive(true);
                    return true;
                }
            }
            return false;
        }

        public string ToggleMode()
        {
            EscortMode = !EscortMode;
            return EscortMode ? "YAVRU: İZ SÜRÜYOR" : "YAVRU: YUVAYI KORUYOR";
        }

        /// <summary>Yuvada bekleyen yavrular çakal hırsızlığını %75 yavaşlatır.</summary>
        public float GetDenTheftSlowdown()
        {
            if (EscortMode) return 1f;
            return ActiveCount > 0 ? 0.25f : 1f;
        }

        public void Tick(
            float dt,
            Vector3 playerPos,
            Vector3 playerFwd,
            Vector3 denPos,
            bool hasDen,
            IReadOnlyList<PreyAI> prey,
            IReadOnlyList<PredatorAI> predators,
            Action<string> onBanner)
        {
            if (BroodPingTimer > 0f) BroodPingTimer = Mathf.Max(0f, BroodPingTimer - dt);
            if (pingCooldown > 0f) pingCooldown = Mathf.Max(0f, pingCooldown - dt);

            Vector3 right = Vector3.Cross(Vector3.up, playerFwd.sqrMagnitude > 0.01f ? playerFwd.normalized : Vector3.forward);

            for (int i = 0; i < units.Length; i++)
            {
                var u = units[i];
                if (u == null || !u.active) continue;
                u.clock += dt;

                bool recovering = u.recoverTimer > 0f;
                if (recovering) u.recoverTimer = Mathf.Max(0f, u.recoverTimer - dt);

                Vector3 target;
                float spd;
                if (EscortMode && !recovering)
                {
                    float side = (i - 1) * 2.2f;
                    target = playerPos - playerFwd * (2.8f + i * 1.1f) + right * side;
                    spd = 9.2f;

                    // Yırtıcı çok yaklaşırsa yavru yuvaya kaçar!
                    if (predators != null && hasDen)
                    {
                        for (int pi = 0; pi < predators.Count; pi++)
                        {
                            var pr = predators[pi];
                            if (pr == null || !pr.Active || pr.CurrentState == PredatorAI.State.Retreat) continue;
                            if ((pr.Position - u.pos).sqrMagnitude < 4.5f * 4.5f)
                            {
                                u.recoverTimer = 18f;
                                if (onBanner != null) onBanner("⚠ YAVRU YUVAYA KAÇTI!");
                                break;
                            }
                        }
                    }

                    // 8 sn'de bir yakındaki avı işaretler.
                    if (pingCooldown <= 0f && prey != null)
                    {
                        float bestSq = 45f * 45f;
                        PreyAI found = null;
                        for (int qi = 0; qi < prey.Count; qi++)
                        {
                            if (!prey[qi].Alive || prey[qi].IsGrappled || prey[qi].IsSwallowing) continue;
                            float sq = (prey[qi].Position - playerPos).sqrMagnitude;
                            if (sq > 8f * 8f && sq < bestSq)
                            {
                                bestSq = sq;
                                found = prey[qi];
                            }
                        }
                        if (found != null)
                        {
                            BroodPingPos = found.Position;
                            BroodPingTimer = 3.5f;
                            pingCooldown = 8.0f;
                            if (onBanner != null) onBanner("YAVRU AV İZİ BULDU!");
                        }
                    }
                }
                else
                {
                    Vector3 anchor = hasDen ? denPos : playerPos;
                    float orbitR = 5.5f + i * 2.1f;
                    float ang = u.clock * (0.6f + i * 0.12f) + i * 2.1f;
                    target = anchor + new Vector3(Mathf.Cos(ang) * orbitR, 0f, Mathf.Sin(ang) * orbitR);
                    spd = 4.6f;
                }

                Vector3 d = target - u.pos;
                d.y = 0f;
                float dist = d.magnitude;
                if (dist > 0.2f)
                {
                    Vector3 want = d / dist;
                    u.dir = Vector3.Slerp(u.dir, want, 1f - Mathf.Exp(-7f * dt)).normalized;
                    float move = Mathf.Min(dist, spd * dt);
                    u.pos += u.dir * move;
                }
                if (arena != null) u.pos.y = arena.GetHeightAt(u.pos.x, u.pos.z);
                u.root.position = u.pos;
                if (u.dir.sqrMagnitude > 0.01f)
                    u.root.rotation = Quaternion.LookRotation(u.dir, Vector3.up);

                for (int s = 0; s < u.segments.Length; s++)
                {
                    float wave = Mathf.Sin(u.clock * 9f - s * 1.1f) * (0.06f + s * 0.03f);
                    u.segments[s].localPosition = new Vector3(wave, 0.14f, -0.18f - s * 0.26f);
                }
            }
        }

        private void OnDestroy()
        {
            if (bodyMat != null) Destroy(bodyMat);
            if (eyeMat != null) Destroy(eyeMat);
        }
    }
}
