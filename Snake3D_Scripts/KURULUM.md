# Snake3D Realistic v5 — Kurulum Rehberi (Unity 2022.3+ / Unity 6, URP)

Bu paket, v4 sürümündeki basit küp/küre grafiklerini gerçek **CC0 PBR dokular**, **gerçek HDRI gökyüzü kutuları**, **gerçek taranmış 3D FBX modeller**, **kesintisiz organik tüp yılan gövdesi**, **yontulmuş engerek başı** ve **URP post-processing (ACES + Bloom + Vignette)** ile baştan yeniler.

## Hızlı Kurulum (3 Adım)

1. Unity Hub'da **Universal 3D (URP)** şablonuyla bir proje aç (Unity 2022.3 LTS veya Unity 6 / 6000.x).
2. **`Snake3D_Scripts`** klasörünü Unity projenin **`Assets/`** klasörünün içine sürükle (eski `Snake3D_Scripts` klasörün varsa önce silip bunu koy).
   - `Editor/Snake3DAssetImporter.cs` scripti otomatik çalışır:
     - Tüm `*_normal.*` dokularını **Normal Map** olarak işaretler.
     - Tüm `*_mask.*` ve `*_ao.*` dokularını **Linear (sRGB kapalı)** olarak ayarlar.
     - Tüm `Skyboxes/*.hdr` dosyalarını **Clamp / HDR** gökyüzü ayarıyla içe aktarır.
     - `Resources/SnakeBase.mat` ve `Resources/SnakeSkyMat.mat` şablon materyallerini otomatik oluşturur.
3. Üst menüden **`Tools > Snake3D > Create GameManager in Scene`** seçeneğine tıkla (veya boş bir objeye `GameManager` scriptini ekle) ve **Play**'e bas!

> Materyal ayarlarını elle yenilemek istersen: **`Tools > Snake3D > Prepare Realistic Materials`**

---

## Kontroller

| İşlem | Tuş / Dokunmatik |
|---|---|
| Dönüş | `A` / `D`, Sol / Sağ ok tuşları, ekranın sol/sağ yarısına basma |
| Hızlanma (Boost) | `Shift` / `Space`, iki parmakla basma |
| Kamera Açısı (Takip / Tepeden) | `C` |
| Duraklat / Devam | `P` / `Esc` veya sağ üst düğme |
| Ses Aç / Kapat | `M` veya sağ üst düğme |
| Başla / Yeniden Başla | `Space` / `Enter` veya ekrana tıklama |

---

## Kendi Modellerini ve Seslerini Kullanma (İsteğe Bağlı)

`GameManager` Inspector panelindeki isteğe bağlı alanlara Unity Asset Store'dan indirdiğin herhangi bir prefabı sürükleyip bırakabilirsin (Collider ekleme, scriptler otomatik normalize eder):

- **Head Model Prefab**: Özel yılan kafası (+Z ileri bakmalı)
- **Food Model Prefab**: Normal yem modeli (varsayılan: CC0 `food_apple.fbx`)
- **Golden Model Prefab**: Altın bonus yem modeli (varsayılan: metalik altın `food_apple.fbx`)
- **Rock Model Prefab**: Engel ve çevre kaya modeli (varsayılan: CC0 `boulder_01.fbx` ve `namaqualand_boulder_02.fbx`)
- **Hazard Model Prefab**: Gezen tehlike küresi (varsayılan: yontulmuş dikenli obsidyen küre)

### Özel Ses Dosyaları
`Assets/Snake3D_Scripts/Resources/Audio/` klasörü oluşturup aşağıdaki isimlerde `.wav`/`.ogg`/`.mp3` koyarsan `AudioSynth.cs` otomatik onları çalar:
- `eat`, `bonus`, `turn`, `boost`, `crash`, `ambient`

---

## Neler Yenilendi? (v4 → v5)

- **Yılan**: Küre zinciri yerine tek parça, sıfır-GC **kesintisiz organik tüp mesh** (`SnakeBodyMesh.cs`), düzleşmiş karın pulları, yüksek çözünürlüklü 1024×1024 **zümrüt engerek PBR pul seti** (albedo + OpenGL normal + smoothness mask + AO), yontulmuş kaşlı/burun delikli/dikey yarık gözlü **3D engerek başı** (`SnakeHeadMesh.cs`), yeme yaklaşırken **açılan alt çene** ve titreşen çatallı dil.
- **Zemin ve Biyomlar**: Her 5 yemde gerçek PBR doku + gerçek HDRI gökyüzü + güneş ışığı + sis + ortam parçacıkları geçişi (**Orman → Çöl → Buzul → Volkan**; Volkan zemininde parlayan magma `_EmissionMap` aktiftir!).
- **Engeller & Yemler**: Gerçek taranmış CC0 3D modeller (`food_apple_01`, `boulder_01`, `namaqualand_boulder_02`), taş bordürlü arena duvarı, çevre dekor kayaları ve zemin temas ışıklı/halkalı elma.
- **Görsel Kalite**: URP Global Volume (`PostProcessSetup.cs`) ile **ACES Tonemapping**, **Bloom**, **Vignette**, **Color Adjustments** ve **SMAA Anti-Aliasing**. Boost ve çarpışmada dinamik tepki verir.
- **Kamera & Ses**: Perlin kamera sarsıntısı + hızlanma FOV efekti + katmanlı organik foley sesleri (elma çıtırtısı, kristal arpej, pul hışırtısı, rüzgâr).
- **Arayüz**: Koyu cam (dark-glass) yuvarlak köşeli kartlar, biyom rozeti ve boost parıltılı enerji çubuğu (`HudUI.cs`).
