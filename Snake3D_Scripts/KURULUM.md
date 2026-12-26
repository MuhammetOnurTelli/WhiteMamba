# Snake3D / White Mamba — 1000×1000m Chunked LOD 3D Vahşi Doğa Av Oyunu (Unity 2022.3+ / Unity 6, URP)

**1000×1000m** oynanabilir (dış uçurum ve dağ sırtlarıyla **1080×1080m**) parçalı (**12×12 chunk LOD**) 3D vahşi doğa av oyunudur. Tüm yükseklik, eğim ve çarpışma sorguları **sıfır manuel Collider / MeshCollider / Raycast** ile deterministik **`TerrainField`** (`GetHeightAt`, `GetNormalAt`) ve **`SpatialGrid`** üzerinden çalışır.

## Hızlı Kurulum (3 Adım)

1. Unity Hub'da **Universal 3D (URP)** şablonuyla bir proje aç (Unity 2022.3 LTS veya Unity 6 / 6000.x).
2. **`Snake3D_Scripts`** klasörünü **`Assets/`** klasörünün içine kopyala.
3. Üst menüden **`Tools > Snake3D > Create GameManager in Scene`** seçeneğine tıklayıp **Play (▶)**'e bas.
   *(Eski sahnede kayıtlı `GameManager` varsa `enforceMinimumWildernessSize = true` sayesinde otomatik olarak `500` → `1000×1000m` boyutuna yükselir.)*

---

## Kontroller

| İşlem | Tuş / Dokunmatik |
|---|---|
| Dönüş | `A` / `D`, Sol / Sağ ok tuşları, ekranın sol/sağ yarısına basma |
| **Atılma (Strike) & Hızlanma** | `Shift` / `Space`, iki parmakla basma |
| Kamera (Takip / Geniş Keşif) | `C` |
| Gün Işığı Modu (Otomatik / Altın Saat / Öğle / Alacakaranlık / Şafak) | `T` |
| Yılan Derisi (Zümrüt Engerek / Beyaz Mamba / Altın Piton / Kara Mamba) | `K` |
| Duraklat / Devam | `P` / `Esc` veya sağ üst düğme |
| Ses Aç / Kapat | `M` veya sağ üst düğme |
| Başla / Yeniden Başla | `Space` / `Enter` veya ekrana tıklama |

---

## Dev Harita & Performans Mimarisi

- **Chunk Sistemi (`TerrainChunkManager.cs`):** `12×12` (`144` chunk, `90×90m` her biri).
  - `<= 215m`: **LOD0** (`28×28` ızgara) + chunk prop'ları aktif.
  - `215m..490m`: **LOD1** (`10×10` ızgara), prop'lar `270m` ötesinde gizlenir.
  - `> 490m`: chunk tamamen kapatılır (`SetActive(false)`). Alt etekler (`skirt`) LOD çatlaklarını gizler. Kare başına en fazla `3` yeni chunk/prop üretimi yapılır.
- **Arazi (`TerrainField.cs`):** `arenaHalfSize = 500`, `RimPadding = 40` (`1080×1080m`), `WaterLevel = -0.50f`. 4-oktav fBm tepeler ve derin vadiler, açık başlangıç bozkırı, W/NW dağ sırtları, kıvrımlı nehir + 2 doğal göl çanağı (A/B) ve dış uçurum/dağ sınırı.
- **Prop & GPU Instancing:** `~540` ağaç, `~200` kaya oluşumu (tümü kare 0'da `SpatialGrid(cellSize: 10f)` içine kaydedilir), çalı ve ot demetleri chunk bazında `Mesh.CombineMeshes` ile birleştirilir; tüm materyallerde `enableInstancing = true` açıktır.
- **Yaban Hayatı Streaming (`PreySpawner.cs`):** Havuz `44`, aktif hedef `26`. Avlar oyuncu çevresinde (`18m..115m`) canlı üretilir ve `148m` ötesine gidenler geri dönüştürülür: **Tavşan**, **Geyik** (uyarılma ölçeri + sürü uyumu), **Yaban Domuzu** (`Charge` + `ZigZag`), **Nehir Kurbağası** (kıyı/su kenarında doğar, `+0.35` anlık enerji/nem yenileme) ve nadir **Altın Geyik**. `HudUI` sağ alttaki **165m Yerel Av Radarı** nehir/gölleri, yakındaki avları, Altın Geyiği, yön anıtlarını, **6 uzak sürü odak noktasını** ve **nabızlı kırmızı yırtıcı tehditlerini** gösterir.
- **Rakip Süper Yırtıcılar (`PredatorAI.cs`, `PredatorSpawner.cs`):** Havuz `7` (**Kurt ×3**, **Puma ×2**, **Ayı ×2**), aktif hedef `5`.
  - **Kurt:** sürü halinde yanlardan sarma (`flanking`), küçük avları (`Tavşan`/`Nehir Kurbağası`) çalabilir, atılma öncesi hırlama uyarısı.
  - **Puma:** alçalarak pusu kurma, yüksek hızlı atılma (`12.2 m/s`).
  - **Ayı:** tepe/sırt bölgesi koruyucu (`40m` yarıçap), şaha kalkarak kükreme uyarısı.
  - **Adil Çatışma & Karşı Hamle (Counter-Strike):** Yırtıcı darbesi `3–4` segment kaybı, stamina düşüşü, geri tepme ve `1.8 sn` dokunulmazlık verir (yalnızca boy `<= 4` ise ölümcüldür). **`Shift`/`Space` Strike aktifken** Kurt veya Puma'ya kafa kafaya atılmak yırtıcıyı `5 sn` püskürtür ve **`+60` skor** kazandırır.
- **Anatomi, Islaklık & Hareket:** Üst damakta açılır fildişi zehir dişleri, zehir bezi yanakları, ince boyun → kaslı orta gövde → uzun kırbaç kuyruk profili, yokuş/atılmaya duyarlı `concertina/serpentine` yürüyüş ve suda/kıyıda ıslak parlaklık (`~ ISLAK` göstergesi, karada `~9 sn`'de kurur).
- **Kamera & Fizik:** `SnakeController` alt adım içinde (`120 Hz`) yüksekliği günceller; `ChaseCamera` hem hedef hem `SmoothDamp` sonrası ara noktaları kontrol ederek tepelerin altına girmez.
- **İsteğe Bağlı Model Kancaları (`GameManager` Inspector):** `rabbitModelPrefab`, `deerModelPrefab`, `boarModelPrefab`, `goldenStagModelPrefab`, `frogModelPrefab`, `wolfModelPrefab`, `cougarModelPrefab`, `bearModelPrefab`.
