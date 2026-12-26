using UnityEngine;

namespace Snake3D
{
    /// <summary>
    /// Sıfır-GC halka tampon (ring-buffer) öne çıkan an kaydedicisi.
    /// En yüksek skorlu av veya Boss fazı için son 6 saniyelik (15 Hz) iz özetini saklar.
    /// </summary>
    public class HighlightReplay
    {
        public struct ReplayFrame
        {
            public Vector3 headPos;
            public Vector3 targetPos;
            public bool hasTarget;
            public float timestamp;
        }

        public const int Capacity = 90;

        private readonly ReplayFrame[] ring = new ReplayFrame[Capacity];
        private readonly ReplayFrame[] bestClip = new ReplayFrame[Capacity];
        private int writeIndex;
        private int count;
        private float sampleTimer;

        public int BestCount { get; private set; }
        public int BestClipScore { get; private set; }
        public string BestClipTitle { get; private set; } = "Henüz yok";

        public void Reset()
        {
            writeIndex = 0;
            count = 0;
            sampleTimer = 0f;
            BestCount = 0;
            BestClipScore = 0;
            BestClipTitle = "Henüz yok";
        }

        public void Record(float dt, float runTime, Vector3 headPos, Vector3 targetPos, bool hasTarget)
        {
            sampleTimer -= dt;
            if (sampleTimer > 0f) return;
            sampleTimer = 1f / 15f;

            ring[writeIndex] = new ReplayFrame
            {
                headPos = headPos,
                targetPos = targetPos,
                hasTarget = hasTarget,
                timestamp = runTime
            };
            writeIndex = (writeIndex + 1) % Capacity;
            if (count < Capacity) count++;
        }

        public void CommitHighlightIfBetter(int scoreValue, string title)
        {
            if (scoreValue <= BestClipScore || count == 0) return;
            BestClipScore = scoreValue;
            BestClipTitle = title;
            BestCount = count;
            int start = (writeIndex - count + Capacity) % Capacity;
            for (int i = 0; i < count; i++)
                bestClip[i] = ring[(start + i) % Capacity];
        }

        public ReplayFrame GetBestFrame(int index)
        {
            if (index < 0 || index >= BestCount) return default(ReplayFrame);
            return bestClip[index];
        }
    }
}
