# White Mamba (Snake3D Realistic) — 1000×1000m Chunked LOD 3D Av Oyunu (Unity URP)

Unity 2022.3 LTS ve Unity 6 (URP) için geliştirilmiş **1000×1000m** oynanabilir (dış dağ ve uçurum sırtlarıyla **1080×1080m**) doğal, engebeli **3D vahşi doğa av oyunu**. Tüm yükseklik, eğim ve çarpışma sorguları **sıfır manuel Collider / MeshCollider / Raycast** ile deterministik **`TerrainField`** (`GetHeightAt`, `GetNormalAt`) ve **`SpatialGrid`** üzerinden çalışır.

## Öne Çıkan Özellikler

- **1000×1000m Parçalı (12×12 Chunk LOD) Doğal Arazi (`TerrainField`, `TerrainChunkManager`, `ArenaBuilder`)**:
  - 4-oktav fBm makro tepeler ve derin vadiler, açık başlangıç bozkırı, W/NW dağ sırtları, kıvrımlı ana nehir + **2 doğal göl çanağı (A/B)** ve dış çevreyi saran yükseltilmiş dağ/uçurum sınırı (yapay neon duvar yok).
  - Mesafeye göre **LOD0** (`28×28`, `<= 215m`), **LOD1** (`10×10`, `215..490m`), **culling** (`> 490m`), LOD çatlaklarını gizleyen alt etekler (`skirt`) ve kare başına max `3` yeni chunk üretimi.
  - Kare 0'da `SpatialGrid(10f)` içine kaydedilen **~540 ağaç** ve **~200 kaya**; çalı ve ot demetleriyle birlikte chunk bazında `Mesh.CombineMeshes` ile birleştirilmiş GPU-instanced görseller.
  - **Canlı Su Yüzeyi & Yüzme Mekaniği**: 128×128 prosedürel kayan dalga normal haritasıyla ışıldayan su yüzeyi; yılan derin göl ve nehirlerde batmadan **su yüzeyinde yüzer** (`InWater`).
- **5 Türlü Yaban Hayatı AI & Uzak Sürü Odakları (`PreyAI`, `PreySpawner`, `FoodSpawner`)**:
  - Oyuncu çevresinde streaming (`18m..115m`, `148m` ötesinde geri dönüşüm, aktif hedef `26`, havuz `44`): **Tavşan**, **Geyik** (uyarılma ölçeri + sürü uyumu), **Yaban Domuzu** (aldatıcı `Charge` + `ZigZag`), **Nehir Kurbağası** (su/kıyı kenarında doğar, `+0.35` anlık enerji/nem yenileme) ve nadir **Altın Geyik**.
  - Haritaya yayılmış **6 sürü odak noktası** (mor radar işaretleri); yaklaşıldığında daha değerli geyik ve yaban domuzu kümeleri doğar.
- **Rakip Süper Yırtıcılar (`PredatorAI`, `PredatorSpawner`)**:
  - **Kurt (×3):** sürü halinde yanlardan sarma (`flanking`) ve küçük av çalma. **Puma (×2):** alçak pusu ve yüksek hızlı (`12.2 m/s`) atılma. **Ayı (×2):** sırt bölgesi koruyucu (`40m`) ve şaha kalkma uyarısı.
  - **Adil Çatışma & Karşı Hamle (Counter-Strike):** Yırtıcı darbesi `3–4` segment kaybı, stamina düşüşü, geri tepme ve `1.8 sn` dokunulmazlık verir (yalnızca `Length <= 4` ise ölümcül). **`Strike` aktifken** Kurt veya Puma'ya kafa kafaya atılmak onu `5 sn` sersemletip püskürtür (**`+60` skor**).
- **Ekoloji Fraksiyon Matrisi & Boğma/Yutma Döngüsü (`EcologyRules`, `SnakeController`, `PreyAI`, `PredatorAI`)**:
  - **Kurt / Puma:** küçük/orta avları (`Tavşan`, `Nehir Kurbağası`, `Geyik`) aktif avlar, devirdiği avı `12 sn` leş (`Kill-Steal`, `+15` ekstra skor) olarak bırakır; **Ayı**'lara asla saldırmaz ve `18–20m` mesafede geri çekilir (`Yield`). Oyuncu zayıfsa veya av boğuyorsa kurtlar daha agresif pusu kurar.
  - **Boğma (`Constriction`) & Sindirim Şişkinliği (`Bolus`):** `Tavşan`/`Nehir Kurbağası`/leşler anında yutulurken, **Geyik (`1.35 sn`)**, **Altın Geyik (`1.65 sn`)** ve **Yaban Domuzu (`1.90 sn`)** için yılan avın etrafına sarılır (`Shift/Space`: sıkıştır, `A/D`: bırak). Yutma anında çene `49°` açılır ve `bolus` şişkinliği gövdeden yavaşça ilerler.
- **Yavru Yılanlar, Sürü Morali, Zemin Tutuşu, Fotoğraf Modu & Erişilebilirlik (`BroodSystem`, `HighlightReplay`, `GameSettings`)**:
  - **Yavrular (`B`):** Ana Yuva'da `3` yavruya kadar çıkarılabilir (yuvayı korurken hırsızlığı `%75` azaltır, eşlik modunda av işaretler). Kurt Alfası yenilirse sürü dağılır; **Ayı vs. Kurt/Puma** üçlü çatışmaları yaralanma ve kan/koku izi bırakır.
  - **Zemin Tutuşu & Tepe Pususu (`X`):** `Çamur`/`Kum`/`Kar` sürtünmesi ve kayalık sırtlarda bekleyip **`1.55×` atılma** pususu.
  - **Titreşim Algısı, Çukur Organı & Yeraltı Tünelleri (`SensorySenseSystem`, `TunnelNetwork`, `Z`):** Koşan sürü/yırtıcı yer titreşim halkaları, Viper Vision'da sıcak ayak izleri ve kaya sığınaklarını bağlayan çift yönlü yeraltı tünelleri (`0↔1`, `2↔3`, mağara ses boğması ve çıkış pususu).
  - **Dallanan Mutasyonlar & Metabolizma:** Görsel deri/kalınlık değişimli 4 takaslı mutasyon (`Boğucu Kas`, `Hidrodinamik Pullar`, `Çukur Organ`, `Zehir Bezi`) + mide bulantısı/ısı/soğuk stresi.
  - **Ayrık Servis Defteri, `6.` Av & Çift Boss (`RuntimeServices`, `Ibex`, `ApexBossAI`):** `Dağ Keçisi (Ibex)` yüksek kayalıklarda yaşar; **`Kaya Pençe`** (`+600`) sonrası **`2.` Boss `Kara Gölge` (Kaya Pitonu, `+750`)** uyanır.
  - **Fotoğraf Modu (`H`/`F2`) & Ayarlar (`G`/`F1`):** Serbest yörünge kamera, 3 zorluk ön ayarı, renk körü uyumlu termal paletler, yönlü altyazılar, `FOV`/`HUD` ölçeği, Recap haritasında **`HighlightReplay` Ghost izi** ve **`JSON Özeti Kopyala`** butonu.
- **Ana Yuva, Leş Çürümesi, Dünya Olayları, Bölge Bossu & Saha Günlüğü (`TerritoryDenSystem`, `EcosystemEvents`, `ApexBossAI`, `FieldJournal`)**:
  - **Ana Yuva (`F`):** Kaya sığınağını sahiplen, fazla erzak depola (`0/6`), acil açlık/enerji yenile; korumasız bırakılırsa çakallar çalabilir.
  - **Leş Çürümesi & Göç:** Taze → Talan Edilmiş → Kemik aşamaları, leş üzerinde dönen leşçil kuşlar (`SkyFlock`), yerdeki çakallar ve vadiden geçen **5'li geyik göç dalgaları**.
  - **Dünya Olayları (`U`) & Dikey Taktikler:** Yoğun Sis, Şiddetli Rüzgar, **Ani Sel (`+0.92m` su seviyesi)**, Kurak Sıcak Dalgası ve yokuş aşağı **`1.40×` Yamaç Pusu** vuruşu.
  - **Bölge Bossu:** **`KADİM SIRT AYISI — KAYA PENÇE`** (`4` zırh, kükreme/hücum/zayıf an fazları, **`+600` skor** ve deri değişimi ödülü).
  - **Saha Günlüğü (`Tab`/`J`) & Özet Kartı:** Kalıcı JSON ansiklopedi + koşu sonu **`12×12` ısı haritalı 2D iz recap haritası**.
- **Duyusal Avlanma, Gece/Gündüz, Hava Durumu, Deri Değişimi & Zehir (`EnvironmentManager`, `PostProcessSetup`, `ParticleFX`, `AudioSynth`)**:
  - **Termal / Engerek Görüşü (`Q`/`E`):** Sıcakkanlı avlar turuncu-kehribar, rakip yırtıcılar kızıl parlar; arazi soğuk mavi/mora döner. Her çatallı dil hareketi koku izlerini (`Scent Trails`) görünürleştirir.
  - **Tam Gün-Gece (`T`) & Dinamik Hava (`O`):** Yıldızlı gece gökyüzü, gece uyuyan avlar (`Rabbit`/`Deer`), yağmur damlaları, su halkaları, ıslanan zemin/pullar ve yağmurda silinen koku izleri.
  - **Deri Değişimi (`F`, `1–4`) & Zehirli Isırık (`V`):** Her 4 avda matlaşan deri, **4 Kaya Sığınağında** 4 kalıcı evrim avantajıyla yenilenir (`Hızlı Boğma`, `Derin Dayanıklılık`, `Gölge Kamuflaj`, `Güçlü Zehir`). Büyük avlar zehirle takip edilip yere yığılabilir.
  - **Gizlilik, Yüzme & Atmosferik Ses:** Uzun çimde `● GİZLİ` + **`1.35×` Pusu** bonusu, suda **`1.18×` hızlı yüzme**; yağmur döngüsü, kuş/cırcır böceği, kurt uluması ve yırtıcı gerilim kalp atışı.
- **Gerçekçi Yılan Anatomisi, Islaklık & Sindirim Döngüsü (`SnakeController`, `SnakeHeadMesh`, `SnakeBodyMesh`, `SnakeSkin`)**:
  - Zehir bezi yanaklı engerek başı, çene açılınca dikleşen **fildişi üst zehir dişleri**, çatallı dil, ince boyun → kaslı orta gövde → uzun kırbaç kuyruk profili ve 1024×1024 PBR engerek pul seti.
  - Eğime/hıza duyarlı `concertina/serpentine` S-dalgası, suda/kıyıda **ıslak parlaklık** (`~ ISLAK` göstergesi, karada `~9 sn`'de kurur) ve `Shift`/`Space` **`Strike`** atılma hamlesi (`2.15×` hız, `0.28 sn`, `1.6 sn` bekleme, `+0.48m` yakalama menzili).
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
| **Termal Görüş / Av Stili / Hava** | `Q/E` · `V` · `O` |
| **Deri Değiştir / Ana Yuva (Kaya Sığınağı)** | `F` (seçim: `1–4`) |
| **Saha Günlüğü / Dünya Olayı** | `Tab`/`J` · `U` |
| **Yavru / Tepe Pususu / Foto / Ayarlar** | `B` · `X` · `H`/`F2` · `G`/`F1` |
| **Yeraltı Tünelinden Geç (Sığınak)** | `Z` |
| Gün Işığı Modu | `T` |
| Yılan Derisi (`Beyaz Mamba`, `Zümrüt`, `Altın`, `Kara`) | `K` |
| Duraklat / Devam | `P` / `Esc` veya sağ üst düğme |
| Ses Aç / Kapat | `M` veya sağ üst düğme |
| Başla / Yeniden Başla | `Space` / `Enter` veya ekrana tıklama |
