# White Mamba (Snake3D Realistic) — Unity URP

Unity 2022.3 LTS ve Unity 6 (URP) için geliştirilmiş **120×120m geniş haritalı 3D yaban hayatı av oyunu**. Tüm çarpışmalar **sıfır manuel Collider** gereksinimiyle **`SpatialGrid` (O(1) uzamsal karma ızgarası)** üzerinden matematiksel olarak hesaplanır.

## Özellikler

- **Geniş 3D Dünya & 5 Bölge (`WorldZones`, `ArenaBuilder`, `SpatialGrid`)**:
  - `120m × 120m` (`arenaHalfSize = 60f`) dünya ölçekli PBR zemin ve `6m` hücreli O(1) statik engel karma ızgarası.
  - **Çayır**, **Orman Açıklığı** (ağaç kümeleri), **Nehir Kıyısı** (sığ su + sazlıklar), **Kayalık Sırt** (CC0 kaya oluşumları) ve **Kanyon Sınırı** (4 yön anıtı + sınır yakınlık uyarısı).
- **Yaban Hayatı Av AI Sistemi (`PreyAI`, `PreySpawner`, `FoodSpawner`)**:
  - Havuzlanmış 4 av türü (prosedürel eklemli URP/`SnakeBase` görseller + isteğe bağlı `.fbx`/`.glb` prefab kancaları):
    - **Tavşan** (küçük otçul, yan zıplamalar, toz izi)
    - **Geyik** (orta otçul, geniş kaçış yayları, toz izi)
    - **Yaban Domuzu** (zırhlı/iri, kısa aldatıcı `Charge` + `ZigZag`)
    - **Altın Geyik** (nadir, ışıklı metalik altın boynuz, tam enerji + hızlanma çılgınlığı)
- **Açlık, Atılma (Strike) & Sindirim Döngüsü (`SnakeController`, `GameManager`)**:
  - Tek parça organik tüp gövde (`SnakeBodyMesh`) + 1024×1024 PBR engerek pul seti + yeme yaklaşırken açılan alt çene (`SnakeHeadMesh`).
  - Yavaşça azalan **Açlık (`Hunger`)** göstergesi; `Shift`/`Space` ilk basışta **`Strike`** atılma hamlesi (`2.15×` hız, `0.28 sn`, `1.6 sn` bekleme, `+0.48m` yakalama menzili).
  - Vuruş hissi: kısa `hitstop`, Perlin kamera sarsıntısı, parçacık patlaması ve katmanlı foley ses (`AudioSynth`).
- **Yön Farkındalığı & Modern HUD (`HudUI`)**:
  - Koyu cam paneller, **Açlık / Enerji / Atılma** çubukları, **Avlanan / Skor / En İyi / Uzunluk / Kombo**, **bölge & kademe rozeti**, **sınır uyarısı**, **üst yön pusulası** (`K/D/G/B` + en yakın av / Altın Geyik) ve **sağ alt minimap**.
- **URP Görsel Kalite (`EnvironmentManager`, `PostProcessSetup`, `Editor/Snake3DAssetImporter`)**:
  - 4 dinamik biyom atmosferi (**Orman → Çöl → Buzul → Volkan**; Volkan'da parlayan magma `_EmissionMap`), HDRI gökyüzü kutuları, **ACES Tonemapping**, **Bloom**, **Vignette**, **SMAA** ve otomatik Unity materyal/doku ayarlayıcı.

## Hızlı Kurulum (3 Adım)

1. Unity Hub'da **Universal 3D (URP)** şablonuyla bir proje aç (Unity 2022.3 LTS veya Unity 6 / 6000.x).
2. **`Snake3D_Scripts`** klasörünü Unity projenin **`Assets/`** klasörünün içine kopyala.
3. Üst menüden **`Tools > Snake3D > Create GameManager in Scene`** seçeneğine tıklayıp **Play (▶)**'e bas. *(Mevcut sahnede eski `GameManager` varsa Inspector'dan `Arena Half Size` değerini `60` olarak kontrol et.)*

Ayrıntılı rehber: [Snake3D_Scripts/KURULUM.md](Snake3D_Scripts/KURULUM.md)

## Kontroller

| İşlem | Tuş / Dokunmatik |
|---|---|
| Dönüş | `A` / `D`, Sol / Sağ ok tuşları, ekranın sol/sağ yarısına basma |
| **Atılma (Strike) & Hızlanma** | `Shift` / `Space`, iki parmakla basma |
| Kamera (Takip / Geniş Keşif) | `C` |
| Duraklat / Devam | `P` / `Esc` veya sağ üst düğme |
| Ses Aç / Kapat | `M` veya sağ üst düğme |
| Başla / Yeniden Başla | `Space` / `Enter` veya ekrana tıklama |

## Lisans ve Asset Kaynakları

Pakete gömülü tüm dokular, HDRI gökyüzü haritaları ve 3D modeller **CC0 (Public Domain)** lisanslıdır (Poly Haven & ambientCG). Ayrıntılar: [Snake3D_Scripts/ASSET_KAYNAKLARI.md](Snake3D_Scripts/ASSET_KAYNAKLARI.md).
