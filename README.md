# Snake3D Realistic v5 (Unity URP)

Unity 2022.3 LTS ve Unity 6 (URP) için geliştirilmiş gerçekçi 3D Yılan oyunu. Eski küp/küre grafiklerin yerine **gerçek CC0 PBR dokular**, **HDRI gökyüzü kutuları**, **taranmış 3D FBX modeller**, **kesintisiz organik tüp yılan gövdesi**, **yontulmuş engerek başı** ve **ACES/Bloom/Vignette post-processing** içerir.

## Özellikler

- **Organik Yılan (`SnakeBodyMesh`, `SnakeHeadMesh`)**: Tek parça, sıfır-GC kesintisiz tüp gövde, 1024×1024 zümrüt engerek PBR pul seti (albedo + OpenGL normal + smoothness mask + AO), yeme yaklaşırken açılan alt çene ve titreşen çatallı dil.
- **4 Dinamik Biyom (`Levels`, `EnvironmentManager`)**: Her 5 yemde gerçek PBR zemin + HDRI gökyüzü + güneş ışığı + sis + ortam parçacıkları geçişi (**Orman → Çöl → Buzul → Volkan**; Volkan zemininde parlayan magma `_EmissionMap`).
- **Gerçek CC0 3D Modeller**: `food_apple.fbx` (normal ve altın bonus elma), `rock_boulder.fbx` ve `namaqualand_boulder_02.fbx` kaya engelleri ile çevre dekorları.
- **URP Post-Processing (`PostProcessSetup`)**: ACES Tonemapping, Bloom, Vignette, Color Adjustments ve SMAA Anti-Aliasing. Boost ve çarpışmada dinamik tepki verir.
- **Ses, Kamera & Arayüz**: Katmanlı foley sesler (`AudioSynth`, isteğe bağlı `Resources/Audio/` desteği), Perlin sarsıntılı takip/tepeden kamera (`ChaseCamera`) ve koyu cam arayüz (`HudUI`).
- **Otomatik İçe Aktarım (`Editor/Snake3DAssetImporter.cs`)**: NormalMap/Linear/HDR ayarlarını ve `SnakeBase.mat` + `SnakeSkyMat.mat` materyallerini Unity içinde otomatik oluşturur.

## Hızlı Kurulum (3 Adım)

1. Unity Hub'da **Universal 3D (URP)** şablonuyla bir proje aç (Unity 2022.3 LTS veya Unity 6 / 6000.x).
2. Bu repodaki **`Snake3D_Scripts`** klasörünü Unity projenin **`Assets/`** klasörünün içine kopyala.
3. Üst menüden **`Tools > Snake3D > Create GameManager in Scene`** seçeneğine tıklayıp **Play**'e bas.

Ayrıntılı kurulum ve özel model/ses değiştirme rehberi için [Snake3D_Scripts/KURULUM.md](Snake3D_Scripts/KURULUM.md) dosyasına bakabilirsin.

## Kontroller

| İşlem | Tuş / Dokunmatik |
|---|---|
| Dönüş | `A` / `D`, Sol / Sağ ok tuşları, ekranın sol/sağ yarısına basma |
| Hızlanma (Boost) | `Shift` / `Space`, iki parmakla basma |
| Kamera Açısı (Takip / Tepeden) | `C` |
| Duraklat / Devam | `P` / `Esc` veya sağ üst düğme |
| Ses Aç / Kapat | `M` veya sağ üst düğme |
| Başla / Yeniden Başla | `Space` / `Enter` veya ekrana tıklama |

## Lisans ve Asset Kaynakları

Pakete gömülü tüm dokular, HDRI gökyüzü haritaları ve 3D modeller **CC0 (Public Domain)** lisanslıdır (Poly Haven & ambientCG). Tam kaynak listesi için [Snake3D_Scripts/ASSET_KAYNAKLARI.md](Snake3D_Scripts/ASSET_KAYNAKLARI.md) dosyasına bakabilirsin.
