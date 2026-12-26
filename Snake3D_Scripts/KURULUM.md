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
- **Yaban Hayatı Streaming (`PreySpawner.cs`):** Havuz `35`, aktif hedef `24`. Avlar oyuncu çevresinde (`18m..115m`) canlı üretilir ve `148m` ötesine gidenler geri dönüştürülür. `HudUI` sağ alttaki **165m Yerel Av Radarı** nehir/gölleri, yakındaki avları, Altın Geyiği, yön anıtlarını ve **6 uzak sürü odak noktasını** (mor kenar işaretleri) gösterir.
- **Kamera & Fizik:** `SnakeController` alt adım içinde (`120 Hz`) yüksekliği günceller; `ChaseCamera` hem hedef hem `SmoothDamp` sonrası ara noktaları kontrol ederek tepelerin altına girmez.
