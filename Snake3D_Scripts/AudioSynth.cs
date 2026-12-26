using System.Collections.Generic;
using UnityEngine;

namespace Snake3D
{
    /// <summary>
    /// Önce Resources/Audio altındaki isteğe bağlı özel ses dosyalarını kontrol eder;
    /// yoksa katmanlı organik foley sesleri (ısırık, atılma tıslaması, kristal arpej, rüzgâr) kodla üretir.
    /// </summary>
    public class AudioSynth : MonoBehaviour
    {
        private const int Rate = 44100;
        private const string MuteKey = "Snake3D.Muted";

        public bool Muted { get; private set; }

        private AudioSource sfx, hum, ambient;
        private AudioClip eat, bonus, swoosh, strikeClip, splashClip, alertClip, growlClip, playerHitClip, coilClip, swallowClip, thud, humClip, windClip;
        private readonly List<AudioClip> generatedClips = new List<AudioClip>();
        private float lastTurn, swooshCooldown, alertCooldown, growlCooldown, coilCooldown;

        public void Init()
        {
            var rng = new System.Random(19);

            // Av yakalama: keskin ısırık çıtırtısı + sıcak onay tonu
            eat = LoadOrMake("Audio/eat", "Eat", 0.28f, t =>
            {
                float noise = (float)rng.NextDouble() * 2f - 1f;
                float crunch = noise * Mathf.Exp(-t * 34f) * 0.38f;
                float body = Tone(t < 0.07f ? 440f : 659.25f, t) * Mathf.Exp(-t * 11f) * 0.28f;
                float spark = Tone(987.77f, t) * Mathf.Exp(-t * 15f) * 0.14f;
                return Mathf.Clamp(crunch + body + spark, -1f, 1f);
            });

            // Altın Geyik: kristal yükselen arpej
            bonus = LoadOrMake("Audio/bonus", "Bonus", 0.65f, t =>
            {
                float[] notes = { 587.33f, 739.99f, 880f, 1174.66f, 1479.98f };
                int n = Mathf.Min(notes.Length - 1, (int)(t / 0.075f));
                float local = t - n * 0.075f;
                float env = Mathf.Exp(-local * 7.5f) * Mathf.Exp(-t * 1.8f);
                return (Tone(notes[n], t) + 0.35f * Tone(notes[n] * 2f, t) + 0.15f * Tone(notes[n] * 3f, t)) * env * 0.32f;
            });

            // Atılma / Strike: yırtıcı hızlı tıslama ve hava yarılması
            float sLp = 0f, sPrev = 0f;
            strikeClip = LoadOrMake("Audio/strike", "Strike", 0.30f, t =>
            {
                float w = (float)rng.NextDouble() * 2f - 1f;
                sLp += (w - sLp) * 0.42f;
                float hiss = (sLp - sPrev * 0.72f);
                sPrev = sLp;
                float snap = Mathf.Sin(2f * Mathf.PI * (240f * t - 260f * t * t)) * Mathf.Exp(-t * 14f) * 0.40f;
                return Mathf.Clamp(hiss * Mathf.Exp(-t * 7.5f) * 0.80f + snap, -1f, 1f);
            });

            // Dönüş: yumuşak pul hışırtısı
            float lp = 0f, prev = 0f;
            swoosh = LoadOrMake("Audio/turn", "Swoosh", 0.24f, t =>
            {
                float w = (float)rng.NextDouble() * 2f - 1f;
                lp += (w - lp) * 0.18f;
                float bp = lp - prev * 0.85f;
                prev = lp;
                return bp * Mathf.Sin(t / 0.24f * Mathf.PI) * 0.55f;
            });

            // Suya giriş sıçrama sesi
            float spLp = 0f;
            splashClip = LoadOrMake("Audio/splash", "Splash", 0.36f, t =>
            {
                float w = (float)rng.NextDouble() * 2f - 1f;
                spLp += (w - spLp) * 0.28f;
                float env = Mathf.Exp(-t * 6.5f) * Mathf.Clamp01(t / 0.015f);
                return spLp * env * 0.72f;
            });

            // Av ürkme: kuru çalı hışırtısı + kısa uyarı sesi
            float alLp = 0f;
            alertClip = LoadOrMake("Audio/alert", "PreyAlert", 0.22f, t =>
            {
                float w = (float)rng.NextDouble() * 2f - 1f;
                alLp += (w - alLp) * 0.35f;
                float rustle = alLp * Mathf.Exp(-t * 14f) * 0.42f;
                float chirp = Tone(Mathf.Lerp(980f, 1340f, t / 0.22f), t) * Mathf.Exp(-t * 18f) * 0.16f;
                return Mathf.Clamp(rustle + chirp, -1f, 1f);
            });

            // Yırtıcı hırlama / tehdit uyarısı (kurt, puma, ayı)
            float gLp = 0f;
            growlClip = LoadOrMake("Audio/growl", "PredatorGrowl", 0.58f, t =>
            {
                float w = (float)rng.NextDouble() * 2f - 1f;
                gLp += (w - gLp) * 0.11f;
                float mod = 0.55f + 0.45f * Mathf.Sin(2f * Mathf.PI * 26f * t);
                float env = Mathf.Clamp01(t / 0.05f) * Mathf.Exp(-t * 2.6f);
                float sub = Tone(Mathf.Lerp(92f, 64f, t / 0.58f), t) * 0.42f;
                float snarl = gLp * mod * 1.15f;
                return Mathf.Clamp((sub + snarl) * env, -1f, 1f);
            });

            // Oyuncuya yırtıcı darbesi (tok ağır çarpma)
            float phLp = 0f;
            playerHitClip = LoadOrMake("Audio/player_hit", "PlayerHit", 0.34f, t =>
            {
                float w = (float)rng.NextDouble() * 2f - 1f;
                phLp += (w - phLp) * 0.22f;
                float impact = Mathf.Sin(2f * Mathf.PI * (145f * t - 190f * t * t)) * Mathf.Exp(-t * 9f) * 0.85f;
                float crunch = phLp * Mathf.Exp(-t * 14f) * 0.60f;
                return Mathf.Clamp(impact + crunch, -1f, 1f);
            });

            // Boğma sıkma darbesi (alçak kaslı basınç sesi)
            float cLp = 0f;
            coilClip = LoadOrMake("Audio/coil", "CoilSqueeze", 0.34f, t =>
            {
                float w = (float)rng.NextDouble() * 2f - 1f;
                cLp += (w - cLp) * 0.09f;
                float env = Mathf.Sin(Mathf.Clamp01(t / 0.34f) * Mathf.PI);
                float sub = Tone(Mathf.Lerp(62f, 44f, t / 0.34f), t) * 0.42f;
                return Mathf.Clamp((sub + cLp * 0.55f) * env, -1f, 1f);
            });

            // Yutma sesi (derin ıslak yudum)
            swallowClip = LoadOrMake("Audio/swallow", "Swallow", 0.38f, t =>
            {
                float env = Mathf.Clamp01(t / 0.04f) * Mathf.Exp(-t * 6.5f);
                float gulp = Tone(Mathf.Lerp(210f, 78f, Mathf.Pow(t / 0.38f, 0.7f)), t) * 0.55f;
                float second = t > 0.14f ? Tone(Mathf.Lerp(150f, 68f, (t - 0.14f) / 0.24f), t) * Mathf.Exp(-(t - 0.14f) * 11f) * 0.38f : 0f;
                return Mathf.Clamp(gulp * env + second, -1f, 1f);
            });

            // Çarpışma / Açlık tükenmesi
            float crashLp = 0f;
            thud = LoadOrMake("Audio/crash", "Thud", 0.72f, t =>
            {
                float w = (float)rng.NextDouble() * 2f - 1f;
                crashLp += (w - crashLp) * 0.14f;
                float sub = Mathf.Sin(2f * Mathf.PI * (110f * t - 55f * t * t)) * Mathf.Exp(-t * 5.2f) * 0.75f;
                float rumble = crashLp * Mathf.Exp(-t * 4.5f) * 0.55f;
                return Mathf.Clamp(sub + rumble, -1f, 1f);
            });

            // Boost: filtrelenmiş rüzgâr/ivme döngüsü
            float hLp = 0f;
            humClip = LoadOrMake("Audio/boost", "BoostLoop", 1.0f, t =>
            {
                float w = (float)rng.NextDouble() * 2f - 1f;
                hLp += (w - hLp) * 0.08f;
                float sub = Tone(72f, t) * 0.22f + Tone(144f, t) * 0.10f;
                float air = hLp * (0.75f + 0.25f * Tone(5f, t)) * 0.45f;
                return sub + air;
            });

            // Hafif doğa/rüzgâr arka plan sesi
            float aLp = 0f;
            windClip = LoadOrMake("Audio/ambient", "AmbientWind", 2.0f, t =>
            {
                float w = (float)rng.NextDouble() * 2f - 1f;
                aLp += (w - aLp) * 0.025f;
                float mod = 0.65f + 0.35f * Mathf.Sin(2f * Mathf.PI * 0.5f * t);
                return aLp * mod * 0.4f;
            });

            sfx = gameObject.AddComponent<AudioSource>();
            sfx.playOnAwake = false;

            hum = gameObject.AddComponent<AudioSource>();
            hum.playOnAwake = false;
            hum.clip = humClip;
            hum.loop = true;
            hum.volume = 0f;
            hum.Play();

            ambient = gameObject.AddComponent<AudioSource>();
            ambient.playOnAwake = false;
            ambient.clip = windClip;
            ambient.loop = true;
            ambient.volume = 0.12f;
            ambient.Play();

            Muted = PlayerPrefs.GetInt(MuteKey, 0) == 1;
            ApplyMute();
        }

        private AudioClip LoadOrMake(string resourcePath, string clipName, float seconds, System.Func<float, float> wave)
        {
            var existing = Resources.Load<AudioClip>(resourcePath);
            if (existing != null) return existing;
            var data = new float[(int)(Rate * seconds)];
            for (int i = 0; i < data.Length; i++) data[i] = wave((float)i / Rate);
            var clip = AudioClip.Create(clipName, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            generatedClips.Add(clip);
            return clip;
        }

        private static float Tone(float frequency, float t)
        {
            return Mathf.Sin(2f * Mathf.PI * frequency * t);
        }

        public void Eat() { if (sfx == null) return; sfx.pitch = Random.Range(0.95f, 1.07f); sfx.PlayOneShot(eat, 0.85f); }
        public void Bonus() { if (sfx == null) return; sfx.pitch = 1f; sfx.PlayOneShot(bonus, 0.9f); }
        public void Strike() { if (sfx == null) return; sfx.pitch = Random.Range(0.94f, 1.06f); sfx.PlayOneShot(strikeClip, 0.9f); }
        public void WaterSplash() { if (sfx == null || splashClip == null) return; sfx.pitch = Random.Range(0.92f, 1.12f); sfx.PlayOneShot(splashClip, 0.65f); }
        public void PreyAlert()
        {
            if (sfx == null || alertClip == null || alertCooldown > 0f) return;
            alertCooldown = 0.55f;
            sfx.pitch = Random.Range(0.90f, 1.16f);
            sfx.PlayOneShot(alertClip, 0.45f);
        }
        public void PredatorGrowl()
        {
            if (sfx == null || growlClip == null || growlCooldown > 0f) return;
            growlCooldown = 0.80f;
            sfx.pitch = Random.Range(0.84f, 1.06f);
            sfx.PlayOneShot(growlClip, 0.82f);
        }
        public void PlayerHit()
        {
            if (sfx == null || playerHitClip == null) return;
            sfx.pitch = Random.Range(0.92f, 1.05f);
            sfx.PlayOneShot(playerHitClip, 0.95f);
        }
        public void CoilSqueeze()
        {
            if (sfx == null || coilClip == null || coilCooldown > 0f) return;
            coilCooldown = 0.42f;
            sfx.pitch = Random.Range(0.90f, 1.06f);
            sfx.PlayOneShot(coilClip, 0.65f);
        }
        public void Swallow()
        {
            if (sfx == null || swallowClip == null) return;
            sfx.pitch = Random.Range(0.94f, 1.06f);
            sfx.PlayOneShot(swallowClip, 0.88f);
        }
        public void GameOver() { if (sfx == null) return; sfx.pitch = 1f; sfx.PlayOneShot(thud, 1f); }

        public void ToggleMute()
        {
            Muted = !Muted;
            PlayerPrefs.SetInt(MuteKey, Muted ? 1 : 0);
            PlayerPrefs.Save();
            ApplyMute();
        }

        private void ApplyMute()
        {
            if (sfx != null) sfx.mute = Muted;
            if (hum != null) hum.mute = Muted;
            if (ambient != null) ambient.mute = Muted;
        }

        public void Tick(float dt, bool boosting, float turn)
        {
            if (sfx == null || hum == null) return;
            if (alertCooldown > 0f) alertCooldown -= dt;
            if (growlCooldown > 0f) growlCooldown -= dt;
            if (coilCooldown > 0f) coilCooldown -= dt;
            hum.volume = Mathf.MoveTowards(hum.volume, boosting ? 0.30f : 0f, dt * 2.2f);
            swooshCooldown -= dt;
            if (turn != 0f && turn != lastTurn && swooshCooldown <= 0f)
            {
                sfx.pitch = Random.Range(0.88f, 1.15f);
                sfx.PlayOneShot(swoosh, 0.30f);
                swooshCooldown = 0.36f;
            }
            lastTurn = turn;
        }

        private void OnDestroy()
        {
            foreach (var clip in generatedClips) if (clip != null) Destroy(clip);
        }
    }
}
