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
        public string CurrentSubtitle { get; private set; } = string.Empty;
        public float SubtitleTimer { get; private set; }

        private AudioSource sfx, hum, ambient, rainSource, waterCurrentSource;
        private AudioClip eat, bonus, swoosh, strikeClip, splashClip, alertClip, growlClip, playerHitClip, coilClip, swallowClip, thud, humClip, windClip;
        private AudioClip rainClip, tongueClip, venomClip, shedClip, howlClip, birdClip, cricketClip, heartbeatClip;
        private AudioClip bossRoarClip, denPingClip, windEventClip, waterCurrentClip, canopyRustleClip, tunnelRumbleClip;
        private readonly List<AudioClip> generatedClips = new List<AudioClip>();
        private float lastTurn, swooshCooldown, alertCooldown, growlCooldown, coilCooldown, rustleCooldown;
        private bool caveMuffled;
        private float bioTimer = 5f, howlTimer = 22f, heartTimer = 0.8f;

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

            // Yağmur döngüsü (hava durumuna göre crossfade)
            float rLp = 0f;
            rainClip = LoadOrMake("Audio/rain", "RainLoop", 2.0f, t =>
            {
                float w = (float)rng.NextDouble() * 2f - 1f;
                rLp += (w - rLp) * 0.22f;
                return (w * 0.26f + rLp * 0.52f) * 0.55f;
            });

            // Çatallı dil titreşimi / kısa tıslama
            float tLp = 0f;
            tongueClip = LoadOrMake("Audio/tongue", "TongueFlick", 0.14f, t =>
            {
                float w = (float)rng.NextDouble() * 2f - 1f;
                tLp += (w - tLp) * 0.55f;
                return (w - tLp) * Mathf.Sin(Mathf.Clamp01(t / 0.14f) * Mathf.PI) * 0.26f;
            });

            // Zehir enjeksiyonu (keskin tıslama + asit çıtırtısı)
            float vLp = 0f;
            venomClip = LoadOrMake("Audio/venom", "VenomBite", 0.36f, t =>
            {
                float w = (float)rng.NextDouble() * 2f - 1f;
                vLp += (w - vLp) * 0.48f;
                float hiss = (w - vLp * 0.55f) * Mathf.Exp(-t * 6.5f) * 0.52f;
                float sting = Tone(Mathf.Lerp(1480f, 640f, t / 0.36f), t) * Mathf.Exp(-t * 12f) * 0.26f;
                return Mathf.Clamp(hiss + sting, -1f, 1f);
            });

            // Deri değişimi tamamlanma (ışıldayan dingin akor)
            shedClip = LoadOrMake("Audio/shed", "ShedComplete", 0.90f, t =>
            {
                float env = Mathf.Clamp01(t / 0.08f) * Mathf.Exp(-t * 2.4f);
                return (Tone(392f, t) * 0.28f + Tone(493.88f, t) * 0.24f + Tone(587.33f, t) * 0.22f + Tone(783.99f, t) * 0.18f) * env;
            });

            // Uzak kurt uluması
            howlClip = LoadOrMake("Audio/howl", "WolfHowl", 1.85f, t =>
            {
                float u = t / 1.85f;
                float f = u < 0.25f ? Mathf.Lerp(260f, 415f, u / 0.25f) : Mathf.Lerp(415f, 340f, (u - 0.25f) / 0.75f);
                float env = Mathf.Clamp01(t / 0.24f) * Mathf.Clamp01((1.85f - t) / 0.55f);
                float vib = 1f + 0.015f * Mathf.Sin(2f * Mathf.PI * 5.2f * t);
                return (Tone(f * vib, t) * 0.38f + Tone(f * 2f * vib, t) * 0.10f) * env;
            });

            // Gündüz kuş cıvıltısı
            birdClip = LoadOrMake("Audio/bird", "BirdChirp", 0.38f, t =>
            {
                float n = t < 0.18f ? t : t - 0.20f;
                if (t >= 0.18f && t < 0.20f) return 0f;
                float f = Mathf.Lerp(2400f, 3450f, Mathf.Clamp01(n / 0.18f));
                return Tone(f, t) * Mathf.Sin(Mathf.Clamp01(n / 0.18f) * Mathf.PI) * 0.18f;
            });

            // Gece cırcır böceği
            cricketClip = LoadOrMake("Audio/cricket", "Cricket", 0.42f, t =>
            {
                float pulse = Mathf.Sin(2f * Mathf.PI * 26f * t) > 0f ? 1f : 0f;
                return Tone(4180f, t) * pulse * Mathf.Sin(Mathf.Clamp01(t / 0.42f) * Mathf.PI) * 0.08f;
            });

            // Yırtıcı gerilim kalp atışı
            heartbeatClip = LoadOrMake("Audio/heartbeat", "Heartbeat", 0.26f, t =>
            {
                float b1 = Mathf.Exp(-t * 28f) * Tone(58f, t);
                float b2 = t > 0.11f ? Mathf.Exp(-(t - 0.11f) * 32f) * Tone(48f, t - 0.11f) * 0.65f : 0f;
                return Mathf.Clamp((b1 + b2) * 0.55f, -1f, 1f);
            });

            // Kadim Sırt Ayısı kükremesi (boss uyarısı)
            float brLp = 0f;
            bossRoarClip = LoadOrMake("Audio/boss_roar", "BossRoar", 1.15f, t =>
            {
                float w = (float)rng.NextDouble() * 2f - 1f;
                brLp += (w - brLp) * 0.12f;
                float env = Mathf.Clamp01(t / 0.08f) * Mathf.Exp(-t * 1.65f);
                float growl = Tone(Mathf.Lerp(82f, 44f, t / 1.15f), t) * 0.58f + brLp * (0.75f + 0.25f * Tone(19f, t)) * 0.95f;
                return Mathf.Clamp(growl * env, -1f, 1f);
            });

            // Yuva işareti (sıcak çift nota yankı)
            denPingClip = LoadOrMake("Audio/den_ping", "DenPing", 0.48f, t =>
            {
                float f = t < 0.16f ? 523.25f : 659.25f;
                float local = t < 0.16f ? t : t - 0.16f;
                return (Tone(f, t) * 0.35f + Tone(f * 2f, t) * 0.12f) * Mathf.Exp(-local * 7.5f);
            });

            // Dünya olayı uyarısı (derin uğultu)
            float weLp = 0f;
            windEventClip = LoadOrMake("Audio/world_event", "WorldEvent", 0.95f, t =>
            {
                float w = (float)rng.NextDouble() * 2f - 1f;
                weLp += (w - weLp) * 0.06f;
                float env = Mathf.Sin(Mathf.Clamp01(t / 0.95f) * Mathf.PI);
                return Mathf.Clamp((weLp * 0.85f + Tone(110f, t) * 0.22f) * env, -1f, 1f);
            });

            // Nehir/göl su akıntısı döngüsü
            float wcLp = 0f;
            waterCurrentClip = LoadOrMake("Audio/water_current", "WaterCurrent", 2.0f, t =>
            {
                float w = (float)rng.NextDouble() * 2f - 1f;
                wcLp += (w - wcLp) * 0.14f;
                float ripple = 0.72f + 0.28f * Mathf.Sin(2f * Mathf.PI * 1.4f * t);
                return wcLp * ripple * 0.58f;
            });

            // Rüzgârda yaprak/çalı hışırtısı
            float crLp = 0f;
            canopyRustleClip = LoadOrMake("Audio/canopy", "CanopyRustle", 0.65f, t =>
            {
                float w = (float)rng.NextDouble() * 2f - 1f;
                crLp += (w - crLp) * 0.32f;
                return (w - crLp * 0.6f) * Mathf.Sin(Mathf.Clamp01(t / 0.65f) * Mathf.PI) * 0.32f;
            });

            // Yeraltı mağara/tünel yankısı
            float trLp = 0f;
            tunnelRumbleClip = LoadOrMake("Audio/tunnel", "TunnelRumble", 1.25f, t =>
            {
                float w = (float)rng.NextDouble() * 2f - 1f;
                trLp += (w - trLp) * 0.05f;
                float env = Mathf.Sin(Mathf.Clamp01(t / 1.25f) * Mathf.PI);
                return Mathf.Clamp((Tone(54f, t) * 0.48f + trLp * 0.90f) * env, -1f, 1f);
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

            rainSource = gameObject.AddComponent<AudioSource>();
            rainSource.playOnAwake = false;
            rainSource.clip = rainClip;
            rainSource.loop = true;
            rainSource.volume = 0f;
            rainSource.Play();

            waterCurrentSource = gameObject.AddComponent<AudioSource>();
            waterCurrentSource.playOnAwake = false;
            waterCurrentSource.clip = waterCurrentClip;
            waterCurrentSource.loop = true;
            waterCurrentSource.volume = 0f;
            waterCurrentSource.Play();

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
        public void TongueFlick()
        {
            if (sfx == null || tongueClip == null) return;
            sfx.pitch = Random.Range(0.95f, 1.12f);
            sfx.PlayOneShot(tongueClip, 0.42f);
        }
        public void VenomBite()
        {
            if (sfx == null || venomClip == null) return;
            sfx.pitch = Random.Range(0.92f, 1.08f);
            sfx.PlayOneShot(venomClip, 0.90f);
        }
        public void ShedComplete()
        {
            if (sfx == null || shedClip == null) return;
            sfx.pitch = 1f;
            sfx.PlayOneShot(shedClip, 0.85f);
        }
        public void BossRoar()
        {
            if (sfx == null || bossRoarClip == null) return;
            sfx.pitch = Random.Range(0.92f, 1.02f);
            sfx.PlayOneShot(bossRoarClip, 1.0f);
        }
        public void DenPing()
        {
            if (sfx == null || denPingClip == null) return;
            sfx.pitch = 1f;
            sfx.PlayOneShot(denPingClip, 0.72f);
        }
        public void WorldEventCue()
        {
            if (sfx == null || windEventClip == null) return;
            sfx.pitch = Random.Range(0.94f, 1.06f);
            sfx.PlayOneShot(windEventClip, 0.65f);
        }
        public void TunnelRumble()
        {
            if (sfx == null || tunnelRumbleClip == null) return;
            sfx.pitch = 0.92f;
            sfx.PlayOneShot(tunnelRumbleClip, 0.85f);
        }
        public void SetCaveMuffle(bool muffled)
        {
            caveMuffled = muffled;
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
            if (rainSource != null) rainSource.mute = Muted;
            if (waterCurrentSource != null) waterCurrentSource.mute = Muted;
        }

        public void PushSubtitle(string text, Vector3 sourcePos, Vector3 listenerPos, Vector3 listenerFwd, float duration = 2.6f)
        {
            if (string.IsNullOrEmpty(text)) return;
            Vector3 d = sourcePos - listenerPos;
            d.y = 0f;
            string arrow = "▲";
            if (d.sqrMagnitude > 4f)
            {
                float ang = Vector3.SignedAngle(listenerFwd, d.normalized, Vector3.up);
                if (ang < -28f) arrow = "◀";
                else if (ang > 28f) arrow = "▶";
            }
            CurrentSubtitle = arrow + "  " + text;
            SubtitleTimer = duration;
        }

        public void PushSubtitlePlain(string text, float duration = 2.6f)
        {
            CurrentSubtitle = text;
            SubtitleTimer = duration;
        }

        public void TickAtmosphere(float dt, float rainIntensity, bool isNight, float predatorTension, float waterNear = 0f, float windStrength = 0f)
        {
            if (SubtitleTimer > 0f) SubtitleTimer = Mathf.Max(0f, SubtitleTimer - dt);
            if (rustleCooldown > 0f) rustleCooldown -= dt;
            float muffle = caveMuffled ? 0.22f : 1.0f;
            if (rainSource != null)
                rainSource.volume = Mathf.MoveTowards(rainSource.volume, Mathf.Clamp01(rainIntensity) * 0.34f * muffle, dt * 0.45f);
            if (waterCurrentSource != null)
                waterCurrentSource.volume = Mathf.MoveTowards(waterCurrentSource.volume, Mathf.Clamp01(waterNear) * 0.28f * muffle, dt * 0.6f);
            if (ambient != null)
                ambient.volume = Mathf.MoveTowards(ambient.volume, 0.12f * muffle, dt * 0.6f);
            if (windStrength > 0.35f && rustleCooldown <= 0f && sfx != null && canopyRustleClip != null)
            {
                rustleCooldown = 2.8f;
                sfx.pitch = Random.Range(0.90f, 1.12f);
                sfx.PlayOneShot(canopyRustleClip, 0.28f * windStrength);
            }
            if (sfx == null) return;

            bioTimer -= dt;
            if (bioTimer <= 0f)
            {
                if (isNight)
                {
                    bioTimer = Random.Range(4.0f, 8.0f);
                    if (cricketClip != null) { sfx.pitch = Random.Range(0.94f, 1.06f); sfx.PlayOneShot(cricketClip, 0.32f); }
                }
                else if (rainIntensity < 0.4f)
                {
                    bioTimer = Random.Range(7.0f, 14.0f);
                    if (birdClip != null) { sfx.pitch = Random.Range(0.88f, 1.18f); sfx.PlayOneShot(birdClip, 0.28f); }
                }
                else bioTimer = 4f;
            }

            howlTimer -= dt;
            if (howlTimer <= 0f)
            {
                howlTimer = isNight ? Random.Range(16f, 28f) : Random.Range(24f, 38f);
                if (howlClip != null) { sfx.pitch = Random.Range(0.88f, 1.08f); sfx.PlayOneShot(howlClip, isNight ? 0.34f : 0.20f); }
            }

            if (predatorTension > 0.15f)
            {
                heartTimer -= dt;
                if (heartTimer <= 0f)
                {
                    heartTimer = Mathf.Lerp(0.95f, 0.38f, Mathf.Clamp01(predatorTension));
                    if (heartbeatClip != null) { sfx.pitch = 1f; sfx.PlayOneShot(heartbeatClip, 0.20f + predatorTension * 0.40f); }
                }
            }
            else heartTimer = 0.6f;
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
