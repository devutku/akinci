<p align="right"><a href="README.md">English</a> · <b>Türkçe</b></p>

# AKINCI
### Çok bağlantılı, hızlı ve güvenlik denetimli indirme yöneticisi

<p align="center">
  <img src="src/Akinci.UI/Assets/akinci-logo-dark.svg" alt="Akıncı logosu" width="220" />
</p>

<p align="center">
  <a href="CHANGELOG.md"><img src="https://img.shields.io/badge/s%C3%BCr%C3%BCm-v1.2.1-38bdf8.svg" alt="Sürüm 1.2.1" /></a>
  <a href="LICENSE-MIT"><img src="https://img.shields.io/badge/Core-MIT-green.svg" alt="Çekirdek: MIT" /></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/UI-GPLv3-orange.svg" alt="Arayüz: GPLv3" /></a>
</p>

<p align="center">
  <a href="https://github.com/devutku/akinci/releases/latest"><b>İndir</b></a> ·
  <a href="https://chromewebstore.google.com/detail/coeeghhijegibfhhodhnjhjffaipckok">Tarayıcı eklentisi</a> ·
  <a href="https://devutku.github.io/akinci/">Web sitesi</a> ·
  <a href="CHANGELOG.md">Değişiklik günlüğü</a>
</p>

<p align="center">
  <img src="docs/images/main-tr.png" alt="Akıncı ana penceresi: iki dosya 8'er bağlantıyla iniyor, biri duraklatılmış, ikisi tamamlanmış ve taranmış; yan panelde her bağlantının hızı görünüyor" width="860" />
</p>

> **Dil:** Masaüstü uygulaması Türkçe ve İngilizce kullanılabilir. Windows'un görüntüleme dilini izler; **Ayarlar → Dil / Language** bölümünden değiştirebilirsiniz.

---

## ⚡ Genel Bakış

**Akıncı**, **.NET 10** ve **Avalonia** ile geliştirilmiş, ücretsiz ve açık kaynaklı bir indirme yöneticisidir. Dosyayı parçalara böler, parçaları aynı anda birden çok bağlantıyla indirir ve birleştirir. Reklam ve telemetri yoktur.

- **Çok bağlantılı indirme:** Dosya başına en çok 32 paralel parça. İşini erken bitiren bağlantı, yavaş kalan parçanın bir bölümünü devralır.
- **Kaldığı yerden devam:** Kopan bağlantı kendiliğinden yeniden denenir. Akıncı kapanırken süren indirmeler duraklatılıp kaydedilir.
- **VirusTotal denetimi:** İndirme bitince dosyanın SHA-256 özeti 70'ten fazla antivirüs motoruna sorulur. Dosyanın kendisi gönderilmez.
- **Tarayıcı entegrasyonu:** Chrome/Edge eklentisi indirmeleri Akıncı'ya aktarır, sağ tık menüsüne *"Akıncı ile İndir"* ekler, sayfadaki dosyaları listeler ve HLS video akışlarını yakalar. Akıncı açık değilse dosyayı her zamanki gibi tarayıcı indirir.
- **Hız sınırı ve sıra:** Genel hız sınırı ve aynı anda inecek dosya sayısı ayarlanabilir.
- **Zamanlayıcı:** İndirmeleri belirli saatlerde başlatıp duraklatır, indirme sürerken bilgisayarı uyanık tutar (Windows), hepsi bitince bilgisayarı kapatır, uyutur ya da Akıncı'dan çıkar.
- **Süresi dolan bağlantı:** Aynı dosyanın yeni bağlantısını yapıştırın, indirme eldeki parçalarla sürer.
- **Toplu bağlantı:** Bağlantıya `[01-20]` yazarak numaralı bir diziyi tek seferde ekleyin.
- **Az bellek:** Pencere açıkken yaklaşık 40 MB, sistem tepsisindeyken yaklaşık 5 MB RAM (Windows 11'de, süren indirme yokken ölçüldü).
- **Koyu ve açık tema**, Türkçe ve İngilizce arayüz.
- **Kurumsal ağlar:** Basic, NTLM, Kerberos ve Negotiate (SPNEGO) kimlik doğrulaması ile Windows oturum bilgileri.
- **Komut satırı:** Parçaların ilerlemesini canlı gösteren ayrı bir CLI.

Uygulamanın çekirdeği (Domain ve Application katmanları) **Clean Architecture / Hexagonal Architecture** ilkelerine göre yazılmıştır; HTTP, disk, SQLite ve arayüz kütüphanelerinden tamamen yalıtılmıştır.

---

## 🦅 Protokoller ve Kimlik Doğrulama

| Protokol | Açıklama |
|---|---|
| **HTTP / HTTPS** | Yüksek başarımlı `SocketsHttpHandler`, Range istekleri, otomatik yönlendirme takibi |
| **FTP / FTPS** | `FluentFTP` ile güvenli aktarım, REST ofsetleriyle parçalı indirme |
| **HLS** | Canlı ve kayıtlı `.m3u8` yayınları; ana oynatma listesi, AES-128 şifreleme ve fMP4 bölümleri desteklenir. DRM'li yayınlar desteklenmez |

### Kimlik doğrulama
* **Basic**
* **NTLM** (Windows ağ doğrulaması)
* **Kerberos**
* **Negotiate (SPNEGO)**
* Windows oturum bilgileri (`DefaultCredentials`)

---

## 💿 Kurulum

### Windows

[winget](https://learn.microsoft.com/windows/package-manager/winget/) ile:

```powershell
winget install devutku.Akinci
```

Sonraki güncellemeler için `winget upgrade devutku.Akinci` yazın. Yeni bir sürümün winget'e gelmesi biraz zaman alabilir.

Kurulum programıyla:

1. [Sürümler](https://github.com/devutku/akinci/releases/latest) sayfasından `Akinci-Setup-<sürüm>.exe` dosyasını indirip çalıştırın.
2. Kurulum programı henüz imzalı olmadığı için Windows SmartScreen *"Windows bilgisayarınızı korudu"* uyarısı gösterebilir: **Ek bilgi → Yine de çalıştır** seçin.
3. Sihirbazı izleyin. Yönetici izni gerekmez; Akıncı `%LOCALAPPDATA%\Programs\Akinci` altına yalnızca sizin kullanıcınız için kurulur. VirusTotal API anahtarınız varsa sihirbazda girebilir, yoksa daha sonra **Ayarlar**'dan ekleyebilirsiniz.

Kaldırmak için **Denetim Masası → Programlar ve Özellikler** (veya **Ayarlar → Uygulamalar**) içinden *Akıncı*'yı seçin. Kaldırma, indirdiğiniz dosyalara dokunmaz; ayarların ve indirme geçmişinin de silinip silinmeyeceği sorulur.

Kurulum programı istemeyenler için her sürümde taşınabilir bir `.zip` paketi de bulunur.

### Linux ve macOS

Her sürümde `linux-x64`, `osx-x64` ve `osx-arm64` arşivleri (`.tar.gz`) de bulunur. Kurulum programı yoktur: arşivi açıp `./Akinci` (masaüstü uygulaması) veya `./Akinci-CLI` (komut satırı) dosyasını çalıştırın.

İndirme sürerken bilgisayarı uyanık tutma şimdilik yalnızca Windows'ta çalışır.

### VirusTotal API anahtarı

Denetim için ücretsiz bir [VirusTotal](https://www.virustotal.com/) hesabı gerekir. Hesap sayfanızdaki API anahtarını kurulum programına veya **Ayarlar**'a yapıştırın. Anahtar yoksa indirmeler normal çalışır, yalnızca denetlenmez.

---

## 🌐 Tarayıcı Entegrasyonu

Eklenti **[Chrome Web Mağazası](https://chromewebstore.google.com/detail/coeeghhijegibfhhodhnjhjffaipckok)**'nda yayındadır, Chrome ve Edge'de çalışır:

1. Akıncı'nın ilk açılışta gösterdiği kurulum penceresini onaylayın (veya **Ayarlar → Eklentiyi kur**). Akıncı tarayıcı köprüsünü kaydeder ve mağaza sayfasını açar.
2. Mağaza sayfasında **Chrome'a ekle** deyin. Edge'de önce *"Diğer mağazalardaki uzantılara izin ver"* seçeneğini onaylayın.

Geliştirme için `src\Akinci.NativeHost\extension` klasörü, geliştirici modunda **Paketlenmemiş öğe yükle** ile eklenebilir (sabit geliştirme kimliğiyle).

---

## ⌨️ Komut Satırı

```text
Akinci-CLI <URL> [seçenekler]

  -o, --output <dizin>       Hedef indirme dizini (varsayılan: bulunulan dizin)
  -c, --connections <sayı>   Paralel bağlantı/parça sayısı (varsayılan: 8)
  -n, --name <isim>          Özel dosya adı
  -u, --user <kullanıcı>     Kimlik doğrulama kullanıcı adı
  -p, --pass <parola>        Kimlik doğrulama parolası
  -a, --auth <tür>           basic, ntlm, kerberos veya negotiate
  --vt-key <anahtar>         VirusTotal API anahtarı (varsayılan: $VIRUSTOTAL_API_KEY)
```

Örnek:

```bash
Akinci-CLI https://example.com/dosya.iso -c 16 -o indirilenler
```

---

## 🏛 Mimari

```plaintext
Akinci/
├── src/
│   ├── Akinci.Domain/             # Saf C#, harici paket almaz (varlıklar, değer nesneleri, enum'lar)
│   ├── Akinci.Application/        # Kullanım senaryoları, DTO'lar, port arayüzleri (hexagonal)
│   ├── Akinci.Infrastructure/     # SocketsHttpHandler, RandomAccess G/Ç, SQLite WAL, VirusTotal API
│   ├── Akinci.Cli/                # Parçaları canlı ASCII ile gösteren terminal uygulaması
│   ├── Akinci.UI/                 # Avalonia arayüzü, koyu ve açık tema, MVVM, sistem tepsisi
│   └── Akinci.NativeHost/         # Chrome/Edge/Firefox için Native Messaging köprüsü
└── tests/
    ├── Akinci.Domain.UnitTests/
    ├── Akinci.Application.UnitTests/
    ├── Akinci.Infrastructure.IntegrationTests/
    ├── Akinci.UI.UnitTests/
    └── extension/                  # Tarayıcı eklentisi testleri (Node.js)
```

---

## 🛠 Kaynaktan Derleme

[.NET 10 SDK](https://dotnet.microsoft.com/download) gerekir. İki betik de tüm bağımlılıkları içeren tek dosyalık programlar üretir.

### Windows

```bat
publish.bat
```

Çıktılar `dist/` klasöründedir:
* `dist\Akinci\Akinci.exe` (masaüstü uygulaması)
* `dist\Akinci\Akinci-CLI.exe` (komut satırı)
* `dist\Akinci\Akinci-BrowserBridge.exe` (tarayıcı köprüsü)
* `dist\Akinci-Setup-<sürüm>.exe` (kurulum programı; yalnızca [Inno Setup 6](https://jrsoftware.org/isinfo.php) kuruluysa üretilir: `winget install --id JRSoftware.InnoSetup -e`)

### Linux ve macOS

```bash
./publish.sh linux-x64
```

Çıktılar `dist/linux-x64/` altında, `Akinci.UI`, `Akinci.Cli` ve `Akinci.NativeHost` klasörlerindedir.

---

## ⚖️ Lisans (Çift Lisans)

Akıncı, motorun serbestçe kullanılabilmesini sağlarken masaüstü uygulamasının kapalı kaynak bir ürüne dönüştürülmesini önleyen **çift lisans** kullanır:

* **Çekirdek kütüphaneler (`Akinci.Domain`, `Akinci.Application`, `Akinci.Infrastructure`):**
  **[MIT Lisansı](LICENSE-MIT)** ile lisanslıdır. Geliştiriciler indirme motorunu, ticari olanlar dahil kendi projelerinde kullanabilir.
* **Masaüstü uygulaması ve dağıtımlar (`Akinci.UI`, CLI ve hazır paketler):**
  **[GNU General Public License v3.0 (GPLv3)](LICENSE)** ile lisanslıdır.
* **Yazı tipi (Saira):**
  Arayüzle birlikte **[SIL Open Font License 1.1](src/Akinci.UI/Assets/Fonts/OFL.txt)** ile dağıtılır.

> İndirme motorunu kütüphane olarak serbestçe kullanabilirsiniz; ancak Akıncı masaüstü uygulaması ve ondan türetilen her şey açık kaynak kalmak zorundadır.

Gizlilik: [PRIVACY.md](PRIVACY.md). Kod imzalama: [kod imzalama politikası](https://devutku.github.io/akinci/code-signing-policy.html).

---

## ⚠️ Sorumluluk Reddi

> Akıncı, eğitim ve açık veri aktarımı amacıyla geliştirilmiş bir ağ aracıdır. Telif hakkıyla korunan veya platformların kullanım şartlarına aykırı içeriklerin indirilmesinden kullanıcı sorumludur.
