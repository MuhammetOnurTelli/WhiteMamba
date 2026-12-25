using System.Collections.Generic;
using UnityEngine;

namespace Snake3D
{
    /// <summary>
    /// Sürekli hareket, boost, yol geçmişi ile kesintisiz organik gövde takibi ve çarpışma.
    /// Çarpışmalar matematiksel olarak korunur; görsel artık gerçekçi PBR tüp gövde ve yontulmuş engerek başıdır.
    /// </summary>
    public class SnakeController : MonoBehaviour
    {
        [Header("Hareket")]
        public float baseSpeed = 7f;
        public float speedPerSegment = 0.06f;
        public float maxSpeed = 11f;
        public float turnSpeed = 170f;
        public float turnResponse = 12f;

        [Header("Boost")]
        public float boostMultiplier = 1.6f;
        public float boostDrain = 0.45f;
        public float boostRegen = 0.2f;

        [Header("Gövde")]
        public float segmentSpacing = 0.55f;
        public float headRadius = 0.45f;
        public float bodyDiameter = 0.85f;
        public int startSegments = 6;
        public int neckSegmentsToSkip = 4;
        public int maxSegments = 300;

        public Transform Head { get; private set; }
        public Vector3 Forward { get; private set; }
        public Vector3 TailPosition { get; private set; }
        public float Stamina { get; private set; }
        public float SmoothedTurn { get; private set; }
        public bool Boosting { get; private set; }
        public int Length { get { return activeCount + 1; } }

        private const float HeadHeight = 0.46f;
        private const float SampleStep = 0.1f;
        private const float MaxSubStep = 1f / 120f;

        private ArenaBuilder arena;
        private GameObject headModelPrefab;
        private SnakeBodyMesh bodyMesh;
        private SnakeHeadMesh headMesh;

        private Vector3[] path;
        private int newest;

        // Mantıksal omurga noktaları (tünellemesiz çarpışma & IsNear için)
        private readonly List<Vector3> spinePoints = new List<Vector3>();
        private readonly List<float> spineRadii = new List<float>();
        private readonly List<float> bornAt = new List<float>();
        private readonly float[] waves = { -10f, -10f, -10f, -10f };

        private int nextWave;
        private int activeCount;
        private float heading;
        private float clock;
        private float bonusBoostTime;
        private float displayLength;
        private float targetMouthOpen;
        private bool exhausted;

        private Material skinMat;
        private Texture2D[] fallbackTextures;

        public void Init(ArenaBuilder arenaRef, GameObject customHead)
        {
            arena = arenaRef;
            headModelPrefab = customHead;
            int capacity = Mathf.CeilToInt((maxSegments + 2) * segmentSpacing / SampleStep) + 12;
            path = new Vector3[capacity];

            skinMat = SnakeSkin.CreateSnakeMaterial(out fallbackTextures);
            BuildHead();

            var bodyGo = new GameObject("SnakeBody");
            bodyGo.transform.SetParent(transform, false);
            bodyMesh = bodyGo.AddComponent<SnakeBodyMesh>();
            bodyMesh.Init(skinMat, Mathf.Min(maxSegments * segmentSpacing, 75f));
        }

        private void BuildHead()
        {
            Head = new GameObject("SnakeHead").transform;
            Head.SetParent(transform, false);
            var visual = new GameObject("Visual").transform;
            visual.SetParent(Head, false);

            if (headModelPrefab != null)
            {
                var custom = VisualFactory.InstantiateNormalizedModel(null, visual, 1.1f, false, null, headModelPrefab);
                if (custom != null) return;
            }

            headMesh = visual.gameObject.AddComponent<SnakeHeadMesh>();
            headMesh.Build(skinMat);
        }

        public void ResetSnake()
        {
            heading = 0f;
            Forward = Vector3.forward;
            SmoothedTurn = 0f;
            Stamina = 1f;
            exhausted = false;
            Boosting = false;
            bonusBoostTime = 0f;
            clock = 0f;
            targetMouthOpen = 0f;
            for (int i = 0; i < waves.Length; i++) waves[i] = -10f;

            Vector3 start = new Vector3(0f, HeadHeight, -4f);
            Head.position = start;
            Head.rotation = Quaternion.identity;

            newest = 0;
            for (int i = 0; i < path.Length; i++)
                path[(path.Length - i) % path.Length] = start + Vector3.back * (i * SampleStep);

            spinePoints.Clear();
            spineRadii.Clear();
            bornAt.Clear();
            activeCount = 0;
            Grow(startSegments);
            for (int i = 0; i < activeCount; i++) bornAt[i] = -10f;
            displayLength = activeCount * segmentSpacing;
            UpdateBody(0.016f);
        }

        public void Grow(int amount)
        {
            for (int n = 0; n < amount && activeCount < maxSegments; n++)
            {
                Vector3 seedPos = activeCount > 0 ? spinePoints[activeCount - 1] : Head.position;
                spinePoints.Add(seedPos);
                spineRadii.Add(bodyDiameter * 0.5f);
                bornAt.Add(clock);
                activeCount++;
            }
        }

        public void PlayEatWave()
        {
            waves[nextWave] = clock;
            nextWave = (nextWave + 1) % waves.Length;
        }

        public void GiveBonusBoost(float seconds)
        {
            bonusBoostTime = seconds;
            Stamina = 1f;
            exhausted = false;
        }

        /// <summary>Yem yaklaşırken çenenin doğal biçimde açılması için en yakın yem pozisyonunu bildirir.</summary>
        public void UpdateMouthForFood(Vector3 foodPos)
        {
            Vector3 d = foodPos - Head.position;
            d.y = 0f;
            float dist = d.magnitude;
            if (dist < 4.5f && Vector3.Dot(Forward, d.normalized) > 0.35f)
                targetMouthOpen = Mathf.Clamp01(1f - (dist - 0.8f) / 3.7f);
            else
                targetMouthOpen = 0f;
        }

        /// <summary>Bir kare ilerletir. Çarpışma olursa false döner.</summary>
        public bool Tick(float dt, float turnInput, bool boostInput)
        {
            clock += dt;

            if (exhausted && !boostInput) exhausted = false;
            Boosting = boostInput && !exhausted && Stamina > 0f;
            if (Boosting)
            {
                Stamina = Mathf.Max(0f, Stamina - boostDrain * dt);
                if (Stamina <= 0f) exhausted = true;
            }
            else Stamina = Mathf.Min(1f, Stamina + boostRegen * dt);

            float speed = Mathf.Min(maxSpeed, baseSpeed + speedPerSegment * (activeCount - startSegments));
            if (Boosting) speed *= boostMultiplier;
            if (bonusBoostTime > 0f) { bonusBoostTime -= dt; speed *= 1.25f; }

            int steps = Mathf.Max(1, Mathf.CeilToInt(dt / MaxSubStep));
            float step = dt / steps;
            bool alive = true;
            for (int i = 0; i < steps && alive; i++)
            {
                SmoothedTurn = Mathf.Lerp(SmoothedTurn, turnInput, 1f - Mathf.Exp(-turnResponse * step));
                heading += SmoothedTurn * turnSpeed * step;
                Forward = Quaternion.Euler(0f, heading, 0f) * Vector3.forward;
                Head.position += Forward * (speed * step);
                RecordPath();
                alive = !HitsSomething();
            }

            // Canlı yatış (banking) + çok hafif nefes/sürünme baş salınımı
            float headLift = Mathf.Sin(clock * 6f) * 0.025f;
            Head.position = new Vector3(Head.position.x, HeadHeight + headLift, Head.position.z);
            Head.rotation = Quaternion.LookRotation(Forward, Vector3.up) * Quaternion.Euler(0f, 0f, -SmoothedTurn * 9f);

            UpdateBody(dt);
            if (headMesh != null) headMesh.UpdateAnimations(clock, dt, targetMouthOpen);
            return alive;
        }

        private void RecordPath()
        {
            Vector3 head = Head.position;
            float dist = Vector3.Distance(head, path[newest]);
            while (dist >= SampleStep)
            {
                Vector3 next = Vector3.MoveTowards(path[newest], head, SampleStep);
                newest = (newest + 1) % path.Length;
                path[newest] = next;
                dist -= SampleStep;
            }
        }

        private void UpdateBody(float dt)
        {
            Vector3 from = Head.position;
            int read = 0;
            float walked = 0f;

            for (int i = 0; i < activeCount; i++)
            {
                float target = (i + 1) * segmentSpacing;
                Vector3 pos = from;
                while (read < path.Length)
                {
                    Vector3 to = path[(newest - read + path.Length) % path.Length];
                    float len = Vector3.Distance(from, to);
                    if (walked + len >= target && len > 0.0001f)
                    {
                        pos = Vector3.Lerp(from, to, (target - walked) / len);
                        break;
                    }
                    walked += len;
                    from = to;
                    pos = to;
                    read++;
                }

                float t = activeCount > 1 ? (float)i / (activeCount - 1) : 0f;
                float size = bodyDiameter * Mathf.Lerp(1f, 0.45f, t * t);
                size *= Mathf.Clamp01((clock - bornAt[i]) / 0.25f);
                spinePoints[i] = pos;
                spineRadii[i] = size;
            }

            TailPosition = activeCount > 0 ? spinePoints[activeCount - 1] : Head.position - Forward;

            float targetLen = Mathf.Min(activeCount * segmentSpacing, 70f);
            displayLength = Mathf.Lerp(displayLength, targetLen, 1f - Mathf.Exp(-8f * dt));

            if (bodyMesh != null)
            {
                bodyMesh.Rebuild(
                    Head.position,
                    Forward,
                    path,
                    newest,
                    displayLength,
                    bodyDiameter * 0.47f,
                    clock,
                    waves);
            }
        }

        private bool HitsSomething()
        {
            Vector3 head = Head.position;
            if (arena != null && arena.IsBlocked(head, headRadius * 0.85f)) return true;

            for (int i = neckSegmentsToSkip; i < activeCount; i++)
            {
                if (clock - bornAt[i] < 0.5f) continue;
                float r = headRadius * 0.6f + spineRadii[i] * 0.35f;
                if ((spinePoints[i] - head).sqrMagnitude < r * r) return true;
            }
            return false;
        }

        /// <summary>Nokta yılana verilen mesafeden yakın mı? (yem yerleştirme için)</summary>
        public bool IsNear(Vector3 p, float distance)
        {
            float sq = distance * distance;
            if ((Head.position - p).sqrMagnitude < sq * 9f) return true;
            for (int i = 0; i < activeCount; i++)
                if ((spinePoints[i] - p).sqrMagnitude < sq) return true;
            return false;
        }

        private void OnDestroy()
        {
            if (skinMat != null) Destroy(skinMat);
            if (fallbackTextures != null)
                foreach (var t in fallbackTextures) if (t != null) Destroy(t);
        }
    }
}
