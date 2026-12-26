# Snake3D / White Mamba — Geniş Haritalı 3D Av Oyunu (Unity 2022.3+ / Unity 6, URP)

Klasik arcade yem toplama yapısından **120×120m geniş haritalı yaban hayatı av oyununa** dönüştürülmüştür. Tüm çarpışmalar **sıfır manuel Collider** gereksinimiyle **`SpatialGrid` (O(1) uzamsal karma ızgarası)** üzerinden matematiksel olarak hesaplanır.

## Hızlı Kurulum (3 Adım)

1. Unity Hub'da **Universal 3D (URP)** şablonuyla bir proje aç (Unity 2022.3 LTS veya Unity 6 / 6000.x).
2. **`Snake3D_Scripts`** klasörünü **`Assets/`** klasörünün içine kopyala.
   - `Editor/Snake3DAssetImporter.cs` scripti normal haritalarını, linear maskeleri, HDRI gökyüzlerini ve `Resources/SnakeBase.mat` + `Resources/SnakeSkyMat.mat` materyallerini otomatik ayarlar.
3. Üst menüden **`Tools > Snake3D > Create GameManager in Scene`** seçeneğine tıklayıp **Play (▶)**'e bas.

---

## Kontroller

| İşlem | Tuş / Dokunmatik |
|---|---|
| Dönüş | `A` / `D`, Sol / Sağ ok tuşları, ekranın sol/sağ yarısına basma |
| **Atılma (Strike) & Hızlanma** | `Shift` / `Space`, iki parmakla basma *(ilk basışta kısa mesafeli av yakalama hamlesi yapar)* |
| Kamera (Takip / Geniş Keşif) | `C` |
| Duraklat / Devam | `P` / `Esc` veya sağ üst düğme |
| Ses Aç / Kapat | `M` veya sağ üst düğme |
| Başla / Yeniden Başla | `Space` / `Enter` veya ekrana tıklama |

---

## Geniş Harita & Yaban Hayatı Av Sistemi

- **Harita Boyutu:** Varsayılan `arenaHalfSize = 60` (`120m × 120m`).
- **5 Bölge (`WorldZones.cs`):** Çayır, Orman Açıklığı (ağaç kümeleri), Nehir Kıyısı (sığ su + sazlıklar), Kayalık Sırt (CC0 kaya kümeleri) ve Kanyon Sınırı (4 ana yön anıtı + sınır yakınlık uyarısı).
- **Spatial Hash (`SpatialGrid.cs`):** Hücre boyutu `6m`; yılanın alt adımları ve tüm avların kaçınma yönlendirmeleri O(1) maliyetle çalışır.
- **Av Türleri (`PreyAI.cs` & `PreySpawner.cs` — havuz boyutu `24`, aktif hedef `16`):**
  - **Tavşan (Küçük Otçul):** Hızlı yan zıplamalar, toz izi (`+15` skor, `+1` büyüme, `+%22` açlık).
  - **Geyik (Orta Otçul):** Geniş kaçış yayları, toz izi (`+25` skor, `+2` büyüme, `+%34` açlık).
  - **Yaban Domuzu (Zırhlı/İri):** Kısa aldatıcı hamle (`Charge`) ve `ZigZag` (`+45` skor, `+3` büyüme, `+%48` açlık).
  - **Altın Geyik (Nadir):** Işıklı metalik altın boynuzlar (`+100` skor, `+4` büyüme, `+%75` açlık, tam enerji + hızlanma çılgınlığı).
- **Açlık & Atılma Döngüsü:** Açlık saniyede `%2` (`boost` sırasında `%2.8`) azalır. `Shift`/`Space` ilk basışta **Strike** (`2.15×` hız, `0.28 sn`, `1.6 sn` bekleme, `+0.48m` yakalama menzili) tetikler; yakalamada kısa `hitstop`, kamera sarsıntısı, parçacık patlaması ve ses efekti oynar.
- **Yön Farkındalığı (`HudUI.cs`):** Üstte yön pusulası (`K/D/G/B` + en yakın av ve Altın Geyik işareti), sağ altta minimap (nehir kıvrımı, anıtlar, yılan ve renk kodlu av noktaları).

---

## İsteğe Bağlı Özel 3D Modeller & Sesler

`GameManager` Inspector panelindeki isteğe bağlı alanlara `.fbx` / `.glb` prefablarını sürükleyebilirsin (Collider ekleme, otomatik normalize edilir):
- `headModelPrefab`, `rockModelPrefab`, `hazardModelPrefab`
- `rabbitModelPrefab`, `deerModelPrefab`, `boarModelPrefab`, `goldenStagModelPrefab`

`Assets/Snake3D_Scripts/Resources/Audio/` içine `eat`, `bonus`, `strike`, `turn`, `boost`, `crash`, `ambient` adlarında ses koyarsan `AudioSynth.cs` otomatik onları çalar.
