using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Snake3D
{
    public enum CarcassStage { Fresh, Scavenged, Bones }

    public enum WorldEventType
    {
        None,
        ValleyFog,
        WindGusts,
        FlashFlood,
        HeatShimmer
    }

    /// <summary>
    /// Havuzlanmış leş çürüme aşamaları (Taze -> Talan Edilmiş -> Kemik), kara leşçilleri (çakal/tilki),
    /// mevsimsel sürü göç dalgaları ve harita çapında dinamik dünya olayları.
    /// </summary>
    public class EcosystemEvents : MonoBehaviour
    {
        private const int CarcassPoolSize = 10;
        private const int ScavengerPoolSize = 4;

        private class CarcassUnit
        {
            public bool active;
            public Vector3 pos;
            public float age;
            public CarcassStage stage;
            public GameObject root;
            public GameObject freshVisual;
            public GameObject scavengedVisual;
            public GameObject bonesVisual;
        }

        private class ScavengerUnit
        {
            public bool active;
            public Vector3 pos;
            public Vector3 dir;
            public float speed;
            public float clock;
            public Transform root;
            public Transform[] legs;
        }

        public bool HasActiveCarcass { get; private set; }
        public Vector3 NearestCarcassPos { get; private set; }
        public bool MigrationActive { get; private set; }
        public Vector3 MigrationPos { get; private set; }
        public Vector3 MigrationDir { get; private set; }

        public WorldEventType ActiveEvent { get; private set; } = WorldEventType.None;
        public string EventLabel { get; private set; } = string.Empty;
        public float EventFogMultiplier { get; private set; } = 1f;
        public float EventWaterOffset { get; private set; }
        public float EventWindStrength { get; private set; }
        public float EventHeatFactor { get; private set; }

        private readonly CarcassUnit[] carcasses = new CarcassUnit[CarcassPoolSize];
        private readonly ScavengerUnit[] scavengers = new ScavengerUnit[ScavengerPoolSize];
        private ArenaBuilder arena;
        private Material meatMat, scavMat, boneMat, jackalMat, jackalAccentMat;
        private float migrationTimer;
        private float migrationDuration;
        private float eventTimer;
        private float eventDuration;
        private int nextCarcass;
        private Action<Vector3, Vector3> onSpawnMigration;
        private Action<string> onBanner;
        private Action onEventCue;

        public void Init(ArenaBuilder arenaRef, Action<Vector3, Vector3> spawnMigrationCb, Action<string> bannerCb, Action eventCueCb)
        {
            arena = arenaRef;
            onSpawnMigration = spawnMigrationCb;
            onBanner = bannerCb;
            onEventCue = eventCueCb;

            meatMat = VisualFactory.CreateMaterial(new Color(0.56f, 0.16f, 0.14f), 0f, 0.38f, 0f);
            scavMat = VisualFactory.CreateMaterial(new Color(0.38f, 0.22f, 0.18f), 0f, 0.24f, 0f);
            boneMat = VisualFactory.CreateMaterial(new Color(0.86f, 0.84f, 0.76f), 0f, 0.28f, 0f);
            jackalMat = VisualFactory.CreateMaterial(new Color(0.68f, 0.44f, 0.24f), 0f, 0.25f, 0f);
            jackalAccentMat = VisualFactory.CreateMaterial(new Color(0.88f, 0.78f, 0.62f), 0f, 0.22f, 0f);

            for (int i = 0; i < CarcassPoolSize; i++)
            {
                var root = new GameObject("Carcass_" + i);
                root.transform.SetParent(transform, false);

                var fresh = new GameObject("Fresh");
                fresh.transform.SetParent(root.transform, false);
                VisualFactory.Part(PrimitiveType.Sphere, "Body", fresh.transform, new Vector3(0f, 0.24f, 0f), new Vector3(0.95f, 0.42f, 1.25f), meatMat);

                var scav = new GameObject("Scavenged");
                scav.transform.SetParent(root.transform, false);
                VisualFactory.Part(PrimitiveType.Sphere, "Remains", scav.transform, new Vector3(0f, 0.16f, 0f), new Vector3(0.75f, 0.26f, 0.95f), scavMat);
                VisualFactory.Part(PrimitiveType.Cube, "Rib", scav.transform, new Vector3(0f, 0.28f, 0f), new Vector3(0.56f, 0.10f, 0.12f), boneMat);

                var bones = new GameObject("Bones");
                bones.transform.SetParent(root.transform, false);
                VisualFactory.Part(PrimitiveType.Cylinder, "Spine", bones.transform, new Vector3(0f, 0.08f, 0f), new Vector3(0.10f, 0.55f, 0.10f), boneMat)
                    .transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                VisualFactory.Part(PrimitiveType.Sphere, "Skull", bones.transform, new Vector3(0f, 0.14f, 0.56f), new Vector3(0.28f, 0.20f, 0.34f), boneMat);

                root.SetActive(false);
                carcasses[i] = new CarcassUnit
                {
                    root = root,
                    freshVisual = fresh,
                    scavengedVisual = scav,
                    bonesVisual = bones
                };
            }

            for (int i = 0; i < ScavengerPoolSize; i++)
            {
                var root = new GameObject("Jackal_" + i).transform;
                root.SetParent(transform, false);
                VisualFactory.Part(PrimitiveType.Sphere, "Body", root, new Vector3(0f, 0.44f, 0f), new Vector3(0.42f, 0.36f, 0.88f), jackalMat);
                VisualFactory.Part(PrimitiveType.Sphere, "Head", root, new Vector3(0f, 0.58f, 0.46f), new Vector3(0.28f, 0.24f, 0.34f), jackalMat);
                VisualFactory.Part(PrimitiveType.Capsule, "Tail", root, new Vector3(0f, 0.42f, -0.52f), new Vector3(0.10f, 0.28f, 0.10f), jackalAccentMat)
                    .transform.localRotation = Quaternion.Euler(-55f, 0f, 0f);

                var legs = new Transform[4];
                legs[0] = MakeLeg("FL", root, new Vector3(-0.14f, 0.22f, 0.26f), jackalAccentMat);
                legs[1] = MakeLeg("FR", root, new Vector3(0.14f, 0.22f, 0.26f), jackalAccentMat);
                legs[2] = MakeLeg("BL", root, new Vector3(-0.14f, 0.22f, -0.26f), jackalMat);
                legs[3] = MakeLeg("BR", root, new Vector3(0.14f, 0.22f, -0.26f), jackalMat);
                root.gameObject.SetActive(false);

                scavengers[i] = new ScavengerUnit
                {
                    root = root,
                    legs = legs,
                    dir = Vector3.forward,
                    speed = 6.2f
                };
            }

            ResetEvents();
        }

        private static Transform MakeLeg(string name, Transform parent, Vector3 pos, Material mat)
        {
            var p = new GameObject(name).transform;
            p.SetParent(parent, false);
            p.localPosition = pos;
            VisualFactory.Part(PrimitiveType.Capsule, "Mesh", p, new Vector3(0f, -0.10f, 0f), new Vector3(0.08f, 0.22f, 0.08f), mat);
            return p;
        }

        public void ResetEvents()
        {
            for (int i = 0; i < carcasses.Length; i++)
            {
                if (carcasses[i] != null && carcasses[i].root != null)
                {
                    carcasses[i].active = false;
                    carcasses[i].root.SetActive(false);
                }
            }
            for (int i = 0; i < scavengers.Length; i++)
            {
                if (scavengers[i] != null && scavengers[i].root != null)
                {
                    scavengers[i].active = false;
                    scavengers[i].root.gameObject.SetActive(false);
                }
            }

            HasActiveCarcass = false;
            MigrationActive = false;
            migrationTimer = UnityEngine.Random.Range(42f, 65f);
            migrationDuration = 0f;

            ActiveEvent = WorldEventType.None;
            EventLabel = string.Empty;
            EventFogMultiplier = 1f;
            EventWaterOffset = 0f;
            EventWindStrength = 0f;
            EventHeatFactor = 0f;
            eventTimer = UnityEngine.Random.Range(48f, 75f);
            eventDuration = 0f;
        }

        public void SpawnCarcass(Vector3 pos, float scale = 1f)
        {
            var c = carcasses[nextCarcass];
            nextCarcass = (nextCarcass + 1) % CarcassPoolSize;
            if (c == null || c.root == null) return;

            float gy = arena != null ? arena.GetHeightAt(pos.x, pos.z) : 0f;
            c.pos = new Vector3(pos.x, gy, pos.z);
            c.age = 0f;
            c.stage = CarcassStage.Fresh;
            c.active = true;
            c.root.transform.position = c.pos;
            c.root.transform.rotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
            c.root.transform.localScale = Vector3.one * Mathf.Clamp(scale, 0.7f, 1.4f);
            c.freshVisual.SetActive(true);
            c.scavengedVisual.SetActive(false);
            c.bonesVisual.SetActive(false);
            c.root.SetActive(true);

            // Boş bir leşçil çakalı leşin yakınına çağır.
            for (int i = 0; i < scavengers.Length; i++)
            {
                if (!scavengers[i].active)
                {
                    float ang = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                    Vector3 sp = c.pos + new Vector3(Mathf.Cos(ang) * 26f, 0f, Mathf.Sin(ang) * 26f);
                    sp.y = arena != null ? arena.GetHeightAt(sp.x, sp.z) : 0f;
                    scavengers[i].pos = sp;
                    scavengers[i].active = true;
                    scavengers[i].root.position = sp;
                    scavengers[i].root.gameObject.SetActive(true);
                    break;
                }
            }
        }

        public bool TryConsumeCarcass(Vector3 headPos, float radius, out float hungerRestore, out int bonusScore)
        {
            hungerRestore = 0f;
            bonusScore = 0;
            float rSq = radius * radius;
            for (int i = 0; i < carcasses.Length; i++)
            {
                var c = carcasses[i];
                if (c == null || !c.active || c.stage == CarcassStage.Bones) continue;
                float dx = c.pos.x - headPos.x;
                float dz = c.pos.z - headPos.z;
                if (dx * dx + dz * dz <= rSq)
                {
                    if (c.stage == CarcassStage.Fresh) { hungerRestore = 0.32f; bonusScore = 25; }
                    else { hungerRestore = 0.16f; bonusScore = 10; }
                    c.active = false;
                    c.root.SetActive(false);
                    return true;
                }
            }
            return false;
        }

        public void CycleWorldEvent()
        {
            int next = ((int)ActiveEvent + 1) % 5;
            StartWorldEvent((WorldEventType)next);
        }

        private void StartWorldEvent(WorldEventType type)
        {
            ActiveEvent = type;
            if (type == WorldEventType.None)
            {
                EventLabel = string.Empty;
                eventDuration = 0f;
                eventTimer = UnityEngine.Random.Range(65f, 95f);
                return;
            }
            eventDuration = UnityEngine.Random.Range(24f, 32f);
            eventTimer = UnityEngine.Random.Range(65f, 95f);
            switch (type)
            {
                case WorldEventType.ValleyFog: EventLabel = "DÜNYA OLAYI: YOĞUN VADİ SİSİ"; break;
                case WorldEventType.WindGusts: EventLabel = "DÜNYA OLAYI: ŞİDDETLİ RÜZGAR"; break;
                case WorldEventType.FlashFlood: EventLabel = "DÜNYA OLAYI: ANİ SEL & SU YÜKSELMESİ"; break;
                case WorldEventType.HeatShimmer: EventLabel = "DÜNYA OLAYI: KURAK SICAK DALGASI"; break;
            }
            if (onBanner != null) onBanner(EventLabel);
            if (onEventCue != null) onEventCue();
        }

        public void Tick(float dt, Vector3 playerPos, Vector3 denPos, bool hasDen)
        {
            // 1. Dünya olayları
            if (ActiveEvent != WorldEventType.None)
            {
                eventDuration -= dt;
                if (eventDuration <= 0f) StartWorldEvent(WorldEventType.None);
            }
            else
            {
                eventTimer -= dt;
                if (eventTimer <= 0f)
                {
                    int pick = UnityEngine.Random.Range(1, 5);
                    StartWorldEvent((WorldEventType)pick);
                }
            }

            float k = 1f - Mathf.Exp(-0.8f * dt);
            EventFogMultiplier = Mathf.Lerp(EventFogMultiplier, ActiveEvent == WorldEventType.ValleyFog ? 2.35f : 1f, k);
            EventWaterOffset = Mathf.Lerp(EventWaterOffset, ActiveEvent == WorldEventType.FlashFlood ? 0.92f : (ActiveEvent == WorldEventType.HeatShimmer ? -0.22f : 0f), k * 0.55f);
            EventWindStrength = Mathf.Lerp(EventWindStrength, ActiveEvent == WorldEventType.WindGusts ? 1f : 0f, k);
            EventHeatFactor = Mathf.Lerp(EventHeatFactor, ActiveEvent == WorldEventType.HeatShimmer ? 1f : 0f, k);

            // 2. Mevsimsel sürü göçü
            if (MigrationActive)
            {
                migrationDuration -= dt;
                MigrationPos += MigrationDir * (4.2f * dt);
                if (migrationDuration <= 0f) MigrationActive = false;
            }
            else
            {
                migrationTimer -= dt;
                if (migrationTimer <= 0f)
                {
                    migrationTimer = UnityEngine.Random.Range(55f, 85f);
                    float ang = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                    Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                    Vector3 start = playerPos - dir * 68f + new Vector3(-dir.z, 0f, dir.x) * 18f;
                    float lim = arena != null ? arena.HalfSize - 35f : 200f;
                    start.x = Mathf.Clamp(start.x, -lim, lim);
                    start.z = Mathf.Clamp(start.z, -lim, lim);
                    Vector3 end = start + dir * 130f;
                    end.x = Mathf.Clamp(end.x, -lim, lim);
                    end.z = Mathf.Clamp(end.z, -lim, lim);

                    MigrationActive = true;
                    MigrationPos = start;
                    MigrationDir = dir;
                    migrationDuration = 32f;
                    if (onSpawnMigration != null) onSpawnMigration(start, end);
                    if (onBanner != null) onBanner("GEYİK SÜRÜSÜ VADİDEN GÖÇ EDİYOR!");
                }
            }

            // 3. Leş çürüme havuzu
            bool found = false;
            float bestSq = float.MaxValue;
            Vector3 bestPos = Vector3.zero;
            for (int i = 0; i < carcasses.Length; i++)
            {
                var c = carcasses[i];
                if (c == null || !c.active) continue;
                c.age += dt;
                if (c.stage == CarcassStage.Fresh && c.age >= 18f)
                {
                    c.stage = CarcassStage.Scavenged;
                    c.freshVisual.SetActive(false);
                    c.scavengedVisual.SetActive(true);
                }
                else if (c.stage == CarcassStage.Scavenged && c.age >= 36f)
                {
                    c.stage = CarcassStage.Bones;
                    c.scavengedVisual.SetActive(false);
                    c.bonesVisual.SetActive(true);
                }
                else if (c.age >= 58f)
                {
                    c.active = false;
                    c.root.SetActive(false);
                    continue;
                }

                if (c.stage != CarcassStage.Bones)
                {
                    float sq = (c.pos - playerPos).sqrMagnitude;
                    if (sq < bestSq) { bestSq = sq; bestPos = c.pos; found = true; }
                }
            }
            HasActiveCarcass = found;
            NearestCarcassPos = bestPos;

            // 4. Kara leşçilleri (çakallar / tilkiler)
            for (int i = 0; i < scavengers.Length; i++)
            {
                var s = scavengers[i];
                if (s == null || !s.active) continue;
                s.clock += dt;

                Vector3 toPlayer = playerPos - s.pos;
                toPlayer.y = 0f;
                float dPlayer = toPlayer.magnitude;

                Vector3 goal = found ? bestPos : (hasDen ? denPos : playerPos + Vector3.forward * 45f);
                Vector3 toGoal = goal - s.pos;
                toGoal.y = 0f;
                float dGoal = toGoal.magnitude;

                float spd = s.speed;
                Vector3 desired = s.dir;
                if (dPlayer < 14f)
                {
                    desired = dPlayer > 0.01f ? -toPlayer / dPlayer : -s.dir;
                    spd = 9.2f;
                }
                else if (dGoal > 2.2f)
                {
                    desired = toGoal / dGoal;
                    spd = 5.8f;
                }
                else
                {
                    spd = 0.2f;
                    // Taze leşin başındaysa çürümeyi 2.2x hızlandır.
                    if (found)
                    {
                        for (int ci = 0; ci < carcasses.Length; ci++)
                        {
                            if (carcasses[ci].active && carcasses[ci].stage == CarcassStage.Fresh
                                && (carcasses[ci].pos - s.pos).sqrMagnitude < 12f)
                                carcasses[ci].age += dt * 1.2f;
                        }
                    }
                }

                s.dir = Vector3.Slerp(s.dir, desired, 1f - Mathf.Exp(-6f * dt)).normalized;
                s.pos += s.dir * (spd * dt);
                if (arena != null)
                {
                    s.pos.x = Mathf.Clamp(s.pos.x, -arena.HalfSize + 10f, arena.HalfSize - 10f);
                    s.pos.z = Mathf.Clamp(s.pos.z, -arena.HalfSize + 10f, arena.HalfSize - 10f);
                    s.pos.y = arena.GetHeightAt(s.pos.x, s.pos.z);
                }
                s.root.position = s.pos;
                if (s.dir.sqrMagnitude > 0.01f)
                    s.root.rotation = Quaternion.Slerp(s.root.rotation, Quaternion.LookRotation(s.dir, Vector3.up), 1f - Mathf.Exp(-9f * dt));

                if (s.legs != null)
                {
                    float swing = spd > 1f ? 28f : 4f;
                    float freq = spd > 7f ? 14f : 8f;
                    for (int li = 0; li < s.legs.Length; li++)
                    {
                        float phase = (li == 0 || li == 3) ? 0f : Mathf.PI;
                        s.legs[li].localRotation = Quaternion.Euler(Mathf.Sin(s.clock * freq + phase) * swing, 0f, 0f);
                    }
                }

                if (dPlayer > 170f || (!found && !hasDen && dPlayer > 90f))
                {
                    s.active = false;
                    s.root.gameObject.SetActive(false);
                }
            }
        }

        private void OnDestroy()
        {
            Material[] all = { meatMat, scavMat, boneMat, jackalMat, jackalAccentMat };
            foreach (var m in all) if (m != null) Destroy(m);
        }
    }
}
