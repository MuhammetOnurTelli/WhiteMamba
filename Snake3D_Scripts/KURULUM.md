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
| **Termal / Engerek Görüşü (Viper Vision)** | `Q` / `E` |
| **Av Stili (Boğma / Zehirli Isırık)** | `V` |
| **Kaya Sığınağında Deri Değiştir / Ana Yuva** | `F` (seçim: `1–4`) |
| **Saha Günlüğü / Ansiklopedi** | `Tab` / `J` |
| **Dünya Olayı Değiştir (Sis/Rüzgar/Sel/Sıcak)** | `U` |
| **Yavru Çıkar / Mod (Koruma ↔ İz Sürme)** | `B` |
| **Tepe/Kaya Pusu Konumu** | `X` |
| **Fotoğraf / Gözlem Kamerası** | `H` / `F2` |
| **Ayarlar & Erişilebilirlik** | `G` / `F1` |
| **Yeraltı Tünelinden Geç (Kaya Sığınağı)** | `Z` |
| Gün/Gece Döngüsü | `T` |
| Hava Durumu (Açık / Sisli / Yağmurlu) | `O` |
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
- **Ekoloji Fraksiyon Matrisi (`EcologyRules.cs`):**
  - **Kurt / Puma:** `Tavşan`, `Nehir Kurbağası` ve `Geyik` avlarlar (avlar yırtıcılardan da kaçar); **Ayı** bölgesine (`18–20m`) asla saldırmaz, mesafeyi koruyarak geri çekilir (`Yield`). Yılan zayıfsa (`Uzunluk < 14`, `Açlık < %45`, `Enerji < %35`) veya av boğuyorsa kurtlar daha saldırgan yaklaşır.
  - **Ayı:** tepe/sırt bölgesini (`40m`) korur, küçük avları görmezden gelir ve yaklaşan Kurt/Puma'ları uzaklaştırır.
  - **Leş / Fırsat Ganimeti (`Kill-Steal`):** Kurt veya Puma bir avı devirdiğinde av `12 sn` boyunca yerde parlayan sarı leş olarak kalır (radarda nabızlı kehribar nokta); oyuncu kaparsa boğmadan anında yutar ve **`+15` ekstra skor** kazanır.
- **Boğma & Yutma Döngüsü (`Constriction & Bolus`):**
  - Küçük/sucul avlar (`Tavşan`, `Nehir Kurbağası`, `Leş`) anında yakalanıp yutulur.
  - Orta/büyük canlı avlar (**Geyik `1.35 sn`**, **Altın Geyik `1.65 sn`**, **Yaban Domuzu `1.90 sn`**) **boğma sarmalı** gerektirir: yılan avın etrafına sarılır, `Shift/Space` basılı tutmak staminayı hafif harcayarak sıkmayı hızlandırır (`A/D` basılı tutmak bırakır). Yutma sırasında alt çene `49°`'ye kadar açılır ve avın **sindirim şişkinliği (bolus)** boyun/gövdeden yavaşça kuyruğa ilerler.
- **Anatomi, Islaklık & Hareket:** Üst damakta açılır fildişi zehir dişleri, zehir bezi yanakları, ince boyun → kaslı orta gövde → uzun kırbaç kuyruk profili, yokuş/atılmaya duyarlı `concertina/serpentine` yürüyüş ve suda/kıyıda ıslak parlaklık (`~ ISLAK` göstergesi, karada `~9 sn`'de kurur).
- **Duyusal Avlanma, Gece/Gündüz & Dinamik Hava:**
  - **Termal Görüş (`Q`/`E`):** Enerji harcar; araziyi soğuk mavi/mora çekerken sıcakkanlı avları turuncu-kehribar, rakip yırtıcıları kızıl-kırmızı parlatır.
  - **Çatallı Dil & Koku İzleri:** Her dil hareketi (`TongueFlick`) havuzlanmış koku izlerini görünürleştirir; yağmur (`O`) zemini/pulları ıslatıp karartır ve koku izlerini yavaşça siler.
  - **Gece/Gündüz (`T`):** Gece görünürlük düşer, tavşan/geyikler uyku moduna (`%52` algılama) girerek pusuya açık hale gelir; yıldızlı gece gökyüzü (`SnakeSky.shader`) devreye girer.
- **Deri Değişimi, Zehir & Gizlilik/Yüzme:**
  - Her 4 avda bir deri matlaşır; radardaki mavi **Kaya Sığınağına** girip **`F`** ile deri değiştirerek **`1–4`** kalıcı özelliklerinden biri seçilir (`Hızlı Boğma`, `Derin Dayanıklılık`, `Gölge Kamuflaj`, `Güçlü Zehir`).
  - **`V`** ile **Zehirli Isırık** moduna geçilebilir: büyük avlar zehirlenip toksik yeşil iz bırakarak zayıflar ve yere yığılır.
  - Uzun çim/çalı alanlarında yavaş ilerlemek gizlilik (`● GİZLİ`) sağlar, `Shift/Space` ile **Pusu (`1.35×` skor)** vurulabilir; suda yüzmek **`1.18×`** hız kazandırır.
- **Ana Yuva & Erzak Depolama (`TerritoryDenSystem.cs`):** Kaya sığınaklarından biri **`F`** ile Ana Yuva olarak sahiplenilir; tokken (`>= %80`) yakalanan avlar çantaya (`0/3`) alınıp yuvaya (`0/6`) depolanır. Yuvadan uzak (`> 75m`) ve korumasız (`> 45 sn`) kalırsa çakallar erzak çalabilir.
- **Leş Çürümesi, Leşçiller & Göç Dalgaları (`EcosystemEvents.cs`):** Taze → Talan Edilmiş → Kemik aşamalarında çürüyen havuzlanmış leşler, üstünde dönen leşçil kuşlar (`SkyFlock`), yerdeki çakallar ve vadiden geçen **5'li geyik göç dalgaları**.
- **Dünya Olayları & Dikey Av Taktikleri (`U`):** Yoğun Vadi Sisi (`2.35×`), Şiddetli Rüzgar, **Ani Sel** (su seviyesi `+0.92m` yükselir) ve Kurak Sıcak Dalgası (`1.45×` açlık). Yokuş aşağı `Strike` (**`YAMAÇ PUSU`**, `1.18×` hız, `+0.35m` yakalama, **`1.40×` skor**) ve kaya/ağaç pusu koridorları.
- **Kadim Bölge Bossu (`ApexBossAI.cs`):** `5` av / `350` skor / `14` uzunlukta kuzeybatı sırtında **`KADİM SIRT AYISI — KAYA PENÇE`** uyanır (`4` zırh çubuğu, kükreme + hücum koridoru + zayıf an; yenilince **`+600` skor** ve anında deri değişimi hakkı).
- **Saha Günlüğü & Koşu Sonu Özet Haritası (`FieldJournal.cs`):** `Tab`/`J` ile kalıcı JSON ansiklopedi; Game Over'da hayatta kalma süresi, tür kırılımları, boss durumu ve **`12×12` ısı haritalı 2D iz recap kartı**.
- **Yavrular & Sürü Morali (`BroodSystem.cs`, `PredatorSpawner.cs`):** Boy `>= 10` iken Ana Yuva'da **`B`** ile en fazla `3` yavru çıkarılır (koruma modunda çakal hırsızlığını `%75` yavaşlatır; eşlik modunda `45m` içindeki avları radara işaretler). Kurt sürüsünde **Alfa** geri püskürtülürse diğer kurtların morali düşer ve dağılırlar.
- **Zemin Tutuşu, Tepe Pususu & Yaralanma:** `Çamur`/`Kum`/`Kar` hız ve dönüş yarıçapını etkiler; yüksek kaya kenarlarında **`X`** ile **Tepe Pususu** açılır (`Shift/Space` ile **`1.55×` atılma**). Yaralı av/yırtıcılar topallayıp kan/koku izi bırakır ve boğmadan bitirilebilir.
- **Titreşim Algısı, Çukur Organı & Yeraltı Tünelleri (`SensorySenseSystem.cs`, `TunnelNetwork.cs`):** Koşan sürüler/avlar ve atılan yırtıcılar zeminde genişleyen titreşim halkaları (`VibPool=18`) yayar. **Termal Görüş (`Q`/`E`)** açıkken hareketli avların bıraktığı **sıcak ayak izleri** (`PrintPool=40`) görünür. Kaya sığınakları **`0↔1`** ve **`2↔3`** yeraltı tünelleriyle bağlanır (`Z`: mağara çıkışı `4 sn` pusu bonusu, ses boğma/yankı).
- **Dallanan Mutasyonlar & Metabolizma:** Deri değişiminde takaslı 4 mutasyon (**Boğucu Kas Sarmalı**, **Hidrodinamik Pullar**, **Çukur Organ Hassasiyeti**, **Gelişmiş Zehir Bezi** — görsel deri/kalınlık farkıyla). Eski leş mide bulantısı yapar, sıcak/soğuk hava metabolik stres oluşturur (suya girmek/yuvada ısınmak iyileştirir).
- **Ayrık Servis Kayıt Defteri & Çoklu Boss (`RuntimeServices.cs`, `ApexBossAI.cs`):** Tüm alt sistemler `RuntimeServices` üzerinden hot-reload güvenli şekilde paylaşılır. `6.` av türü **Dağ Keçisi (`Ibex`)** kayalık sırtlarda yaşar ve **Puma** tarafından da avlanabilir. İlk boss **`KADİM SIRT AYISI — KAYA PENÇE`** (`+600`) yenildikten sonra doğu ormanında **`2.` Boss `KADİM KAYA PİTONU — KARA GÖLGE`** (`+750`, kıvrımlı sürüngen boss) uyanır.
- **Fotoğraf Modu, Highlight Replay & Erişilebilirlik (`ChaseCamera`, `HighlightReplay`, `GameSettings`):** **`H`/`F2`** serbest yörünge fotoğraf kamerası, **`G`/`F1`** zorluk ön ayarları (`Arcade Av` / `Vahşi Hayatta Kalma` / `Kabus Zirvesi`), renk körü uyumlu termal paletler, yönlü altyazılar, `FOV`/`HUD` ölçek ayarları, Recap haritasında **Ghost Replay** izi, zaman çizelgesi ve **`JSON Özeti Kopyala`** butonu.
- **Dinamik Ses Katmanları (`AudioSynth`):** Yağmur döngüsü, su akıntısı, rüzgâr yaprak hışırtısı, gündüz kuşları, gece cırcır böcekleri, uzak kurt uluması, dil tıslaması, zehir ısırığı, deri değişimi, boss kükremesi, yuva işareti ve yaklaşan yırtıcı gerilim kalp atışı.
- **Kamera & Fizik:** `SnakeController` alt adım içinde (`120 Hz`) yüksekliği günceller; `ChaseCamera` hem hedef hem `SmoothDamp` sonrası ara noktaları kontrol ederek tepelerin altına girmez.
- **İsteğe Bağlı Model Kancaları (`GameManager` Inspector):** `rabbitModelPrefab`, `deerModelPrefab`, `boarModelPrefab`, `goldenStagModelPrefab`, `frogModelPrefab`, `wolfModelPrefab`, `cougarModelPrefab`, `bearModelPrefab`.
