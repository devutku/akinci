# Değişiklik Günlüğü (Changelog)

Bu projedeki tüm önemli değişiklikler bu dosyada belgelenmektedir.

Biçimlendirme [Keep a Changelog](https://keepachangelog.com/tr/1.0.0/) standardına dayanmaktadır ve bu proje [Semantic Versioning](https://semver.org/lang/tr/) kurallarına uymaktadır.

## [Unreleased]

### ✨ Eklenenler (Added)
- **Yenilenen Arayüz:**
  - Ana pencere *İniyor*, *Bekliyor* ve *Tamamlandı* bölümlerine ayrıldı. Bekleyen her satırda nedeni ve onu çözen düğme yan yana durur.
  - Her indirmenin parça şeridi dosyadaki gerçek yerleriyle canlı dolar. Ayrıntı panelinde bağlantı başına hız, son bir dakikanın hız grafiği ve parça devralmaları görünür.
  - Açık tema eklendi. Hız sınırı, zamanlayıcı ve bitince yapılacak iş ayarlardan alt çubuğa taşındı.
  - Listeden kaldırılan indirme bildirimdeki *Geri al* düğmesiyle geri gelir.
  - Saira yazı tipi uygulamaya gömüldü (SIL Open Font License 1.1, `src/Akinci.UI/Assets/Fonts/OFL.txt`).
- **Akıllı İndirme Zamanlayıcısı (Download Scheduler - Faz 1):**
  - Belirlenen saat aralığında (örn. Gece 02:00 - 07:00) indirmelerin otomatik başlatılması ve bitiş saatinde otomatik duraklatılması sağlandı.
  - `TimeSchedule` domain modeli ile gece yarısını aşan saat dilimleri (overnight schedules) tam desteklendi.
- **Uyku Engelleme (Prevent Sleep While Downloading - Faz 1):**
  - İndirmeler aktif olarak sürerken işletim sisteminin (Windows `SetThreadExecutionState`) uyku veya askıya alma moduna geçmesi otomatik olarak engellendi. İndirmeler durduğunda veya bittiğinde sistem uyku politikası serbest bırakılır.
- **Kapanma Eylemleri & İptal Çubuğu (Post-Download Actions - Faz 1):**
  - Kuyruktaki tüm indirmeler tamamlandığında otomatik eylem seçeneği: *Hiçbir şey yapma*, *Bilgisayarı Kapat (60sn geri sayımlı)*, *Uyku Moduna Al*, veya *Akıncı'dan Çık*.
  - Masaüstü arayüzünün üst kısmında kırmızı uyarı çubuğu ve tek tıkla *"Kapatmayı İptal Et"* butonu (`shutdown /a`) entegre edildi.
- **Süresi Dolan Bağlantıyı Yenileme (Refresh / Update Expired URL - Faz 2):**
  - Dosya barındırma (Rapidgator, Turbobit, Google Drive vb.) servislerinde süresi dolan veya 403 Forbidden hatası veren indirmeler için sağ tık menüsüne *"İndirme Bağlantısını Yenile..."* seçeneği eklendi.
  - Özel `RefreshUrlDialog` üzerinden yeni URL girildiğinde mevcut parçalar ve bayt ofsetleri korunarak indirme sıfırlanmadan kaldığı yerden devam ettirilir.
- **Ağ Kesintisinde Otomatik Yeniden Bağlanma (Auto-Resume on Reconnect - Faz 2):**
  - İşletim sistemi ağ olaylarını (`NetworkAvailabilityChanged`, `NetworkAddressChanged`) dinleyen `NetworkConnectivityService` eklendi.
  - Wi-Fi veya internet bağlantısı koptuğunda hata veren indirmeler, bağlantı geri geldiğinde otomatik olarak kuyruğa alınarak devam ettirilir.
- **Toplu İndirme Deseni Genişletici (Batch Pattern URL Expander - Faz 4):**
  - Sayı ve harf desenlerini (`[01-50]`, `[1-100]`, `[a-z]`) otomatik genişleten `BatchUrlExpander` eklendi.
  - Kullanıcılar tek bir şablon URL girerek (`http://site.com/track_[01-20].mp3`) onlarca veya yüzlerce dosyayı aynı anda kuyruğa alabilir.
- **Tarayıcı Eklentisi Açılır Penceresi (Extension Popup & Link Grabber - Faz 3 & 5):**
  - Chrome ve Edge araç çubuğu simgesine tıklandığında açılan koyu temalı zarif kontrol penceresi (`popup.html`).
  - Akıncı masaüstü bağlantı durumu (Yeşil/Kırmızı rozet), otomatik yakalama açma/kapama anahtarı ve aktif sekmedeki tüm dosya bağlantılarını tek tıkla Akıncı'ya aktaran *Link Grabber* aracı eklendi.

### 🐛 Düzeltilenler (Fixed)
- Biten indirmenin SHA-256 özeti, tarama sonucu ve bildirimi uygulama yeniden açılmadan görünür.
- *Baştan indir* biten dosyayı silip bırakmaz, yeniden indirir.
- Uygulama kapanırken inen dosyalar "indiriliyor" durumunda takılı kalmaz, sonraki açılışta sıraya girer.
- *Tümünü duraklat* sıradaki dosyaları başlatmaz. Sıra, ilk eklenen dosyadan ilerler.
- İndirmelerin başlangıç ve bitiş saatleri yeniden açılışta korunur.
- Büyük dosyalarda indirme hemen başlar, *Duraklat*, *Devam et* ve *Sil* beklemeden çalışır. Dosya artık seyrek açılır; Windows aradaki boşluğu sıfırlarla doldurmaz ve diske gereksiz yazmaz.
- *Devam et*, duraklatma daha bitmeden basılsa da çalışır. Silinen indirme listeden hemen kalkar, arkada inmeye devam etmez.
- İnen dosya diskten silinirse indirme durur, satırda *Dosya diskten silinmiş* yazar ve *Baştan indir* düğmesi çıkar.
- Saniyede 128 KB'ın altındaki hız sınırı indirmeyi dondurmaz. Sınır kaldırılınca bekleyen bağlantılar hemen hızlanır.
- Boş disk alanı hesabı, yarım indirmelerin daha yazılmamış kısmını da sayar.
- Eklenemeyen bağlantı uygulamayı hataya düşürmez, bildirimle söylenir.
- Dosya silinirken adı aynı başlayan başka dosyalar (`arsiv.tar` ile `arsiv.tar.gz` gibi) silinmez.

---

## [1.0.2] - 2026-10-21

### ✨ Eklenenler (Added)
- **Tarayıcı Eklentisi Sağ Üst Kopyalama Bildirimi (Copy Toast Overlay):** Web sayfalarında indirme bağlantısı kopyalandığında (metin seçip kopyalama veya sağ tık "Bağlantı adresini kopyala") sayfanın sağ üst köşesinde zarif, koyu cam efektli (glassmorphism) bir Akıncı pop-up kartı görüntülenir.
  - Kart üzerinde dosya/bağlantı adı, *"Akıncı ile İndir"* butonu ve 6 saniyelik animasyonlu otomatik kapanma çubuğu yer alır.
  - Fare üzerine getirildiğinde geri sayım duraklar; kullanıcı tıklarsa indirme Akıncı'ya aktarılır, tıklamazsa sessizce kaybolur ve kullanıcının akışını bölmez.
- **Manifest v3 Pano Yetkisi:** Eklenti `manifest.json` dosyasına `clipboardRead` yetkisi eklenerek pano erişimi sağlandı.

### ⚡ Değiştirilenler ve İyileştirmeler (Changed)
- **Masaüstü Pano İzleyicisi Sakinleştirildi (Non-intrusive Clipboard Monitor):**
  - Akıncı masaüstü uygulamasının arka planda veya simge durumundayken herhangi bir link kopyalandığında odağı zorla çalıp "Yeni İndirme Ekle" penceresi açması engellendi. Pano algılaması yalnızca Akıncı penceresi halihazırda açık ve odaktayken çalışacak şekilde sınırlandı.
  - `EnableClipboardMonitor` ayarı varsayılan olarak `false` değerine çekildi.

---

## [1.0.1] - 2026-10-20

### 🛡️ Güvenlik (Security)
- **Güvenli IPC Kimlik Doğrulaması:** Tarayıcı köprüsü (`Akinci.NativeHost`) ile masaüstü arka plan IPC dinleyicisi arasına oturum bazlı kriptografik token doğrulaması (`~/.akinci/ipc.token`) eklendi. Yetkisiz yerel süreçlerin veya tarayıcı sayfalarının indirme kuyruğuna komut enjekte etmesi engellendi.
- **Kısıtlı CORS Politikası:** IPC HTTP sunucusunda `Access-Control-Allow-Origin` başlığı yalnızca doğrulanmış yerel tarayıcı eklentisi kökenine (`chrome-extension://...`) izin verecek şekilde sıkılaştırıldı.
- **HTTP 200 Parça Bozulma Koruması:** Sunucu `Range` isteklerine `206 Partial Content` yerine beklenmedik şekilde `200 OK` (tüm içerik) döndürdüğünde, parça ofset çakışması sonucu oluşan dosya bozulmaları önlendi.

### ✨ Eklenenler (Added)
- **Dinamik İş Çalma (Work-Stealing Chunk Splitting):** Boşta kalan indirme iş parçacıklarının (workers), en yavaş ilerleyen aktif parçanın kalan bayt aralığını dinamik olarak bölüp devralması (`TryStealChunk`) sağlandı. Böylece indirme sonlarında tek parçaya takılıp kalma sorunu çözülerek son bayta kadar maksimum bant genişliği kullanımı sağlandı.
- **Bant Genişliği Sınırlayıcı (Token Bucket Throttler):** Mikrosaniye hassasiyetinde çalışan `TokenBucketThrottler` ve `IBandwidthThrottler` servisi eklendi. Kullanıcılar indirme hızını global olarak KB/s cinsinden sınırlayabilir.
- **Akıllı İndirme Kuyruğu Yöneticisi:** Eşzamanlı aktif indirme limiti (`MaxConcurrentDownloads`) eklendi. Tamamlanan, duraklatılan veya hata veren görevlerin ardından sıradaki indirmeler otomatik olarak sıraya alınıp başlatılır (`ProcessQueue`).
- **Kategori Gezinme Sistemi:** `FileCategory` domain modeli ve otomatik dosya türü sınıflandırıcı (Videolar, Ses & Müzik, Belgeler, Programlar, Arşivler, Diğer) eklendi. Sol menüde her kategori için anlık görev adetlerini gösteren sayaç rozetleri yerleştirildi.
- **Pano Bağlantı Dinleyicisi (Clipboard Monitor):** Panoya kopyalanan HTTP, HTTPS ve FTP indirme bağlantılarını otomatik olarak yakalayıp kullanıcıya indirme önerisi sunan arka plan servisi eklendi; Ayarlar ekranından açılıp kapatılabilir.
- **Gelişmiş Sağ Tık (Context Menu) Eylemleri:**
  - *Yeniden Başlat:* İndirmeyi sıfırlayarak baştan temiz indirme.
  - *İndirme Bağlantısını Kopyala:* Kaynak URL'yi tek tıkla panoya aktarma.
  - *SHA-256 Kopyala:* İndirilen dosyanın SHA-256 bütünlük özetini hesaplayıp panoya kopyalama.
  - *Güvenlik Raporunu Görüntüle:* VirusTotal v3 tehdit analizi ve tespit motoru ayrıntılarını açma.

### ⚡ Değiştirilenler ve İyileştirmeler (Changed)
- **SQLite Disk Yazma Throttling:** Multi-gigabit indirmelerde disk G/Ç darboğazını ve veritabanı kilitlenmelerini önlemek amacıyla SQLite ilerleme kayıtları 1.5 saniye / 2 MB periyoduna bağlandı.
- **SQLite UPSERT Desteği:** Dinamik iş çalma ile sonradan oluşturulan parçaların güvenle saklanması için `SqliteDownloadRepository` üzerinde UPSERT mekanizması devreye alındı.
- **Kültür Bağımsız Hız Ölçümü:** Metin tabanlı ayrıştırma (`double.Parse`) yerine doğrudan atomik bayt farkları üzerinden bölgesel ayarlardan (virgül/nokta) etkilenmeyen sayısal hız hesaplaması getirildi.
- **Arayüz Sidebar Düzenlemesi:** Kategori menüsü dikey taşmaları önlemek için `ScrollViewer` ile esnek hale getirildi; Avalonia 12 Fluent tema uyumluluğu artırıldı.

### 🐛 Düzeltilenler (Fixed)
- **Disk Boş Alan Doğrulaması:** İndirme başlamadan önce hedef sürücüde yeterli alan olup olmadığı denetlenir; yetersiz alanda indirme başlatılmayarak dosya bozulmaları önlenir.
- **Dosya Adı Çakışma Yönetimi:** Hedef dizinde aynı isimde dosya varsa, dosyanın üzerine yazmak yerine otomatik olarak `dosya (1).ext` biçiminde çakışmasız adlandırma yapılır.
- **İptal Belirteci (CancellationToken) İşleme:** Başlatma komutunda iptal edilen indirme görevlerinin hatalı şekilde tamamlandı durumuna geçmesi düzeltildi.

---

## [1.0.0] - 2026-10-18

### ✨ İlk Kararlı Sürüm (Initial Stable Release)
- **Clean Core Mimarisi:** Saf C# Domain ve Application katmanları; harici kütüphanelerden izole mimari yapı.
- **Çok Kanallı HTTP/HTTPS Motoru:** `SocketsHttpHandler` tabanlı, parça (chunk) bazlı eşzamanlı indirme.
- **FTP/FTPS Desteği:** `FluentFTP` entegrasyonu ve REST offset parçalı indirme kabiliyeti.
- **Kurumsal Kimlik Doğrulama:** Basic, NTLM, Kerberos, Negotiate ve Windows DefaultCredentials desteği.
- **SQLite WAL Kalıcılığı:** Kesintiye uğrayan indirmelerin kaldığı yerden devam edebilmesi (Resumable downloads).
- **VirusTotal v3 Analizi:** İndirilen dosyaların SHA-256 özetleri üzerinden otomatik güvenlik taraması.
- **Avalonia UI Masaüstü İstemcisi:** Modern koyu tema (Dark mode), sistem tepsisi (tray) ve mini pencere modu.
- **Akinci-CLI Terminal İstemcisi:** Canlı ASCII parça izleyicili komut satırı arayüzü.
- **Tarayıcı Entegrasyonu:** Chrome, Edge ve Firefox için Native Messaging Host ve WebExtension eklentisi.
- **Tek Dosya (Single-File) Dağıtım:** Tüm bağımlılıkları içeren tek parça çalıştırılabilir paket (`publish.bat`).
