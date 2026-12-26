using UnityEngine;

namespace Snake3D
{
    /// <summary>
    /// Geniş av haritası HUD'u: koyu cam paneller, Açlık/Enerji/Atılma çubukları,
    /// bölge & sınır uyarısı, üst pusula şeridi ve sağ alt minimap.
    /// </summary>
    public class HudUI : MonoBehaviour
    {
        private GameManager game;
        private GUIStyle label, valueStyle, title, subStyle, btnStyle, badgeStyle, compassStyle, catchStyle;
        private Texture2D panelTex, btnTex, btnHoverTex, barBgTex;
        private Texture2D staminaTex, boostTex, hungerOkTex, hungerLowTex, accentTex, warnTex;
        private Texture2D dotWhite, dotGold, dotRiver, dotLandmark, dotSnake, dotHerd, dotPredator, dotShelter, dotCarcass;
        private string copiedNoticeTimerText = string.Empty;
        private float copiedNoticeTimer;

        private static readonly string[] CardinalLabels = { "K", "D", "G", "B" };
        private static readonly Vector3[] CardinalDirs = { Vector3.forward, Vector3.right, Vector3.back, Vector3.left };

        public void Init(GameManager manager)
        {
            game = manager;
            panelTex = MakeRoundedTex(64, 64, 14, new Color(0.05f, 0.07f, 0.09f, 0.72f), new Color(1f, 1f, 1f, 0.14f));
            btnTex = MakeRoundedTex(48, 36, 10, new Color(0.08f, 0.11f, 0.14f, 0.78f), new Color(1f, 1f, 1f, 0.18f));
            btnHoverTex = MakeRoundedTex(48, 36, 10, new Color(0.14f, 0.24f, 0.26f, 0.88f), new Color(0.32f, 0.92f, 0.74f, 0.55f));
            barBgTex = MakeSolid(new Color(1f, 1f, 1f, 0.14f));
            staminaTex = MakeSolid(new Color(0.24f, 0.88f, 0.68f, 0.95f));
            boostTex = MakeSolid(new Color(1.0f, 0.76f, 0.22f, 0.98f));
            hungerOkTex = MakeSolid(new Color(0.95f, 0.54f, 0.20f, 0.96f));
            hungerLowTex = MakeSolid(new Color(0.98f, 0.22f, 0.18f, 0.98f));
            accentTex = MakeSolid(new Color(0.28f, 0.90f, 0.68f, 0.85f));
            warnTex = MakeSolid(new Color(0.95f, 0.28f, 0.16f, 0.90f));
            dotWhite = MakeSolid(Color.white);
            dotGold = MakeSolid(new Color(1f, 0.84f, 0.20f, 1f));
            dotRiver = MakeSolid(new Color(0.20f, 0.66f, 0.82f, 0.70f));
            dotLandmark = MakeSolid(new Color(0.36f, 0.92f, 0.82f, 0.90f));
            dotSnake = MakeSolid(new Color(0.45f, 1f, 0.45f, 1f));
            dotHerd = MakeSolid(new Color(0.84f, 0.56f, 1.0f, 0.92f));
            dotPredator = MakeSolid(new Color(1.0f, 0.20f, 0.16f, 0.98f));
            dotShelter = MakeSolid(new Color(0.56f, 0.90f, 0.84f, 0.95f));
            dotCarcass = MakeSolid(new Color(0.84f, 0.48f, 0.20f, 0.92f));
        }

        private void EnsureStyles()
        {
            if (label != null) return;
            label = new GUIStyle(GUI.skin.label) { fontSize = 13, alignment = TextAnchor.MiddleLeft };
            label.normal.textColor = new Color(0.76f, 0.82f, 0.84f);

            valueStyle = new GUIStyle(label) { fontSize = 18, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleRight };
            valueStyle.normal.textColor = Color.white;

            badgeStyle = new GUIStyle(label) { fontSize = 13, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            badgeStyle.normal.textColor = new Color(0.95f, 0.98f, 0.96f);

            compassStyle = new GUIStyle(label) { fontSize = 13, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            compassStyle.normal.textColor = new Color(0.92f, 0.96f, 0.95f);

            catchStyle = new GUIStyle(label) { fontSize = 20, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            catchStyle.normal.textColor = new Color(1.0f, 0.92f, 0.56f);

            title = new GUIStyle(label) { fontSize = 52, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            title.normal.textColor = Color.white;

            subStyle = new GUIStyle(label) { fontSize = 17, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            subStyle.normal.textColor = new Color(0.84f, 0.89f, 0.90f);

            btnStyle = new GUIStyle(GUI.skin.button) { fontSize = 14, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            btnStyle.normal.background = btnTex;
            btnStyle.hover.background = btnHoverTex;
            btnStyle.active.background = btnHoverTex;
            btnStyle.normal.textColor = Color.white;
            btnStyle.hover.textColor = Color.white;
            btnStyle.active.textColor = Color.white;
            btnStyle.border = new RectOffset(10, 10, 10, 10);
        }

        private void OnGUI()
        {
            if (game == null || game.Snake == null || game.Snake.Head == null) return;
            EnsureStyles();

            float scale = Mathf.Max(0.45f, Mathf.Min(Screen.height / 720f, Screen.width / 720f)) * GameSettings.Current.Data.hudScale;
            float w = Screen.width / scale;
            float h = Screen.height / scale;
            Matrix4x4 old = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            if (copiedNoticeTimer > 0f) copiedNoticeTimer = Mathf.Max(0f, copiedNoticeTimer - Time.unscaledDeltaTime);

            if (game.State == GameState.PhotoMode)
            {
                var pb = new Rect(w * 0.5f - 320, h - 78, 640, 62);
                GUI.DrawTexture(pb, panelTex);
                GUI.Label(new Rect(pb.x, pb.y + 4, pb.width, 22), "FOTOĞRAF / GÖZLEM MODU  •  A/D: Döndür  •  W/S: Açı  •  Shift: Yakınlaş  •  H/F2: Çık", badgeStyle);
                if (game.ChaseCam != null)
                {
                    if (GUI.Button(new Rect(pb.x + 110, pb.y + 30, 92, 24), "FOV -", btnStyle)) game.ChaseCam.PhotoFovOffset = Mathf.Clamp(game.ChaseCam.PhotoFovOffset - 4f, -16f, 16f);
                    if (GUI.Button(new Rect(pb.x + 210, pb.y + 30, 92, 24), "FOV +", btnStyle)) game.ChaseCam.PhotoFovOffset = Mathf.Clamp(game.ChaseCam.PhotoFovOffset + 4f, -16f, 16f);
                    if (GUI.Button(new Rect(pb.x + 338, pb.y + 30, 96, 24), "Işık -", btnStyle)) game.PhotoExposureOffset = Mathf.Clamp(game.PhotoExposureOffset - 0.15f, -0.8f, 0.8f);
                    if (GUI.Button(new Rect(pb.x + 442, pb.y + 30, 96, 24), "Işık +", btnStyle)) game.PhotoExposureOffset = Mathf.Clamp(game.PhotoExposureOffset + 0.15f, -0.8f, 0.8f);
                }
                GUI.matrix = old;
                return;
            }

            DrawStatsCard();
            DrawTopCompass(w);
            DrawMinimap(w, h);

            // Orta üst: yakalama bildirimi & sınır uyarısı & biyom geçiş afişi
            if (game.LastCatchTimer > 0f && !string.IsNullOrEmpty(game.LastCatchLabel))
            {
                Color prev = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01(game.LastCatchTimer));
                GUI.Label(new Rect(w * 0.5f - 180, 96, 360, 32), game.LastCatchLabel, catchStyle);
                GUI.color = prev;
            }

            if (game.State == GameState.Playing && game.BoundaryWarning > 0.12f)
            {
                float pulse = 0.65f + Mathf.Sin(Time.unscaledTime * 8f) * 0.35f;
                Color prev = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01(game.BoundaryWarning) * pulse);
                var wr = new Rect(w * 0.5f - 135, 130, 270, 30);
                GUI.DrawTexture(wr, panelTex);
                GUI.DrawTexture(new Rect(wr.x + 12, wr.y + 26, wr.width - 24, 2), warnTex);
                GUI.Label(wr, "⚠ DAĞ SINIRI", badgeStyle);
                GUI.color = prev;
            }

            if (game.State == GameState.Playing && !string.IsNullOrEmpty(game.UrgentThreatLabel))
            {
                float pulse = 0.55f + Mathf.Abs(Mathf.Sin(Time.unscaledTime * 11f)) * 0.45f;
                Color prev = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, pulse);
                var tr = new Rect(w * 0.5f - 155, 164, 310, 32);
                GUI.DrawTexture(tr, panelTex);
                GUI.DrawTexture(new Rect(tr.x + 10, tr.y + 28, tr.width - 20, 2.5f), dotPredator);
                var tStyle = new GUIStyle(badgeStyle);
                tStyle.normal.textColor = game.UrgentThreatColor;
                GUI.Label(tr, game.UrgentThreatLabel, tStyle);
                GUI.color = prev;
            }

            if (game.State == GameState.Playing && game.LastEcoBannerTimer > 0f && !string.IsNullOrEmpty(game.LastEcoBanner))
            {
                Color prev = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01(game.LastEcoBannerTimer));
                var er = new Rect(w * 0.5f - 205, 200, 410, 28);
                GUI.DrawTexture(er, panelTex);
                GUI.DrawTexture(new Rect(er.x + 12, er.y + 24, er.width - 24, 2f), dotGold);
                var eStyle = new GUIStyle(badgeStyle);
                eStyle.normal.textColor = new Color(1.0f, 0.88f, 0.48f);
                GUI.Label(er, game.LastEcoBanner, eStyle);
                GUI.color = prev;
            }

            if (game.State == GameState.Playing && GameSettings.Current.Data.subtitlesEnabled && game.Sound != null && game.Sound.SubtitleTimer > 0f && !string.IsNullOrEmpty(game.Sound.CurrentSubtitle))
            {
                var subRect = new Rect(w * 0.5f - 190, h - 134, 380, 26);
                GUI.DrawTexture(subRect, panelTex);
                GUI.Label(subRect, game.Sound.CurrentSubtitle, badgeStyle);
            }

            if (game.State == GameState.Playing && game.Snake.IsConstricting && game.Snake.ConstrictTarget != null)
            {
                DrawConstrictionMeter(w, h);
            }
            else if (game.State == GameState.Playing && !string.IsNullOrEmpty(game.Snake.MetabolicWarning))
            {
                var mw = new Rect(w * 0.5f - 170, h - 88, 340, 28);
                GUI.DrawTexture(mw, panelTex);
                GUI.DrawTexture(new Rect(mw.x + 12, mw.y + 24, mw.width - 24, 2f), hungerLowTex);
                GUI.Label(mw, game.Snake.MetabolicWarning, badgeStyle);
            }
            else if (game.State == GameState.Playing && game.NearRockyShelter)
            {
                var tr = new Rect(w * 0.5f - 205, h - 88, 410, 28);
                GUI.DrawTexture(tr, panelTex);
                GUI.DrawTexture(new Rect(tr.x + 12, tr.y + 24, tr.width - 24, 2f), dotShelter);
                GUI.Label(tr, game.SheddingReady ? "[F] DERİ DEĞİŞTİR  •  [Z] YERALTI TÜNELİ" : "[F] ANA YUVA KUR  •  [Z] YERALTI TÜNELİ", badgeStyle);
            }
            else if (game.State == GameState.Playing && game.SheddingReady)
            {
                var sr = new Rect(w * 0.5f - 195, h - 54, 390, 32);
                GUI.DrawTexture(sr, panelTex);
                GUI.DrawTexture(new Rect(sr.x + 12, sr.y + 27, sr.width - 24, 2f), dotShelter);
                string sText = game.NearRockyShelter
                    ? "SIĞINAKTASIN — [F] DERİ DEĞİŞTİR"
                    : "DERİ DEĞİŞİMİ HAZIR — KAYA SIĞINAĞINA GİT (Mavi Kare)";
                GUI.Label(sr, sText, badgeStyle);
            }
            else if (game.State == GameState.Playing && game.EcoEvents != null && !string.IsNullOrEmpty(game.EcoEvents.EventLabel))
            {
                var er2 = new Rect(w * 0.5f - 175, h - 46, 350, 26);
                GUI.DrawTexture(er2, panelTex);
                GUI.DrawTexture(new Rect(er2.x + 12, er2.y + 22, er2.width - 24, 2f), boostTex);
                GUI.Label(er2, game.EcoEvents.EventLabel + "  (U)", badgeStyle);
            }

            // Aktif Boss tehdit çubuğu
            if (game.State == GameState.Playing && game.Boss != null && game.Boss.Spawned && !game.Boss.Defeated && game.Boss.Engaged)
            {
                var bb = new Rect(w * 0.5f - 210, 232, 420, 42);
                GUI.DrawTexture(bb, panelTex);
                string ph = game.Boss.CurrentPhase == ApexBossAI.Phase.RoarWindup ? "⚠ KÜKRÜYOR!"
                          : game.Boss.CurrentPhase == ApexBossAI.Phase.ChargeLane ? "⚠ HÜCUM!"
                          : game.Boss.IsVulnerable ? "★ ZAYIF AN — SALDIR!" : "BÖLGE BOSSU";
                var bt = new GUIStyle(badgeStyle) { fontSize = 12 };
                bt.normal.textColor = game.Boss.IsVulnerable ? new Color(1f, 0.88f, 0.24f) : new Color(1f, 0.34f, 0.26f);
                GUI.Label(new Rect(bb.x, bb.y + 3, bb.width, 18), game.Boss.ActiveName + "  •  " + ph, bt);
                float segW = (bb.width - 36f) / ApexBossAI.MaxArmor;
                for (int bi = 0; bi < ApexBossAI.MaxArmor; bi++)
                {
                    var sr = new Rect(bb.x + 14 + bi * (segW + 2.5f), bb.y + 24, segW, 9);
                    GUI.DrawTexture(sr, barBgTex);
                    if (bi < game.Boss.ArmorBars) GUI.DrawTexture(sr, dotPredator);
                }
            }

            if (game.Levels != null)
            {
                float alpha = game.Levels.BannerAlpha;
                if (alpha > 0.01f)
                {
                    Color prev = GUI.color;
                    GUI.color = new Color(1f, 1f, 1f, alpha);
                    var bRect = new Rect(w * 0.5f - 220, h * 0.24f, 440, 64);
                    GUI.DrawTexture(bRect, panelTex);
                    var bStyle = new GUIStyle(title) { fontSize = 30 };
                    GUI.Label(bRect, "Kademe " + game.Levels.CurrentLevelNumber + ": " + game.Levels.CurrentBiomeName, bStyle);
                    GUI.color = prev;
                }
            }

            // Sağ üst düğmeler
            InputReader.BlockedCorner = new Vector2(188f, 126f) * scale;
            if (GUI.Button(new Rect(w - 172, 16, 156, 38), game.Muted ? "Ses: Kapalı (M)" : "Ses: Açık (M)", btnStyle))
            {
                game.ToggleMute();
                GUIUtility.keyboardControl = 0;
            }
            if ((game.State == GameState.Playing || game.State == GameState.Paused)
                && GUI.Button(new Rect(w - 172, 62, 156, 38), game.State == GameState.Paused ? "Devam (P)" : "Duraklat (P)", btnStyle))
            {
                game.TogglePause();
                GUIUtility.keyboardControl = 0;
            }

            DrawStateOverlay(w, h);
            GUI.matrix = old;
        }

        private void DrawStatsCard()
        {
            var card = new Rect(16, 16, 238, 268);
            GUI.DrawTexture(card, panelTex);
            GUI.DrawTexture(new Rect(card.x + 14, card.y + 11, card.width - 28, 2), accentTex);

            Row(card, 18, "SKOR", game.Score.ToString());
            Row(card, 42, "EN İYİ", game.HighScore.ToString());
            Row(card, 66, "AVLANAN", game.PreyHunted.ToString());
            Row(card, 90, "UZUNLUK", game.Snake.Length.ToString());
            Row(card, 114, game.FrenzyActive ? "ÇILGINLIK!" : "KOMBO", "x" + game.Combo);

            // Açlık çubuğu
            bool lowHunger = game.Snake.Hunger < 0.28f;
            float blink = lowHunger ? (0.65f + Mathf.Sin(Time.unscaledTime * 10f) * 0.35f) : 1f;
            Color prev = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, blink);
            GUI.Label(new Rect(card.x + 16, card.y + 140, 120, 18), lowHunger ? "AÇLIK KRİTİK!" : "AÇLIK", label);
            DrawBar(new Rect(card.x + 16, card.y + 158, card.width - 32, 8), game.Snake.Hunger, lowHunger ? hungerLowTex : hungerOkTex);
            GUI.color = prev;

            // Enerji / Atılma (Strike) çubuğu
            string staminaLabel = game.Snake.StrikeActive
                ? "ATILMA!"
                : (game.Snake.StrikeCooldownProgress >= 1f ? "ENERJİ  •  HAMLE HAZIR" : "ENERJİ");
            GUI.Label(new Rect(card.x + 16, card.y + 174, card.width - 32, 18), staminaLabel, label);
            DrawBar(new Rect(card.x + 16, card.y + 192, card.width - 32, 8), game.Snake.Stamina, game.Snake.Boosting ? boostTex : staminaTex);
            DrawBar(new Rect(card.x + 16, card.y + 204, card.width - 32, 3), game.Snake.StrikeCooldownProgress, boostTex);

            string denInfo = game.Den != null && game.Den.HasClaimedDen
                ? ("YUVA: " + game.Den.CachedRations + "/" + TerritoryDenSystem.MaxCachedRations + "  •  ÇANTA: " + game.Den.CarriedRations + "/" + TerritoryDenSystem.MaxCarriedRations)
                : "YUVA: [F] ile Sığınak Seç  •  [Tab]";
            GUI.Label(new Rect(card.x + 16, card.y + 216, card.width - 32, 18), denInfo, label);

            string surf = game.Snake.CurrentSurface == ArenaBuilder.SurfaceType.Mud ? "ÇAMUR"
                        : game.Snake.CurrentSurface == ArenaBuilder.SurfaceType.Sand ? "KUM"
                        : game.Snake.CurrentSurface == ArenaBuilder.SurfaceType.Snow ? "KAR"
                        : game.Snake.CurrentSurface == ArenaBuilder.SurfaceType.RockLedge ? "SİPER [X]" : "TOPRAK";
            int broodCount = game.Brood != null ? game.Brood.ActiveCount : 0;
            string extra = (game.Snake.IsPerched ? "TEPE PUSUSU" : surf) + "  •  YAVRU: " + broodCount + "/" + BroodSystem.MaxBroodlings + " [B]";
            GUI.Label(new Rect(card.x + 16, card.y + 236, card.width - 32, 18), extra, label);
        }

        private void DrawTopCompass(float w)
        {
            var bar = new Rect(w * 0.5f - 190, 16, 380, 40);
            GUI.DrawTexture(bar, panelTex);

            Vector3 fwd = game.Snake.Forward;
            float halfW = bar.width * 0.44f;
            float cx = bar.x + bar.width * 0.5f;

            // K/D/G/B ana yön işaretleri
            for (int i = 0; i < 4; i++)
            {
                float angle = SignedAngleY(fwd, CardinalDirs[i]);
                if (Mathf.Abs(angle) > 95f) continue;
                float x = cx + (angle / 95f) * halfW;
                GUI.Label(new Rect(x - 14, bar.y + 4, 28, 20), CardinalLabels[i], compassStyle);
            }

            // En yakın av göstergesi (beyaz), Altın Geyik (altın) ve yakın yırtıcı tehditleri (kırmızı nabızlı)
            DrawCompassBlip(game.NearestPreyPosition, fwd, cx, bar.y + 26, halfW, dotWhite, 7f);
            if (game.GoldenPrey != null && game.GoldenPrey.Alive)
                DrawCompassBlip(game.GoldenPrey.Position, fwd, cx, bar.y + 26, halfW, dotGold, 9f);
            var preds = game.ActivePredators;
            if (preds != null)
            {
                float threatPulse = 0.55f + Mathf.Abs(Mathf.Sin(Time.unscaledTime * 10f)) * 0.45f;
                Color prevC = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, threatPulse);
                for (int i = 0; i < preds.Count; i++)
                {
                    if (!preds[i].Active) continue;
                    Vector3 dp = preds[i].Position - game.Snake.Head.position;
                    dp.y = 0f;
                    if (dp.sqrMagnitude > 85f * 85f) continue;
                    float sz = preds[i].Archetype == PredatorArchetype.Bear ? 10.5f : 8.5f;
                    DrawCompassBlip(preds[i].Position, fwd, cx, bar.y + 26, halfW, dotPredator, sz);
                }
                GUI.color = prevC;
            }

            if (game.Sensory != null && game.Sensory.HasUrgentVibration)
                DrawCompassBlip(game.Sensory.UrgentVibPos, fwd, cx, bar.y + 26, halfW, dotCarcass, 10f);

            // Bölge, ıslaklık, kademe ve koordinat rozeti
            string zone = game.Snake.InWater
                ? "~ YÜZÜYOR"
                : (game.CurrentZoneName ?? "Açık Bozkır") + (game.Snake.Wetness > 0.25f ? "  •  ~ ISLAK" : "");
            Vector3 hp = game.Snake.Head.position;
            string lvl = game.Levels != null ? ("Kademe " + game.Levels.CurrentLevelNumber + " • " + game.Levels.CurrentBiomeName) : "";
            string coords = Mathf.RoundToInt(hp.x) + ", " + Mathf.RoundToInt(hp.z);
            string timeIcon = game.IsNight ? "☾ " : "";
            string stealthTag = game.Snake.StealthFactor > 0.55f ? "  •  ● GİZLİ" : "";
            string styleTag = game.Snake.Style == HuntingStyle.VenomBite ? "  •  [V] ZEHİR" : "  •  [V] BOĞMA";
            string thermalTag = game.Snake.ViperVisionActive ? "  •  [Q/E] TERMAL" : "";
            var badge = new Rect(w * 0.5f - 310, 60, 620, 26);
            GUI.DrawTexture(badge, panelTex);
            GUI.Label(badge, zone + stealthTag + "  •  " + timeIcon + game.TimeOfDayLabel + " (T)  •  " + game.WeatherLabel + " (O)" + styleTag + thermalTag + (lvl.Length > 0 ? "  |  " + lvl : "") + "  (" + coords + ")", badgeStyle);
        }

        private void DrawCompassBlip(Vector3 targetPos, Vector3 snakeFwd, float cx, float y, float halfW, Texture2D tex, float size)
        {
            Vector3 d = targetPos - game.Snake.Head.position;
            d.y = 0f;
            if (d.sqrMagnitude < 0.1f) return;
            float angle = SignedAngleY(snakeFwd, d.normalized);
            float clamped = Mathf.Clamp(angle / 95f, -1f, 1f);
            float x = cx + clamped * halfW;
            GUI.DrawTexture(new Rect(x - size * 0.5f, y - size * 0.5f, size, size), tex);
        }

        private void DrawMinimap(float w, float h)
        {
            const float size = 156f;
            const float radarRange = 165f;
            var map = new Rect(w - size - 16, h - size - 16, size, size);
            GUI.DrawTexture(map, panelTex);
            if (game.Arena == null) return;

            float half = game.Arena.HalfSize;
            float inner = size - 18f;
            float cx = map.x + size * 0.5f;
            float cy = map.y + size * 0.5f;
            float rPx = inner * 0.5f;
            Vector3 sp = game.Snake.Head.position;

            // Yakındaki nehir & göl yüzey noktaları (yerel radar)
            for (int i = -12; i <= 12; i++)
            {
                float wx = sp.x + i * 14f;
                if (Mathf.Abs(wx) > half) continue;
                float wz = WorldZones.RiverCenterZ(wx, half);
                float dx = wx - sp.x, dz = wz - sp.z;
                if (dx * dx + dz * dz < radarRange * radarRange)
                    GUI.DrawTexture(new Rect(cx + (dx / radarRange) * rPx - 2.5f, cy - (dz / radarRange) * rPx - 2.5f, 5f, 5f), dotRiver);
            }
            DrawRadarCircle(WorldZones.LakeCenterA(half), WorldZones.LakeRadiusA(half), sp, radarRange, cx, cy, rPx, dotRiver);
            DrawRadarCircle(WorldZones.LakeCenterB(half), WorldZones.LakeRadiusB(half), sp, radarRange, cx, cy, rPx, dotRiver);

            // Uzak sürü odak işaretleri (radar kenarına sabitlenir)
            var herds = game.Arena.HerdHotspots;
            if (herds != null)
            {
                for (int i = 0; i < herds.Length; i++)
                    DrawRadarEdgeMarker(herds[i], sp, radarRange, cx, cy, rPx - 3f, dotHerd, 5.5f);
            }

            if (game.Brood != null && game.Brood.HasBroodPing)
                DrawRadarEdgeMarker(game.Brood.BroodPingPos, sp, radarRange, cx, cy, rPx - 2f, dotLandmark, 7.5f);

            // Kaya sığınakları (deri değişimi noktaları) ve Ana Yuva
            var shelters = game.Arena.RockyShelters;
            if (shelters != null)
            {
                for (int i = 0; i < shelters.Length; i++)
                    DrawRadarEdgeMarker(shelters[i], sp, radarRange, cx, cy, rPx - 2f, dotShelter, 6.5f);
            }
            if (game.Den != null && game.Den.HasClaimedDen)
                DrawRadarEdgeMarker(game.Den.DenPosition, sp, radarRange, cx, cy, rPx - 2f, dotGold, 8.5f);
            if (game.EcoEvents != null)
            {
                if (game.EcoEvents.HasActiveCarcass)
                    DrawRadarEdgeMarker(game.EcoEvents.NearestCarcassPos, sp, radarRange, cx, cy, rPx - 3f, dotCarcass, 6.5f);
                if (game.EcoEvents.MigrationActive)
                    DrawRadarEdgeMarker(game.EcoEvents.MigrationPos, sp, radarRange, cx, cy, rPx - 3f, dotHerd, 8.0f);
            }
            if (game.Boss != null && game.Boss.Spawned && !game.Boss.Defeated)
            {
                float bp = 0.55f + Mathf.Abs(Mathf.Sin(Time.unscaledTime * 9f)) * 0.45f;
                Color prevB = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, bp);
                DrawRadarEdgeMarker(game.Boss.Position, sp, radarRange, cx, cy, rPx - 1f, dotPredator, 10.5f);
                GUI.color = prevB;
            }

            // 4 yön dağ geçidi anıtları
            var landmarks = game.Arena.CardinalLandmarks;
            if (landmarks != null)
            {
                for (int i = 0; i < landmarks.Length; i++)
                    DrawRadarEdgeMarker(landmarks[i], sp, radarRange, cx, cy, rPx - 1f, dotLandmark, 5f);
            }

            // Aktif avlar (renk kodlu)
            var prey = game.ActivePrey;
            Color prev = GUI.color;
            for (int i = 0; i < prey.Count; i++)
            {
                if (!prey[i].Alive) continue;
                float dx = prey[i].Position.x - sp.x;
                float dz = prey[i].Position.z - sp.z;
                Vector2 v = new Vector2(dx, dz) / radarRange;
                if (v.sqrMagnitude > 1f) v.Normalize();
                float sz = prey[i].IsDowned ? 6.5f : (prey[i].Spec.isGolden ? 7.5f : 4.5f);
                if (prey[i].IsDowned)
                {
                    float scavPulse = 0.55f + Mathf.Abs(Mathf.Sin(Time.unscaledTime * 7f)) * 0.45f;
                    GUI.color = new Color(1.0f, 0.72f, 0.18f, scavPulse);
                }
                else
                {
                    GUI.color = prey[i].Spec.blipColor;
                }
                GUI.DrawTexture(new Rect(cx + v.x * rPx - sz * 0.5f, cy - v.y * rPx - sz * 0.5f, sz, sz), dotWhite);
            }
            GUI.color = prev;

            // Rakip süper yırtıcılar (nabızlı kırmızı tehdit noktaları; ayı daha büyük)
            var preds = game.ActivePredators;
            if (preds != null)
            {
                float threatPulse = 0.55f + Mathf.Abs(Mathf.Sin(Time.unscaledTime * 10f)) * 0.45f;
                for (int i = 0; i < preds.Count; i++)
                {
                    if (!preds[i].Active) continue;
                    float dx = preds[i].Position.x - sp.x;
                    float dz = preds[i].Position.z - sp.z;
                    Vector2 v = new Vector2(dx, dz) / radarRange;
                    if (v.sqrMagnitude > 1f) v.Normalize();
                    float sz = preds[i].Archetype == PredatorArchetype.Bear ? 8.5f : 6.2f;
                    GUI.color = new Color(1f, 1f, 1f, threatPulse);
                    GUI.DrawTexture(new Rect(cx + v.x * rPx - sz * 0.5f, cy - v.y * rPx - sz * 0.5f, sz, sz), dotPredator);
                }
                GUI.color = prev;
            }

            // Yılan merkez ve yön noktası
            GUI.DrawTexture(new Rect(cx + game.Snake.Forward.x * 11f - 2f, cy - game.Snake.Forward.z * 11f - 2f, 4f, 4f), dotSnake);
            GUI.DrawTexture(new Rect(cx - 4f, cy - 4f, 8f, 8f), dotSnake);
            GUI.Label(new Rect(map.x + 6, map.y + 3, 56, 16), "RADAR", label);
        }

        private static void DrawRadarCircle(Vector2 center, float radius, Vector3 sp, float range, float cx, float cy, float rPx, Texture2D tex)
        {
            float dx = center.x - sp.x;
            float dz = center.y - sp.z;
            if (dx * dx + dz * dz > (range + radius) * (range + radius)) return;
            float px = cx + (dx / range) * rPx;
            float py = cy - (dz / range) * rPx;
            float sz = Mathf.Clamp((radius / range) * rPx * 1.8f, 6f, 34f);
            GUI.DrawTexture(new Rect(px - sz * 0.5f, py - sz * 0.5f, sz, sz), tex);
        }

        private static void DrawRadarEdgeMarker(Vector3 worldPos, Vector3 sp, float range, float cx, float cy, float rPx, Texture2D tex, float size)
        {
            Vector2 v = new Vector2(worldPos.x - sp.x, worldPos.z - sp.z) / range;
            if (v.sqrMagnitude > 1f) v.Normalize();
            GUI.DrawTexture(new Rect(cx + v.x * rPx - size * 0.5f, cy - v.y * rPx - size * 0.5f, size, size), tex);
        }

        private void DrawConstrictionMeter(float w, float h)
        {
            var box = new Rect(w * 0.5f - 165, h - 104, 330, 82);
            GUI.DrawTexture(box, panelTex);
            GUI.DrawTexture(new Rect(box.x + 12, box.y + 8, box.width - 24, 2f), boostTex);

            string targetName = game.Snake.ConstrictTarget.Spec.label.ToUpper();
            GUI.Label(new Rect(box.x + 14, box.y + 12, box.width - 28, 18), "BOĞMA: " + targetName, badgeStyle);
            DrawBar(new Rect(box.x + 16, box.y + 34, box.width - 32, 9), game.Snake.ConstrictionProgress, boostTex);
            DrawBar(new Rect(box.x + 16, box.y + 47, box.width - 32, 6), game.Snake.ConstrictionGrip,
                game.Snake.ConstrictionGrip < 0.35f ? hungerLowTex : staminaTex);

            var hintStyle = new GUIStyle(label) { fontSize = 11, alignment = TextAnchor.MiddleCenter };
            GUI.Label(new Rect(box.x + 8, box.y + 57, box.width - 16, 18), "Shift/Space: Sıkıştır   •   A/D: Bırak", hintStyle);
        }

        private void DrawStateOverlay(float w, float h)
        {
            if (game.State == GameState.Settings)
            {
                DrawSettingsOverlay(w, h);
                return;
            }

            if (game.State == GameState.Journal && game.Journal != null)
            {
                DrawJournalOverlay(w, h);
                return;
            }

            if (game.State == GameState.GameOver && game.Journal != null)
            {
                DrawRunRecapOverlay(w, h);
                return;
            }

            if (game.State == GameState.ChoosingPerk)
            {
                var pBox = new Rect(w * 0.5f - 290, h * 0.5f - 135, 580, 270);
                GUI.DrawTexture(pBox, panelTex);
                GUI.DrawTexture(new Rect(pBox.x + 80, pBox.y + 18, pBox.width - 160, 2f), dotShelter);
                var pTitle = new GUIStyle(title) { fontSize = 30 };
                GUI.Label(new Rect(pBox.x, pBox.y + 24, pBox.width, 46), "DERİ DEĞİŞİMİ EVRİMİ", pTitle);
                GUI.Label(new Rect(pBox.x + 24, pBox.y + 68, pBox.width - 48, 28), "Bir kalıcı özellik seç (1–4 veya tıkla):", subStyle);

                if (GUI.Button(new Rect(pBox.x + 28, pBox.y + 108, 256, 58), "[1] Boğucu Kas Sarmalı\n(+%40 boğma, kalın | -%6 hız)", btnStyle))
                    game.SelectPerk(SnakePerk.FasterConstriction);
                if (GUI.Button(new Rect(pBox.x + 296, pBox.y + 108, 256, 58), "[2] Hidrodinamik Pullar\n(+%28 yüzme, -%22 enerji | -%8 boğma)", btnStyle))
                    game.SelectPerk(SnakePerk.DeeperStamina);
                if (GUI.Button(new Rect(pBox.x + 28, pBox.y + 178, 256, 58), "[3] Çukur Organ Hassasiyeti\n(-%35 termal, 1.6× iz | +gizlilik)", btnStyle))
                    game.SelectPerk(SnakePerk.StealthCamouflage);
                if (GUI.Button(new Rect(pBox.x + 296, pBox.y + 178, 256, 58), "[4] Gelişmiş Zehir Bezi\n(+%55 zehir | +%15 termal yük)", btnStyle))
                    game.SelectPerk(SnakePerk.PotentVenom);
                return;
            }

            string head = null, sub = null;
            switch (game.State)
            {
                case GameState.Ready:
                    head = "WHITE MAMBA";
                    sub = "A/D: Dön  •  Shift/Space: Atılma  •  Q/E: Termal Görüş  •  V: Boğma/Zehir  •  O: Hava"
                        + "\nT: Gün/Gece  •  K: Deri (" + game.Snake.CurrentSkinName + ")  •  F: Kaya Sığınağında Deri Değiştir";
                    break;
                case GameState.Paused:
                    head = "DURAKLATILDI";
                    sub = "Devam etmek için P / Esc";
                    break;
                case GameState.GameOver:
                    head = game.LastDeathReason == DeathReason.Starved
                        ? "AÇLIKTAN TÜKENDİN"
                        : (game.LastDeathReason == DeathReason.Predator ? "YIRTICIYA YENİLDİN" : "OYUN BİTTİ");
                    sub = "Skor: " + game.Score + "   •   Avlanan: " + game.PreyHunted
                        + "   •   Mesafe: " + Mathf.RoundToInt(game.DistanceTraveled) + "m"
                        + "   •   En iyi: " + game.HighScore
                        + "\nYeniden avlanmak için Space / Enter veya tıkla";
                    break;
            }
            if (head == null) return;

            var box = new Rect(w * 0.5f - 350, h * 0.5f - 104, 700, 208);
            GUI.DrawTexture(box, panelTex);
            GUI.DrawTexture(new Rect(box.x + 120, box.y + 18, box.width - 240, 2), accentTex);
            GUI.Label(new Rect(box.x, box.y + 28, box.width, 76), head, title);
            GUI.Label(new Rect(box.x + 32, box.y + 112, box.width - 64, 76), sub, subStyle);
        }

        private void DrawSettingsOverlay(float w, float h)
        {
            var box = new Rect(w * 0.5f - 280, h * 0.5f - 175, 560, 350);
            GUI.DrawTexture(box, panelTex);
            GUI.DrawTexture(new Rect(box.x + 80, box.y + 16, box.width - 160, 2f), accentTex);
            var hStyle = new GUIStyle(title) { fontSize = 28 };
            GUI.Label(new Rect(box.x, box.y + 22, box.width, 40), "AYARLAR & ERİŞİLEBİLİRLİK (G)", hStyle);

            var s = GameSettings.Current;
            if (GUI.Button(new Rect(box.x + 36, box.y + 76, 488, 36), "Zorluk: " + s.GetDifficultyLabel(), btnStyle))
                s.CycleDifficulty();
            if (GUI.Button(new Rect(box.x + 36, box.y + 120, 488, 36), "Termal Palet: " + s.GetPaletteLabel(), btnStyle))
                s.CycleThermalPalette();
            if (GUI.Button(new Rect(box.x + 36, box.y + 164, 488, 36), "Yönlü Altyazılar: " + (s.Data.subtitlesEnabled ? "Açık" : "Kapalı"), btnStyle))
            {
                s.Data.subtitlesEnabled = !s.Data.subtitlesEnabled;
                s.Save();
            }

            GUI.Label(new Rect(box.x + 42, box.y + 212, 180, 26), "FOV: " + Mathf.RoundToInt(s.Data.cameraFov), label);
            if (GUI.Button(new Rect(box.x + 240, box.y + 210, 60, 28), "-", btnStyle)) { s.Data.cameraFov = Mathf.Clamp(s.Data.cameraFov - 4f, 48f, 78f); s.Save(); }
            if (GUI.Button(new Rect(box.x + 310, box.y + 210, 60, 28), "+", btnStyle)) { s.Data.cameraFov = Mathf.Clamp(s.Data.cameraFov + 4f, 48f, 78f); s.Save(); }

            GUI.Label(new Rect(box.x + 42, box.y + 248, 180, 26), "HUD Ölçek: " + s.Data.hudScale.ToString("0.00"), label);
            if (GUI.Button(new Rect(box.x + 240, box.y + 246, 60, 28), "-", btnStyle)) { s.Data.hudScale = Mathf.Clamp(s.Data.hudScale - 0.05f, 0.80f, 1.25f); s.Save(); }
            if (GUI.Button(new Rect(box.x + 310, box.y + 246, 60, 28), "+", btnStyle)) { s.Data.hudScale = Mathf.Clamp(s.Data.hudScale + 0.05f, 0.80f, 1.25f); s.Save(); }

            if (GUI.Button(new Rect(box.x + 180, box.y + 294, 200, 36), "Kapat (G / Esc)", btnStyle))
                game.CloseOverlayToPlay();
        }

        private void DrawJournalOverlay(float w, float h)
        {
            var box = new Rect(w * 0.5f - 330, h * 0.5f - 190, 660, 380);
            GUI.DrawTexture(box, panelTex);
            GUI.DrawTexture(new Rect(box.x + 80, box.y + 16, box.width - 160, 2f), accentTex);
            var hStyle = new GUIStyle(title) { fontSize = 28 };
            GUI.Label(new Rect(box.x, box.y + 22, box.width, 40), "SAHA GÜNLÜĞÜ / ANSİKLOPEDİ", hStyle);

            var d = game.Journal.Data;
            string[] preyNames = { "Tavşan", "Geyik", "Yaban Domuzu", "Altın Geyik", "Nehir Kurbağası", "Dağ Keçisi (Sırt)" };
            string[] predNames = { "Kurt (Sürü)", "Puma (Pusu)", "Ayı (Bölge)" };

            GUI.Label(new Rect(box.x + 30, box.y + 72, 280, 22), "AV TÜRLERİ", badgeStyle);
            for (int i = 0; i < 6; i++)
            {
                bool seen = i < d.preySeen.Length && d.preySeen[i];
                int kills = i < d.preyKills.Length ? d.preyKills[i] : 0;
                string row = seen ? (preyNames[i] + "  •  " + kills + " av") : "??? (Keşfedilmedi)";
                GUI.Label(new Rect(box.x + 36, box.y + 96 + i * 21, 280, 20), row, label);
            }

            GUI.Label(new Rect(box.x + 340, box.y + 72, 280, 22), "YIRTICILAR & BOSS", badgeStyle);
            for (int i = 0; i < 3; i++)
            {
                string row = d.predSeen[i] ? (predNames[i] + "  ✓") : "???";
                GUI.Label(new Rect(box.x + 346, box.y + 98 + i * 24, 280, 22), row, label);
            }
            string bossLine = d.bossSeen ? ("Kaya Pençe (Boss)  •  Zafer: " + d.bossesDefeated) : "Kadim Boss: ???";
            GUI.Label(new Rect(box.x + 346, box.y + 174, 280, 22), bossLine, label);

            GUI.Label(new Rect(box.x + 30, box.y + 236, 600, 22), "REKORLAR", badgeStyle);
            int bs = Mathf.RoundToInt(d.bestSurvivalSeconds);
            string rec = "En Uzun Yaşam: " + (bs / 60) + "dk " + (bs % 60) + "sn   •   En Uzun Boy: " + d.longestLength
                       + "   •   Biyom Avları (O/Ç/B/V): " + d.biomeKills[0] + "/" + d.biomeKills[1] + "/" + d.biomeKills[2] + "/" + d.biomeKills[3];
            GUI.Label(new Rect(box.x + 30, box.y + 266, 600, 44), rec, subStyle);
            GUI.Label(new Rect(box.x + 30, box.y + 332, 600, 24), "Kapatmak için Tab / J veya Esc", subStyle);
        }

        private void DrawRunRecapOverlay(float w, float h)
        {
            var box = new Rect(w * 0.5f - 340, h * 0.5f - 175, 680, 350);
            GUI.DrawTexture(box, panelTex);
            GUI.DrawTexture(new Rect(box.x + 100, box.y + 16, box.width - 200, 2f), accentTex);

            string head = game.LastDeathReason == DeathReason.Starved
                ? "AÇLIKTAN TÜKENDİN"
                : (game.LastDeathReason == DeathReason.Predator ? "YIRTICIYA YENİLDİN" : "OYUN BİTTİ");
            var hStyle = new GUIStyle(title) { fontSize = 36 };
            GUI.Label(new Rect(box.x, box.y + 24, box.width, 48), head, hStyle);

            var j = game.Journal;
            int sec = Mathf.RoundToInt(j.RunDuration);
            string hiTitle = game.Replay != null ? game.Replay.BestClipTitle : "Yok";
            string stats = "Skor: " + game.Score + "  (En iyi: " + game.HighScore + ")"
                         + "\nSüre: " + (sec / 60) + ":" + (sec % 60).ToString("00") + "   •   En Uzun: " + j.RunMaxLength
                         + "\nKüçük: " + j.KillsSmall + "  •  Orta: " + j.KillsMid + "  •  Büyük: " + j.KillsHeavy
                         + "\nNadir: " + j.KillsRare + "  •  Leş: " + j.KillsScavenged
                         + "\nBiyom (O/Ç/B/V): " + j.RunBiomeKills[0] + "/" + j.RunBiomeKills[1] + "/" + j.RunBiomeKills[2] + "/" + j.RunBiomeKills[3]
                         + "  •  Hakimiyet: %" + j.TerritoryDominancePercent
                         + "\nBoss: " + j.BossStatusLabel + "  •  Öne Çıkan: " + hiTitle;
            GUI.Label(new Rect(box.x + 36, box.y + 82, 410, 178), stats, subStyle);

            // 164x164 2D İz & Isı Haritası Recap
            var map = new Rect(box.x + 468, box.y + 86, 164, 164);
            GUI.DrawTexture(map, barBgTex);
            float cell = map.width / FieldJournal.HeatmapGrid;
            int maxHeat = 1;
            for (int i = 0; i < j.Heatmap.Length; i++) if (j.Heatmap[i] > maxHeat) maxHeat = j.Heatmap[i];

            Color prev = GUI.color;
            for (int gz = 0; gz < FieldJournal.HeatmapGrid; gz++)
            {
                for (int gx = 0; gx < FieldJournal.HeatmapGrid; gx++)
                {
                    int val = j.Heatmap[gz * FieldJournal.HeatmapGrid + gx];
                    int sVal = j.SensoryHeatmap[gz * FieldJournal.HeatmapGrid + gx];
                    if (val <= 0 && sVal <= 0) continue;
                    float t = Mathf.Clamp01((float)val / maxHeat);
                    if (sVal > 0 && val <= 0)
                        GUI.color = new Color(1.0f, 0.34f, 0.20f, 0.45f);
                    else
                        GUI.color = new Color(0.24f + t * 0.72f, 0.78f - t * 0.40f, 0.62f * (1f - t), 0.35f + t * 0.55f);
                    GUI.DrawTexture(new Rect(map.x + gx * cell, map.y + (FieldJournal.HeatmapGrid - 1 - gz) * cell, cell, cell), dotWhite);
                }
            }
            GUI.color = prev;

            for (int i = 0; i < j.TrailPoints.Count; i++)
            {
                Vector2 p = j.TrailPoints[i];
                float px = map.x + (p.x * 0.5f + 0.5f) * map.width;
                float py = map.y + (-p.y * 0.5f + 0.5f) * map.height;
                GUI.DrawTexture(new Rect(px - 1.5f, py - 1.5f, 3f, 3f), dotSnake);
            }
            for (int i = 0; i < j.KillPoints.Count; i++)
            {
                Vector2 p = j.KillPoints[i];
                float px = map.x + (p.x * 0.5f + 0.5f) * map.width;
                float py = map.y + (-p.y * 0.5f + 0.5f) * map.height;
                GUI.DrawTexture(new Rect(px - 2.5f, py - 2.5f, 5f, 5f), dotGold);
            }
            if (game.Replay != null && game.Replay.BestCount > 0 && game.Arena != null && game.Arena.HalfSize > 1f)
            {
                float inv = 1f / game.Arena.HalfSize;
                for (int i = 0; i < game.Replay.BestCount; i += 2)
                {
                    var rf = game.Replay.GetBestFrame(i);
                    float gx = map.x + (Mathf.Clamp(rf.headPos.x * inv, -1f, 1f) * 0.5f + 0.5f) * map.width;
                    float gy = map.y + (-Mathf.Clamp(rf.headPos.z * inv, -1f, 1f) * 0.5f + 0.5f) * map.height;
                    GUI.DrawTexture(new Rect(gx - 2f, gy - 2f, 4f, 4f), dotShelter);
                }
            }
            GUI.Label(new Rect(map.x, map.y + 168, map.width, 18), "İZ, ISI & GHOST REPLAY", label);
            if (j.Timeline.Count > 0)
            {
                int start = Mathf.Max(0, j.Timeline.Count - 3);
                string tl = "Zaman: ";
                for (int ti = start; ti < j.Timeline.Count; ti++)
                    tl += (ti > start ? "  •  " : "") + j.Timeline[ti];
                GUI.Label(new Rect(box.x + 36, box.y + 258, 420, 26), tl, label);
            }
            if (GUI.Button(new Rect(box.x + 36, box.y + 292, 188, 34), copiedNoticeTimer > 0f ? copiedNoticeTimerText : "JSON Özeti Kopyala", btnStyle))
            {
                GUIUtility.systemCopyBuffer = j.BuildShareableSummary(game.Score, game.PreyHunted, game.DistanceTraveled, hiTitle);
                copiedNoticeTimerText = "JSON Kopyalandı ✓";
                copiedNoticeTimer = 2.0f;
            }
            GUI.Label(new Rect(box.x + 236, box.y + 292, 420, 34), "Yeniden avlanmak için Space / Enter veya tıkla", subStyle);
        }

        private void Row(Rect card, float yOffset, string key, string val)
        {
            GUI.Label(new Rect(card.x + 16, card.y + yOffset, 100, 22), key, label);
            GUI.Label(new Rect(card.x + 106, card.y + yOffset, card.width - 122, 22), val, valueStyle);
        }

        private void DrawBar(Rect r, float value, Texture2D fillTex)
        {
            GUI.DrawTexture(r, barBgTex);
            var fill = r;
            fill.width *= Mathf.Clamp01(value);
            GUI.DrawTexture(fill, fillTex);
        }

        private static float SignedAngleY(Vector3 from, Vector3 to)
        {
            from.y = 0f; to.y = 0f;
            return Vector3.SignedAngle(from, to, Vector3.up);
        }

        private static Texture2D MakeSolid(Color c)
        {
            var t = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            t.SetPixel(0, 0, c);
            t.Apply();
            return t;
        }

        private static Texture2D MakeRoundedTex(int w, int h, int radius, Color fill, Color border)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            t.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Abs(x - (w - 1) * 0.5f) - (w * 0.5f - radius));
                    float dy = Mathf.Max(0f, Mathf.Abs(y - (h - 1) * 0.5f) - (h * 0.5f - radius));
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    if (dist > radius) t.SetPixel(x, y, Color.clear);
                    else if (dist > radius - 1.5f) t.SetPixel(x, y, border);
                    else t.SetPixel(x, y, fill);
                }
            }
            t.Apply();
            return t;
        }

        private void OnDestroy()
        {
            Texture2D[] all =
            {
                panelTex, btnTex, btnHoverTex, barBgTex, staminaTex, boostTex,
                hungerOkTex, hungerLowTex, accentTex, warnTex,
                dotWhite, dotGold, dotRiver, dotLandmark, dotSnake, dotHerd, dotPredator, dotShelter, dotCarcass
            };
            foreach (var tx in all) if (tx != null) Destroy(tx);
        }
    }
}
