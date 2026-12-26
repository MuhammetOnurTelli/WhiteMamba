using System;
using UnityEngine;

namespace Snake3D
{
    public enum DifficultyPreset
    {
        ArcadeHunt,
        WildernessSurvival,
        ApexNightmare
    }

    public enum ThermalPalette
    {
        ClassicThermal,
        ColorblindHighContrast,
        MonochromeHeat
    }

    /// <summary>
    /// Zorluk ön ayarları, erişilebilirlik (renk körü termal paletleri, altyazılar)
    /// ve kamera/HUD ayarlarını PlayerPrefs JSON olarak saklar.
    /// </summary>
    public class GameSettings
    {
        private const string SaveKey = "Snake3D.Settings.v1";

        [Serializable]
        public class SettingsData
        {
            public int difficulty = 1; // WildernessSurvival
            public int thermalPalette = 0;
            public bool subtitlesEnabled = true;
            public float cameraFov = 60f;
            public float cameraSmooth = 0.20f;
            public float hudScale = 1.0f;
        }

        private static GameSettings instance;
        public static GameSettings Current
        {
            get
            {
                if (instance == null)
                {
                    instance = new GameSettings();
                    instance.Load();
                }
                return instance;
            }
        }

        public SettingsData Data { get; private set; } = new SettingsData();
        public DifficultyPreset Difficulty { get { return (DifficultyPreset)Mathf.Clamp(Data.difficulty, 0, 2); } }
        public ThermalPalette Palette { get { return (ThermalPalette)Mathf.Clamp(Data.thermalPalette, 0, 2); } }

        public float HungerDrainMult
        {
            get
            {
                switch (Difficulty)
                {
                    case DifficultyPreset.ArcadeHunt: return 0.68f;
                    case DifficultyPreset.ApexNightmare: return 1.38f;
                    default: return 1.0f;
                }
            }
        }

        public float PredatorSpeedMult
        {
            get
            {
                switch (Difficulty)
                {
                    case DifficultyPreset.ArcadeHunt: return 0.85f;
                    case DifficultyPreset.ApexNightmare: return 1.18f;
                    default: return 1.0f;
                }
            }
        }

        public float StaminaDrainMult
        {
            get
            {
                switch (Difficulty)
                {
                    case DifficultyPreset.ArcadeHunt: return 0.75f;
                    case DifficultyPreset.ApexNightmare: return 1.22f;
                    default: return 1.0f;
                }
            }
        }

        public void Load()
        {
            string json = PlayerPrefs.GetString(SaveKey, string.Empty);
            if (!string.IsNullOrEmpty(json))
            {
                try
                {
                    var loaded = JsonUtility.FromJson<SettingsData>(json);
                    if (loaded != null) Data = loaded;
                }
                catch { Data = new SettingsData(); }
            }
            Data.cameraFov = Mathf.Clamp(Data.cameraFov, 48f, 78f);
            Data.cameraSmooth = Mathf.Clamp(Data.cameraSmooth, 0.08f, 0.40f);
            Data.hudScale = Mathf.Clamp(Data.hudScale, 0.80f, 1.25f);
        }

        public void Save()
        {
            PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(Data));
            PlayerPrefs.Save();
        }

        public void CycleDifficulty()
        {
            Data.difficulty = (Data.difficulty + 1) % 3;
            Save();
        }

        public void CycleThermalPalette()
        {
            Data.thermalPalette = (Data.thermalPalette + 1) % 3;
            Save();
        }

        public string GetDifficultyLabel()
        {
            switch (Difficulty)
            {
                case DifficultyPreset.ArcadeHunt: return "Arcade Av";
                case DifficultyPreset.ApexNightmare: return "Kabus Zirvesi";
                default: return "Vahşi Hayatta Kalma";
            }
        }

        public string GetPaletteLabel()
        {
            switch (Palette)
            {
                case ThermalPalette.ColorblindHighContrast: return "Yüksek Kontrast (Renk Körü)";
                case ThermalPalette.MonochromeHeat: return "Tek Renk Isı";
                default: return "Klasik Termal";
            }
        }

        public Color GetPreyThermalColor()
        {
            switch (Palette)
            {
                case ThermalPalette.ColorblindHighContrast: return new Color(1.0f, 0.88f, 0.12f) * 2.4f;
                case ThermalPalette.MonochromeHeat: return new Color(0.92f, 0.92f, 0.95f) * 2.0f;
                default: return new Color(1.0f, 0.44f, 0.08f) * 2.35f;
            }
        }

        public Color GetPredatorThermalColor()
        {
            switch (Palette)
            {
                case ThermalPalette.ColorblindHighContrast: return new Color(1.0f, 0.18f, 0.72f) * 2.75f;
                case ThermalPalette.MonochromeHeat: return new Color(1.0f, 1.0f, 1.0f) * 2.9f;
                default: return new Color(1.0f, 0.12f, 0.05f) * 2.75f;
            }
        }

        public Color GetWorldFilterColor()
        {
            switch (Palette)
            {
                case ThermalPalette.ColorblindHighContrast: return new Color(0.24f, 0.36f, 0.84f);
                case ThermalPalette.MonochromeHeat: return new Color(0.32f, 0.34f, 0.38f);
                default: return new Color(0.32f, 0.44f, 0.96f);
            }
        }
    }
}
