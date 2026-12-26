# White Mamba (Snake3D Realistic) — 1000×1000m Chunked LOD 3D Av Oyunu (Unity URP)

Unity 2022.3 LTS ve Unity 6 (URP) için geliştirilmiş **1000×1000m** oynanabilir (dış dağ ve uçurum sırtlarıyla **1080×1080m**) doğal, engebeli **3D vahşi doğa av oyunu**. Tüm yükseklik, eğim ve çarpışma sorguları **sıfır manuel Collider / MeshCollider / Raycast** ile deterministik **`TerrainField`** (`GetHeightAt`, `GetNormalAt`) ve **`SpatialGrid`** üzerinden çalışır.

## Öne Çıkan Özellikler

- **1000×1000m Parçalı (12×12 Chunk LOD) Doğal Arazi (`TerrainField`, `TerrainChunkManager`, `ArenaBuilder`)**:
  - 4-oktav fBm makro tepeler ve derin vadiler, açık başlangıç bozkırı, W/NW dağ sırtları, kıvrımlı ana nehir + **2 doğal göl çanağı (A/B)** ve dış çevreyi saran yükseltilmiş dağ/uçurum sınırı (yapay neon duvar yok).
  - Mesafeye göre **LOD0** (`28×28`, `<= 215m`), **LOD1** (`10×10`, `215..490m`), **culling** (`> 490m`), LOD çatlaklarını gizleyen alt etekler (`skirt`) ve kare başına max `3` yeni chunk üretimi.
  - Kare 0'da `SpatialGrid(10f)` içine kaydedilen **~540 ağaç** ve **~200 kaya**; çalı ve ot demetleriyle birlikte chunk bazında `Mesh.CombineMeshes` ile birleştirilmiş GPU-instanced görseller.
  - **Canlı Su Yüzeyi & Yüzme Mekaniği**: 128×128 prosedürel kayan dalga normal haritasıyla ışıldayan su yüzeyi; yılan derin göl ve nehirlerde batmadan **su yüzeyinde yüzer** (`InWater`).
- **Yaban Hayatı AI & Uzak Sürü Odakları (`PreyAI`, `PreySpawner`, `FoodSpawner`)**:
  - Oyuncu çevresinde streaming (`18m..115m`, `148m` ötesinde geri dönüşüm, aktif hedef `24`, havuz `35`): **Tavşan**, **Geyik**, **Yaban Domuzu** (aldatıcı `Charge` + `ZigZag`) ve nadir **Altın Geyik**.
  - Haritaya yayılmış **6 sürü odak noktası** (mor radar işaretleri); yaklaşıldığında daha değerli geyik ve yaban domuzu kümeleri doğar.
- **Açlık, Atılma (Strike) & Sindirim Döngüsü (`SnakeController`, `GameManager`)**:
  - Tek parça organik tüp gövde (`SnakeBodyMesh`) + 1024×1024 PBR engerek pul seti + açılır alt çeneli engerek başı (`SnakeHeadMesh`).
  - `Shift`/`Space` ilk basışta **`Strike`** atılma hamlesi (`2.15×` hız, `0.28 sn`, `1.6 sn` bekleme, `+0.48m` yakalama menzili), `hitstop`, kamera sarsıntısı ve katmanlı foley sesler (`AudioSynth`).
- **Yön Farkındalığı & Tepe Korumalı Kamera (`HudUI`, `ChaseCamera`)**:
  - Koyu cam HUD, **Açlık/Enerji/Atılma** çubukları, üst yön pusulası (`K/D/G/B` + av & Altın Geyik), koordinat/bölge rozeti ve **165m Yerel Av Radarı** (nehir/göller, avlar, anıtlar ve 6 uzak sürü işareti).
  - `ChaseCamera` hem hedef hem `SmoothDamp` sonrası ara noktaları kontrol ederek tepelerin altına girmez.
- **URP Görsel Kalite & Sıfır-Hata Denetimi (`VisualFactory`, `EnvironmentManager`, `PostProcessSetup`, `SnakeSky.shader`)**:
  - 4 dinamik biyom (**Orman → Çöl → Buzul → Volkan**), NaN-güvenli `SnakeSky.shader`, `_DETAIL_MULX2` (`160×160` CC0 detail map), `enableInstancing = true`, ACES/Bloom/Vignette/SMAA ve Unity 6.7 / 2022.3 için **0 hata, 0 uyarı**.

## Hızlı Kurulum (3 Adım)

1. Unity Hub'da **Universal 3D (URP)** şablonuyla bir proje aç (Unity 2022.3 LTS veya Unity 6 / 6000.x).
2. **`Snake3D_Scripts`** klasörünü **`Assets/`** klasörünün içine kopyala.
3. Üst menüden **`Tools > Snake3D > Create GameManager in Scene`** seçeneğine tıklayıp **Play (▶)**'e bas. *(Eski sahnede kayıtlı `GameManager` varsa `enforceMinimumWildernessSize = true` ile otomatik `1000×1000m` açılır.)*

Ayrıntılar: [Snake3D_Scripts/KURULUM.md](Snake3D_Scripts/KURULUM.md) · Asset kaynakları: [Snake3D_Scripts/ASSET_KAYNAKLARI.md](Snake3D_Scripts/ASSET_KAYNAKLARI.md)

## Kontroller

| İşlem | Tuş / Dokunmatik |
|---|---|
| Dönüş | `A` / `D`, Sol / Sağ ok tuşları, ekranın sol/sağ yarısına basma |
| **Atılma (Strike) & Hızlanma** | `Shift` / `Space`, iki parmakla basma |
| Kamera (Takip / Geniş Keşif) | `C` |
| Gün Işığı Modu | `T` |
| Yılan Derisi (`Beyaz Mamba`, `Zümrüt`, `Altın`, `Kara`) | `K` |
| Duraklat / Devam | `P` / `Esc` veya sağ üst düğme |
| Ses Aç / Kapat | `M` veya sağ üst düğme |
| Başla / Yeniden Başla | `Space` / `Enter` veya ekrana tıklama |
