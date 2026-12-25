using UnityEngine;

namespace Snake3D
{
    /// <summary>
    /// Kurulumsuz, koyu cam (glassmorphism) kart tasarımlı ve her ekran oranına uyum sağlayan modern HUD.
    /// </summary>
    public class HudUI : MonoBehaviour
    {
        private GameManager game;
        private GUIStyle label, valueStyle, title, subStyle, btnStyle, badgeStyle;
        private Texture2D panelTex, btnTex, btnHoverTex, barBgTex, barFillTex, barBoostTex, accentTex;

        public void Init(GameManager manager)
        {
            game = manager;
            panelTex = MakeRoundedTex(64, 64, 14, new Color(0.05f, 0.07f, 0.09f, 0.72f), new Color(1f, 1f, 1f, 0.14f));
            btnTex = MakeRoundedTex(48, 36, 10, new Color(0.08f, 0.11f, 0.14f, 0.78f), new Color(1f, 1f, 1f, 0.18f));
            btnHoverTex = MakeRoundedTex(48, 36, 10, new Color(0.14f, 0.24f, 0.26f, 0.88f), new Color(0.32f, 0.92f, 0.74f, 0.55f));
            barBgTex = MakeSolid(new Color(1f, 1f, 1f, 0.14f));
            barFillTex = MakeSolid(new Color(0.24f, 0.88f, 0.68f, 0.95f));
            barBoostTex = MakeSolid(new Color(1.0f, 0.76f, 0.22f, 0.98f));
            accentTex = MakeSolid(new Color(0.28f, 0.90f, 0.68f, 0.85f));
        }

        private void EnsureStyles()
        {
            if (label != null) return;
            label = new GUIStyle(GUI.skin.label)
            {
                fontSize = 15,
                fontStyle = FontStyle.Normal,
                alignment = TextAnchor.MiddleLeft
            };
            label.normal.textColor = new Color(0.76f, 0.82f, 0.84f);

            valueStyle = new GUIStyle(label)
            {
                fontSize = 21,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleRight
            };
            valueStyle.normal.textColor = Color.white;

            badgeStyle = new GUIStyle(label)
            {
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            badgeStyle.normal.textColor = new Color(0.95f, 0.98f, 0.96f);

            title = new GUIStyle(label)
            {
                fontSize = 54,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            title.normal.textColor = Color.white;

            subStyle = new GUIStyle(label)
            {
                fontSize = 18,
                fontStyle = FontStyle.Normal,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true
            };
            subStyle.normal.textColor = new Color(0.84f, 0.89f, 0.90f);

            btnStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 15,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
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
            if (game == null) return;
            EnsureStyles();

            float scale = Mathf.Max(0.45f, Mathf.Min(Screen.height / 720f, Screen.width / 720f));
            float w = Screen.width / scale;
            float h = Screen.height / scale;
            Matrix4x4 old = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));

            // Sol üst skor/istatistik kartı
            var card = new Rect(16, 16, 232, 168);
            DrawPanel(card);
            GUI.DrawTexture(new Rect(card.x + 14, card.y + 12, card.width - 28, 2), accentTex);

            Row(card, 22, "SKOR", game.Score.ToString());
            Row(card, 50, "EN İYİ", game.HighScore.ToString());
            Row(card, 78, "UZUNLUK", game.Snake.Length.ToString());
            Row(card, 106, "KOMBO", "x" + game.Combo);

            // Stamina çubuğu
            GUI.Label(new Rect(card.x + 16, card.y + 131, 90, 18), game.Snake.Boosting ? "HIZLANMA!" : "ENERJİ", label);
            DrawBar(new Rect(card.x + 16, card.y + 150, card.width - 32, 8), game.Snake.Stamina, game.Snake.Boosting);

            // Orta üst biyom rozeti
            if (game.Levels != null)
            {
                var badge = new Rect(w * 0.5f - 108, 16, 216, 36);
                DrawPanel(badge);
                GUI.Label(badge, "Bölüm " + game.Levels.CurrentLevelNumber + "  •  " + game.Levels.CurrentBiomeName, badgeStyle);

                float alpha = game.Levels.BannerAlpha;
                if (alpha > 0.01f)
                {
                    Color prev = GUI.color;
                    GUI.color = new Color(1f, 1f, 1f, alpha);
                    var bRect = new Rect(w * 0.5f - 220, h * 0.16f, 440, 68);
                    DrawPanel(bRect);
                    var bStyle = new GUIStyle(title) { fontSize = 32 };
                    GUI.Label(bRect, "Bölüm " + game.Levels.CurrentLevelNumber + ": " + game.Levels.CurrentBiomeName, bStyle);
                    GUI.color = prev;
                }
            }

            // Sağ üst kontrol düğmeleri
            InputReader.BlockedCorner = new Vector2(188f, 126f) * scale;
            if (GUI.Button(new Rect(w - 172, 16, 156, 40), game.Muted ? "Ses: Kapalı (M)" : "Ses: Açık (M)", btnStyle))
            {
                game.ToggleMute();
                GUIUtility.keyboardControl = 0;
            }

            if ((game.State == GameState.Playing || game.State == GameState.Paused)
                && GUI.Button(new Rect(w - 172, 64, 156, 40), game.State == GameState.Paused ? "Devam (P)" : "Duraklat (P)", btnStyle))
            {
                game.TogglePause();
                GUIUtility.keyboardControl = 0;
            }

            // Durum kartları
            string head = null, sub = null;
            switch (game.State)
            {
                case GameState.Ready:
                    head = "YILAN 3D";
                    sub = "A / D veya ok tuşları: Dön   •   Shift / Space: Hızlan   •   C: Kamera\nBaşlamak için Space / Enter veya ekrana tıkla";
                    break;
                case GameState.Paused:
                    head = "DURAKLATILDI";
                    sub = "Devam etmek için P / Esc";
                    break;
                case GameState.GameOver:
                    head = "OYUN BİTTİ";
                    sub = "Skor: " + game.Score + "   •   En iyi: " + game.HighScore + "\nYeniden başlamak için Space / Enter veya tıkla";
                    break;
            }
            if (head != null)
            {
                var box = new Rect(w * 0.5f - 330, h * 0.5f - 102, 660, 204);
                DrawPanel(box);
                GUI.DrawTexture(new Rect(box.x + 120, box.y + 18, box.width - 240, 2), accentTex);
                GUI.Label(new Rect(box.x, box.y + 28, box.width, 76), head, title);
                GUI.Label(new Rect(box.x + 36, box.y + 112, box.width - 72, 74), sub, subStyle);
            }

            GUI.matrix = old;
        }

        private void Row(Rect card, float yOffset, string key, string val)
        {
            GUI.Label(new Rect(card.x + 16, card.y + yOffset, 100, 26), key, label);
            GUI.Label(new Rect(card.x + 106, card.y + yOffset, card.width - 122, 26), val, valueStyle);
        }

        private void DrawPanel(Rect r)
        {
            GUI.DrawTexture(r, panelTex);
        }

        private void DrawBar(Rect r, float value, bool boosting)
        {
            GUI.DrawTexture(r, barBgTex);
            var fill = r;
            fill.width *= Mathf.Clamp01(value);
            GUI.DrawTexture(fill, boosting ? barBoostTex : barFillTex);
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
                    if (dist > radius)
                    {
                        t.SetPixel(x, y, Color.clear);
                    }
                    else if (dist > radius - 1.5f)
                    {
                        t.SetPixel(x, y, border);
                    }
                    else
                    {
                        t.SetPixel(x, y, fill);
                    }
                }
            }
            t.Apply();
            return t;
        }

        private void OnDestroy()
        {
            Texture2D[] all = { panelTex, btnTex, btnHoverTex, barBgTex, barFillTex, barBoostTex, accentTex };
            foreach (var tx in all) if (tx != null) Destroy(tx);
        }
    }
}
