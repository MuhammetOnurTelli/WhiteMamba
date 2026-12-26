using System;
using System.Collections.Generic;
using UnityEngine;

namespace Snake3D
{
    /// <summary>
    /// Kalıcı Saha Günlüğü / Hayvanat Ansiklopedisi (PlayerPrefs + JSON) ve koşu sonu
    /// iz / ısı haritası (12x12 heatmap) özet verilerini yönetir.
    /// </summary>
    public class FieldJournal
    {
        private const string SaveKey = "Snake3D.FieldJournal.v1";
        private const int MaxTrailPoints = 160;
        private const int MaxKillPoints = 40;
        public const int HeatmapGrid = 12;

        [Serializable]
        public class SaveData
        {
            public bool[] preySeen = new bool[6];
            public int[] preyKills = new int[6];
            public bool[] predSeen = new bool[3];
            public bool bossSeen;
            public int bossesDefeated;
            public float bestSurvivalSeconds;
            public int longestLength;
            public int largestConstrict;
            public int[] biomeKills = new int[4];
        }

        public SaveData Data { get; private set; } = new SaveData();

        // Koşu başına özet verileri
        public float RunDuration { get; private set; }
        public int RunMaxLength { get; private set; }
        public int KillsSmall { get; private set; }
        public int KillsMid { get; private set; }
        public int KillsHeavy { get; private set; }
        public int KillsRare { get; private set; }
        public int KillsScavenged { get; private set; }
        public string BossStatusLabel { get; private set; } = "Karşılaşılmadı";

        public readonly List<Vector2> TrailPoints = new List<Vector2>(MaxTrailPoints);
        public readonly List<Vector2> KillPoints = new List<Vector2>(MaxKillPoints);
        public readonly int[] Heatmap = new int[HeatmapGrid * HeatmapGrid];
        public readonly int[] RunBiomeKills = new int[4];
        public readonly List<string> Timeline = new List<string>(8);

        private float sampleTimer;
        private Vector2 lastSampleNorm;

        public void Load()
        {
            string json = PlayerPrefs.GetString(SaveKey, string.Empty);
            if (!string.IsNullOrEmpty(json))
            {
                try
                {
                    var loaded = JsonUtility.FromJson<SaveData>(json);
                    if (loaded != null) Data = loaded;
                }
                catch { Data = new SaveData(); }
            }
            EnsureArrays();
        }

        private void EnsureArrays()
        {
            if (Data.preySeen == null || Data.preySeen.Length < 6)
            {
                var next = new bool[6];
                if (Data.preySeen != null) Array.Copy(Data.preySeen, next, Mathf.Min(Data.preySeen.Length, 6));
                Data.preySeen = next;
            }
            if (Data.preyKills == null || Data.preyKills.Length < 6)
            {
                var next = new int[6];
                if (Data.preyKills != null) Array.Copy(Data.preyKills, next, Mathf.Min(Data.preyKills.Length, 6));
                Data.preyKills = next;
            }
            if (Data.predSeen == null || Data.predSeen.Length < 3) Data.predSeen = new bool[3];
            if (Data.biomeKills == null || Data.biomeKills.Length < 4) Data.biomeKills = new int[4];
        }

        public void Save()
        {
            EnsureArrays();
            PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(Data));
            PlayerPrefs.Save();
        }

        public void BeginRun()
        {
            RunDuration = 0f;
            RunMaxLength = 7;
            KillsSmall = 0;
            KillsMid = 0;
            KillsHeavy = 0;
            KillsRare = 0;
            KillsScavenged = 0;
            BossStatusLabel = "Karşılaşılmadı";
            TrailPoints.Clear();
            KillPoints.Clear();
            Timeline.Clear();
            Array.Clear(Heatmap, 0, Heatmap.Length);
            Array.Clear(RunBiomeKills, 0, RunBiomeKills.Length);
            sampleTimer = 0f;
            lastSampleNorm = new Vector2(99f, 99f);
        }

        public void RecordTrailSample(Vector3 worldPos, float halfSize, float dt, int snakeLength)
        {
            RunDuration += dt;
            if (snakeLength > RunMaxLength) RunMaxLength = snakeLength;

            float inv = halfSize > 1f ? 1f / halfSize : 0.002f;
            Vector2 norm = new Vector2(Mathf.Clamp(worldPos.x * inv, -1f, 1f), Mathf.Clamp(worldPos.z * inv, -1f, 1f));

            sampleTimer -= dt;
            if (sampleTimer <= 0f || (norm - lastSampleNorm).sqrMagnitude >= 0.036f * 0.036f)
            {
                sampleTimer = 1.2f;
                lastSampleNorm = norm;
                if (TrailPoints.Count < MaxTrailPoints)
                    TrailPoints.Add(norm);
                else
                    TrailPoints[TrailPoints.Count - 1] = norm;

                int gx = Mathf.Clamp(Mathf.FloorToInt((norm.x * 0.5f + 0.5f) * HeatmapGrid), 0, HeatmapGrid - 1);
                int gz = Mathf.Clamp(Mathf.FloorToInt((norm.y * 0.5f + 0.5f) * HeatmapGrid), 0, HeatmapGrid - 1);
                Heatmap[gz * HeatmapGrid + gx]++;
            }
        }

        public void RecordPreyKill(PreyArchetype arch, bool scavenged, bool constricted, int biomeIndex, Vector3 worldPos, float halfSize)
        {
            EnsureArrays();
            int idx = Mathf.Clamp((int)arch, 0, 5);
            Data.preySeen[idx] = true;
            Data.preyKills[idx]++;
            if (biomeIndex >= 0 && biomeIndex < 4)
            {
                Data.biomeKills[biomeIndex]++;
                RunBiomeKills[biomeIndex]++;
            }

            if (scavenged) KillsScavenged++;
            if (arch == PreyArchetype.Rabbit || arch == PreyArchetype.RiverFrog) KillsSmall++;
            else if (arch == PreyArchetype.Deer) KillsMid++;
            else if (arch == PreyArchetype.Boar || arch == PreyArchetype.Ibex) KillsHeavy++;
            else if (arch == PreyArchetype.GoldenStag) KillsRare++;

            if (constricted && (idx + 1) > Data.largestConstrict)
                Data.largestConstrict = idx + 1;

            if (KillPoints.Count < MaxKillPoints && halfSize > 1f)
                KillPoints.Add(new Vector2(Mathf.Clamp(worldPos.x / halfSize, -1f, 1f), Mathf.Clamp(worldPos.z / halfSize, -1f, 1f)));
        }

        public void RecordPredatorEncounter(PredatorArchetype pred)
        {
            int idx = Mathf.Clamp((int)pred, 0, 2);
            Data.predSeen[idx] = true;
        }

        public void RecordBossEncounter(bool defeated)
        {
            Data.bossSeen = true;
            if (defeated)
            {
                Data.bossesDefeated++;
                BossStatusLabel = "YENİLDİ! ★";
            }
            else if (BossStatusLabel != "YENİLDİ! ★")
            {
                BossStatusLabel = "Çatışıldı";
            }
        }

        public void AddTimelineEvent(string label)
        {
            if (Timeline.Count >= 6) return;
            int sec = Mathf.RoundToInt(RunDuration);
            Timeline.Add((sec / 60) + ":" + (sec % 60).ToString("00") + " " + label);
        }

        public string BuildShareableSummary(int score, int preyCount, float distance, string bestHighlight)
        {
            int sec = Mathf.RoundToInt(RunDuration);
            string safeHi = string.IsNullOrEmpty(bestHighlight) ? "Yok" : bestHighlight.Replace("\"", "'");
            string safeBoss = string.IsNullOrEmpty(BossStatusLabel) ? "Yok" : BossStatusLabel.Replace("\"", "'");
            return "{\"game\":\"WhiteMamba\",\"score\":" + score
                 + ",\"time\":\"" + (sec / 60) + ":" + (sec % 60).ToString("00") + "\""
                 + ",\"maxLen\":" + RunMaxLength
                 + ",\"prey\":" + preyCount
                 + ",\"tiers\":[" + KillsSmall + "," + KillsMid + "," + KillsHeavy + "," + KillsRare + "," + KillsScavenged + "]"
                 + ",\"biomes\":[" + RunBiomeKills[0] + "," + RunBiomeKills[1] + "," + RunBiomeKills[2] + "," + RunBiomeKills[3] + "]"
                 + ",\"distance\":" + Mathf.RoundToInt(distance)
                 + ",\"boss\":\"" + safeBoss + "\""
                 + ",\"highlight\":\"" + safeHi + "\"}";
        }

        public void FinishRun(int finalLength)
        {
            if (finalLength > RunMaxLength) RunMaxLength = finalLength;
            if (RunDuration > Data.bestSurvivalSeconds) Data.bestSurvivalSeconds = RunDuration;
            if (RunMaxLength > Data.longestLength) Data.longestLength = RunMaxLength;
            Save();
        }
    }
}
