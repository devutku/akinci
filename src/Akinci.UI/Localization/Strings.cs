using static Akinci.UI.Localization.Loc;

namespace Akinci.UI.Localization;

/// <summary>
/// Arayüz metinleri (Türkçe, İngilizce). XAML'de <c>{x:Static l:Strings.Ad}</c> ile kullanılır.
/// Yeni bir metin eklerken iki dili de aynı satırda yazın.
/// </summary>
public static class Strings
{
    // ── Ortak ───────────────────────────────────────────────────────────────
    public static string Cancel => T("Vazgeç", "Cancel");
    public static string Browse => T("Seç…", "Browse…");
    public static string Save => T("Kaydet", "Save");
    public static string Unknown => T("Bilinmiyor", "Unknown");

    // ── Ana pencere ─────────────────────────────────────────────────────────
    public static string SearchPlaceholder => T("Ad ya da site ara", "Search name or site");
    public static string SearchName => T("İndirmelerde ara", "Search downloads");
    public static string AddDownload => T("İndirme ekle", "Add download");
    public static string Minimize => T("Simge durumuna küçült", "Minimize");
    public static string MaximizeRestore => T("Büyüt ya da eski boyuta dön", "Maximize or restore");
    public static string Close => T("Kapat", "Close");
    public static string CloseToBackground => T("Kapat, indirmeler arka planda sürer", "Close, downloads continue in the background");
    public static string ShutdownCountdown(int seconds) => T(
        $"İndirmeler bitti. Bilgisayar {seconds} sn sonra kapanacak.",
        $"Downloads finished. The computer will shut down in {seconds} s.");
    public static string CancelShutdown => T("Kapatmayı iptal et", "Cancel shutdown");

    // ── İndirme listesi ─────────────────────────────────────────────────────
    public static string SectionWaiting => T("Bekliyor", "Waiting");
    public static string PauseAll => T("Tümünü duraklat", "Pause all");
    public static string ResumeAll => T("Tümünü başlat", "Start all");
    public static string AllDoneIn(string duration) => T($"Hepsi {duration} sonra biter", $"All done in {duration}");
    public static string NoneOfThisType => T("Bu türde indirme yok", "No downloads of this type");
    public static string NoMatch(string query) => T($"“{query}” ile eşleşen indirme yok", $"No downloads match “{query}”");
    public static string ShowAll => T("Hepsini göster", "Show all");
    public static string EmptyTitle => T("Bir bağlantı yapıştır", "Paste a link");
    public static string EmptyHint => T("Ctrl V ile yapıştırdığın bağlantı buraya eklenir.", "A link you paste with Ctrl V is added here.");

    public static string CategoryAll => T("Hepsi", "All");
    public static string CategoryVideo => T("Videolar", "Videos");
    public static string CategoryAudio => T("Müzik ve ses", "Music and audio");
    public static string CategoryDocuments => T("Belgeler", "Documents");
    public static string CategoryPrograms => T("Programlar", "Programs");
    public static string CategoryArchives => T("Sıkıştırılmış", "Archives");
    public static string CategoryOther => T("Diğer", "Other");

    // ── İndirme satırı ve menüsü ────────────────────────────────────────────
    public static string OpenFile => T("Aç", "Open");
    public static string ShowInFolder => T("Klasörde göster", "Show in folder");
    public static string Pause => T("Duraklat", "Pause");
    public static string PauseFormat => T("Duraklat: {0}", "Pause: {0}");
    public static string Resume => T("Devam et", "Resume");
    public static string StartNow => T("Şimdi başlat", "Start now");
    public static string Retry => T("Yeniden dene", "Try again");
    public static string Restart => T("Baştan indir", "Start over");
    public static string RefreshLink => T("Bağlantıyı yenile", "Replace link");
    public static string RefreshLinkMenu => T("Bağlantıyı yenile…", "Replace link…");
    public static string CopyUrl => T("İndirme adresini kopyala", "Copy download link");
    public static string CopySha256 => T("SHA-256 kopyala", "Copy SHA-256");
    public static string ViewReport => T("Raporu gör", "View report");
    public static string OpenSecurityReport => T("Güvenlik raporunu aç", "Open security report");
    public static string DeleteMenu => T("Sil…", "Delete…");
    public static string MoreActions => T("Diğer işlemler", "More actions");
    public static string MoreActionsFormat => T("Diğer işlemler: {0}", "More actions: {0}");

    public static string StatusDownloading => T("İniyor", "Downloading");
    public static string StatusCompleted => T("Tamamlandı", "Completed");
    public static string StatusPaused => T("Duraklatıldı", "Paused");
    public static string StatusQueued => T("Sırada bekliyor", "Waiting in line");
    public static string QueuePosition(int position) => T($"{position}. sırada", $"No. {position} in line");

    public static string SizeUnknown => T("Boyutu bilinmiyor", "Unknown size");
    public static string DownloadedAmount(string amount) => T($"{amount} indi", $"{amount} downloaded");
    public static string TimeLeft(string duration) => T($"{duration} kaldı", $"{duration} left");
    public static string TimeLeftUnknown => T("Kalan süre bilinmiyor", "Time left unknown");
    public static string WaitingForData => T("Veri bekleniyor", "Waiting for data");

    // ── Neden durdu (FailureText) ───────────────────────────────────────────
    public static string FailureStopped => T("İndirme durdu", "Download stopped");
    public static string FailureExpired => T("Bağlantının süresi doldu", "Link expired");
    public static string FailureNotOnServer => T("Dosya sunucuda yok", "File is not on the server");
    public static string FailureLinkIsPage => T("Bağlantı dosyaya değil, sayfaya gidiyor", "Link opens a web page, not a file");
    public static string FailureFileMissing => T("Dosya diskten silinmiş", "File was deleted from disk");
    public static string FailureCannotContinue => T("Sunucu kaldığı yerden sürdürmüyor", "Server can't continue this download");
    public static string FailureProtected => T("Yayın korumalı (DRM), indirilemez", "Stream is protected (DRM)");
    public static string FailureServerBusy => T("Sunucu çok istek aldığı için bekletiyor", "Server is too busy");
    public static string FailureServerSilent => T("Sunucu yanıt vermiyor", "Server is not responding");
    public static string FailureDiskFull => T("Diskte yer kalmadı", "Disk is full");
    public static string FailureNoInternet => T("İnternet bağlantısı koptu", "Internet connection lost");

    // ── Ayrıntı paneli ──────────────────────────────────────────────────────
    public static string DetailsName => T("Seçili indirmenin ayrıntıları", "Details of the selected download");
    public static string CloseDetails => T("Ayrıntıları kapat", "Close details");
    public static string ConnectionCount(int count) => T($"{count} bağlantı", count == 1 ? "1 connection" : $"{count} connections");
    public static string ConnectionCountWithSpeeds(int count) => $"{ConnectionCount(count)}, {T("KB/sn", "KB/s")}";
    public static string HintSingleConnection => T(
        "Sunucu dosyayı parça parça vermiyor, tek bağlantıyla iner.",
        "The server doesn't send this file in parts, so one connection is used.");
    public static string HintQueued(int count) => T(
        $"Sırası gelince {count} bağlantıyla başlar.",
        $"Starts with {ConnectionCount(count)} when its turn comes.");
    public static string HintTakeover(int by, int from) => T(
        $"{by}. bağlantı parçasını bitirdi, {from}. bağlantının kalan yarısını devraldı.",
        $"Connection {by} finished its part and took over half of what connection {from} had left.");
    public static string HintSharing => T(
        "Parçasını bitiren bağlantı, en çok işi kalanın yarısını devralır.",
        "A connection that finishes its part takes over half of the largest one left.");
    public static string GraphNow(string rate) => T($"Şu an {rate}", $"Now {rate}");
    public static string GraphSecondsAgo(int seconds, string rate) => T($"{seconds} sn önce {rate}", $"{seconds} s ago {rate}");
    public static string GraphLastMinute => T("Son 1 dakika", "Last minute");
    public static string GraphLastMinutePeak(string rate) => T($"Son 1 dakika, en çok {rate}", $"Last minute, peak {rate}");
    public static string DetailSize => T("Boyut", "Size");
    public static string DetailSource => T("Kaynak", "Source");
    public static string DetailFolder => T("Klasör", "Folder");
    public static string DetailFinished => T("Bitiş", "Finished");

    // ── Alt çubuk ───────────────────────────────────────────────────────────
    public static string SpeedLimit => T("Hız sınırı", "Speed limit");
    public static string SpeedLimitOff => T("Yok", "Off");
    public static string NoLimit => T("Sınır yok", "No limit");
    public static string KilobytesPerSecond => T("KB/sn", "KB/s");
    public static string CustomLimitName => T("Kendi sınırın, KB/sn", "Your own limit, KB/s");
    public static string CustomLimitError => T("Tam sayı yaz, örneğin 750", "Enter a whole number, such as 750");
    public static string Apply => T("Uygula", "Apply");
    public static string Schedule => T("Zamanlayıcı", "Schedule");
    public static string ScheduleOff => T("Kapalı", "Off");
    public static string ScheduleStartHere => T("İndirmeleri bu saatte başlat", "Start downloads at this time");
    public static string ScheduleStart => T("Başlangıç", "Start");
    public static string ScheduleStartName => T("Başlangıç saati", "Start time");
    public static string ScheduleEnd => T("Bitiş", "End");
    public static string ScheduleEndName => T("Bitiş saati", "End time");
    public static string SchedulePauseAtEnd => T("Bitiş saatinde duraklat", "Pause at the end time");
    public static string WhenAllDone => T("Hepsi bitince", "When all done");
    public static string CompletionNothing => T("Hiçbir şey yapma", "Do nothing");
    public static string CompletionShutdown => T("Bilgisayarı kapat", "Shut down computer");
    public static string CompletionSleep => T("Uyku moduna al", "Sleep");
    public static string CompletionExit => T("Akıncı'yı kapat", "Exit Akıncı");
    public static string SwitchToLight => T("Açık temaya geç", "Switch to light theme");
    public static string SwitchToDark => T("Koyu temaya geç", "Switch to dark theme");
    public static string Settings => T("Ayarlar", "Settings");

    // ── Sistem tepsisi ──────────────────────────────────────────────────────
    public static string TrayShow => T("Göster", "Show");
    public static string TrayExit => T("Akıncı'yı kapat", "Exit Akıncı");

    // ── Güvenlik ────────────────────────────────────────────────────────────
    public static string VerdictScanning => T("Taranıyor", "Scanning");
    public static string VerdictWarnings(int count) => T($"{count} antivirüs uyardı", count == 1 ? "1 antivirus alert" : $"{count} antivirus alerts");
    public static string VerdictWarningsOf(int count, int total) => T($"{count} / {total} antivirüs uyardı", $"{count} of {total} antivirus engines raised an alert");
    public static string VerdictClean => T("Temiz", "Clean");
    public static string VerdictCleanIn(int total) => T($"{total} antivirüste temiz", $"Clean in {total} antivirus engines");
    public static string VerdictNoRecord => T("Kaydı yok", "No record");
    public static string VerdictNotScanned => T("Taranmadı", "Not scanned");

    public static string SecurityAwaitingScan => T("Tarama Bekleniyor", "Awaiting scan");
    public static string SecurityNotFound => T("VirusTotal veritabanında kaydı yok (Bilinmeyen/Yeni dosya)", "Not in VirusTotal database (unknown/new file)");
    public static string SecurityNoApiKey => T("VirusTotal API anahtarı girilmedi (Tarama atlandı)", "No VirusTotal API key (scan skipped)");
    public static string SecurityRateLimited => T("VirusTotal API istek limiti aşıldı (Rate limit)", "VirusTotal API rate limit reached");
    public static string SecurityInvalidResponse => T("VirusTotal yanıtı çözümlenemedi", "Could not read the VirusTotal response");
    public static string SecurityConnectionError => T("VirusTotal bağlantı hatası", "VirusTotal connection error");
    public static string SecurityNoEngineResults => T("Hiçbir antivirüs motoru sonuç bildirmedi", "No antivirus engine reported a result");
    public static string SecurityThreat(int malicious, int total) => total > 0
        ? T($"{malicious}/{total} motor zararlı uyarısı verdi!", $"{malicious}/{total} engines flagged this file!")
        : T($"{malicious} motor zararlı uyarısı verdi!", $"{malicious} engines flagged this file!");
    public static string SecurityClean(int harmless, int total) =>
        T($"{harmless}/{total} antivirüs motorundan geçti, güvenli", $"Passed {harmless}/{total} antivirus engines, safe");

    // ── İndirme hataları (DownloadErrorText) ────────────────────────────────
    // Türkçe metinler çekirdek katmandaki istisna mesajlarıyla birebir aynıdır.
    public static string ErrorUrlEmpty => T("İndirme URL'i boş olamaz.", "The download URL is empty.");
    public static string ErrorUrlInvalid(string url) => T($"Geçersiz URL formatı: '{url}'.", $"Not a valid URL: '{url}'.");
    public static string ErrorUrlUnsupportedScheme(string scheme) => T(
        $"Desteklenmeyen URL şeması: '{scheme}'. Yalnızca HTTP, HTTPS, FTP ve FTPS desteklenir.",
        $"Unsupported URL scheme: '{scheme}'. Only HTTP, HTTPS, FTP and FTPS are supported.");
    public static string ErrorUserNameRequired(string authType) => T(
        $"{authType} kimlik doğrulama için kullanıcı adı boş olamaz.",
        $"{authType} authentication needs a user name.");
    public static string ErrorKerberosUserNameRequired => T(
        "Kerberos kimlik doğrulama için kullanıcı adı veya kullanıcı anahtarı boş olamaz.",
        "Kerberos authentication needs a user name or principal.");
    public static string ErrorInsufficientDiskSpace(string required, string available) => T(
        $"Hedef sürücüde yetersiz disk alanı. Gerekli: {required}, Kullanılabilir: {available}.",
        $"Not enough disk space on the target drive. Needed: {required}, available: {available}.");
    public static string ErrorHlsEncryption => T(
        "Bu yayın desteklenmeyen bir yöntemle (DRM) şifrelenmiş, indirilemez.",
        "This stream is encrypted with an unsupported method (DRM) and cannot be downloaded.");
    public static string ErrorHlsNoSegments => T(
        "Oynatma listesinde indirilecek video bölümü bulunamadı.",
        "The playlist contains no video segments to download.");
    public static string ErrorServerStalled => T(
        "Sunucu veri göndermeyi kesti. Biraz sonra yeniden deneyin.",
        "The server stopped sending data. Try again later.");
    public static string ErrorHtmlInsteadOfFile => T(
        "Sunucu doğrudan dosya yerine bir web sayfası (HTML) döndürdü. Yapıştırdığınız bağlantı doğrudan dosya indirme linki (Direct Download Link) değil, bir web sayfasıdır.",
        "The server returned a web page (HTML) instead of the file. The link you pasted is a web page, not a direct download link.");
    public static string ErrorRangeNotHonored(int chunkIndex, long offset) => T(
        $"Sunucu kısmi içerik (HTTP 206 Partial Content) yerine dosyanın tamamını (HTTP 200 OK) döndürdü. " +
        $"Chunk #{chunkIndex} (Ofset: {offset}) için dosya bozulmasını önlemek amacıyla indirme durduruldu.",
        $"The server sent the whole file (HTTP 200 OK) instead of the requested part (HTTP 206 Partial Content). " +
        $"The download was stopped at part #{chunkIndex} (offset {offset}) so the file is not corrupted.");
    public static string ErrorServerStatus(int chunkIndex, int statusCode, string? reasonPhrase) => T(
        $"Chunk #{chunkIndex} indirilemedi. Sunucu HTTP {statusCode} ({reasonPhrase}) döndü.",
        $"Part #{chunkIndex} could not be downloaded. The server returned HTTP {statusCode} ({reasonPhrase}).");
    public static string ErrorDifferentFile(string expected, string actual) => T(
        $"Yeni bağlantı başka bir dosyaya gidiyor. Beklenen boyut: {expected}, bağlantıdaki: {actual}.",
        $"The new link leads to a different file. Expected size: {expected}, size behind the link: {actual}.");

    // ── Bildirimler ─────────────────────────────────────────────────────────
    public static string RunningInBackgroundTitle => T("Akıncı arka planda çalışıyor", "Akıncı is running in the background");
    public static string RunningInBackgroundBody => T(
        "İndirmeler sürüyor. Bildirim alanındaki simgesinden geri açabilirsin.",
        "Downloads continue. You can reopen it from its icon in the notification area.");
    public static string LinkCopied => T("Adres kopyalandı", "Link copied");
    public static string Sha256Copied => T("SHA-256 kopyalandı", "SHA-256 copied");
    public static string DownloadFinished(string fileName) => T($"{fileName} indi", $"{fileName} downloaded");
    public static string DownloadFailed(string fileName) => T($"{fileName} inemedi", $"{fileName} failed");
    public static string RestartFailed(string fileName) => T($"{fileName} baştan indirilemedi", $"Couldn't start {fileName} over");
    public static string DeleteFailed(string fileName) => T($"{fileName} silinemedi", $"Couldn't delete {fileName}");
    public static string AddFailed(string fileName) => T($"{fileName} eklenemedi", $"Couldn't add {fileName}");
    public static string LinkRefreshed => T("Bağlantı yenilendi, indirme sürüyor", "Link replaced, download continues");
    public static string LinkRefreshFailed => T("Bağlantı yenilenemedi", "Couldn't replace the link");
    public static string FileNotFoundTitle => T("Dosya yerinde yok", "File not found");
    public static string FileNotFoundBody => T(
        "Taşınmış ya da silinmiş olabilir. Menüden baştan indirebilirsin.",
        "It may have been moved or deleted. You can start it over from the menu.");
    public static string FolderNotFound => T("Klasör yerinde yok", "Folder not found");
    public static string CannotOpenFile => T("Dosya açılamadı", "Couldn't open the file");
    public static string CannotOpenFolder => T("Klasör açılamadı", "Couldn't open the folder");
    public static string CannotOpenReport => T("Rapor açılamadı", "Couldn't open the report");
    public static string FileDeleted => T("Dosya silindi", "File deleted");
    public static string RemovedFromList => T("Listeden kaldırıldı", "Removed from the list");
    public static string Undo => T("Geri al", "Undo");
    public static string BrowserDownloadAdded => T("Tarayıcıdan indirme eklendi", "Download added from the browser");
    public static string InternetBack => T("İnternet geldi, duran indirmeler sürüyor", "Internet is back, stopped downloads continue");
    public static string ShutdownCanceled => T("Kapatma iptal edildi", "Shutdown canceled");
    public static string ScheduleStarted => T("Zamanlayıcı indirmeleri başlattı", "Schedule started the downloads");
    public static string ScheduleStartedAt(string time) => T($"Başlangıç saati {time}.", $"Start time {time}.");
    public static string SchedulePaused => T("Zamanlayıcı indirmeleri duraklattı", "Schedule paused the downloads");
    public static string SchedulePausedAt(string time) => T($"Bitiş saati {time}.", $"End time {time}.");
    public static string AllFinished => T("İndirmeler bitti", "Downloads finished");
    public static string AllFinishedShutdown => T("Bilgisayar kapatılacak.", "The computer will shut down.");
    public static string AllFinishedSleep => T("Bilgisayar uykuya alınacak.", "The computer will go to sleep.");
    public static string AllFinishedExit => T("Akıncı kapatılacak.", "Akıncı will exit.");
    /// <summary>Windows'un kapanma uyarısında görünür.</summary>
    public static string ShutdownReason => T(
        "Akıncı bütün indirmeleri bitirdi. Kapatmayı Akıncı penceresinden iptal edebilirsin.",
        "Akıncı finished all downloads. You can cancel the shutdown in the Akıncı window.");

    // ── Yeni indirme penceresi ──────────────────────────────────────────────
    public static string LinksLabel => T("Bağlantılar", "Links");
    public static string LinksHelp => T(
        "Her satıra bir bağlantı. Sıralı dosyalarda numara yerine [01-20] yaz.",
        "One link per line. For numbered files, write [01-20] in place of the number.");
    public static string UnreadableLineFormat => T("Bağlantı olarak okunamadı: {0}", "Not a link: {0}");
    public static string AndMoreFiles(int count) => T($"ve {count} dosya daha", count == 1 ? "and 1 more file" : $"and {count} more files");
    public static string FileNameLabel => T("Dosya adı", "File name");
    public static string FileNamePlaceholder => T("Sunucunun verdiği ad", "Name given by the server");
    public static string FolderLabel => T("Klasör", "Folder");
    public static string ConnectionsLabel => T("Bağlantı sayısı", "Connections");
    public static string ConnectionsHelp => T(
        "Dosya bu kadar parçaya bölünüp aynı anda iner.",
        "The file is split into this many parts that download at the same time.");
    public static string AuthHeader => T("Sunucu giriş istiyorsa", "If the server asks for a sign-in");
    public static string AuthTypeName => T("Giriş türü", "Sign-in type");
    public static string AuthNone => T("Yok", "None");
    public static string UseWindowsCredentials => T("Windows oturumumu kullan", "Use my Windows sign-in");
    public static string UserNameLabel => T("Kullanıcı adı", "User name");
    public static string PasswordLabel => T("Parola", "Password");
    public static string DomainLabel => T("Windows etki alanı", "Windows domain");
    public static string StartDownload => T("İndir", "Download");
    public static string StartDownloads(int count) => T($"{count} dosyayı indir", $"Download {count} files");
    public static string ChooseDownloadFolder => T("İndirme klasörünü seç", "Choose the download folder");

    // ── Bağlantıyı yenileme penceresi ───────────────────────────────────────
    public static string RefreshExplanation(string downloaded) => T(
        $"Aynı dosyanın yeni bağlantısını yapıştır. İnen {downloaded} korunur, indirme kaldığı yerden sürer.",
        $"Paste a new link to the same file. The {downloaded} you already have is kept and the download continues from there.");
    public static string NewLinkLabel => T("Yeni bağlantı", "New link");
    public static string Paste => T("Yapıştır", "Paste");
    public static string RefreshAndContinue => T("Yenile ve devam et", "Replace and continue");
    public static string NewLinkMissing => T("Yeni bağlantıyı yapıştır.", "Paste the new link.");
    public static string NewLinkInvalid => T(
        "http, https ya da ftp ile başlayan tek bir bağlantı yapıştır.",
        "Paste a single link that starts with http, https or ftp.");
    public static string NewLinkSame => T(
        "Bu, eski bağlantının aynısı. Siteden yeni bir bağlantı al.",
        "This is the same as the old link. Get a new one from the site.");

    // ── İndirmeyi sil penceresi ─────────────────────────────────────────────
    public static string DeleteDialogTitle => T("İndirmeyi sil", "Delete download");
    public static string DeleteExplanation(string downloaded) => T(
        $"Listeden kaldırırsan inen {downloaded} diskte kalır. Dosyayı da silersen geri alamazsın.",
        $"If you remove it from the list, the downloaded {downloaded} stays on your disk. If you also delete the file, you can't undo it.");
    public static string DeleteFileToo => T("Dosyayı da sil", "Delete file too");
    public static string RemoveFromList => T("Listeden kaldır", "Remove from list");

    // ── Ayarlar ─────────────────────────────────────────────────────────────
    // Dil seçimi iki dilde de anlaşılsın diye her zaman çift dilli yazılır
    public static string LanguageLabel => "Dil / Language";
    public static string LanguageSystem => T("Sistem dili", "System language");
    public static string LanguageRestartHint => T(
        "Dil, Akıncı yeniden açılınca değişir.",
        "The language changes the next time Akıncı starts.");
    public static string DefaultFolderLabel => T("İndirme klasörü", "Download folder");
    public static string DefaultConnectionsLabel => T("Dosya başına bağlantı", "Connections per file");
    public static string DefaultConnectionsHelp => T("Yeni indirmeler bu sayıyla başlar, en çok 32.", "New downloads start with this many, 32 at most.");
    public static string MaxConcurrentLabel => T("Aynı anda inen dosya", "Files at the same time");
    public static string MaxConcurrentHelp => T("Fazlası sırada bekler. 0 yazarsan sınır olmaz.", "The rest wait in line. Enter 0 for no limit.");
    public static string SectionComputer => T("Bilgisayar", "Computer");
    public static string PreventSleepLabel => T("İndirirken uyuma", "Stay awake while downloading");
    public static string PreventSleepHelp => T("İndirmeler sürerken bilgisayar uyku moduna geçmez.", "The computer doesn't go to sleep while downloads are running.");
    public static string AutoResumeLabel => T("İnternet gelince devam et", "Continue when the internet is back");
    public static string AutoResumeHelp => T("Bağlantı koptuğunda duran indirmeler kendiliğinden sürer.", "Downloads that stopped when the connection was lost continue on their own.");
    public static string ClipboardLabel => T("Kopyalanan bağlantıyı yakala", "Catch copied links");
    public static string ClipboardHelp => T("Yalnızca Akıncı açık ve öndeyken panoya bakar.", "Checks the clipboard only while Akıncı is open and in front.");
    public static string SectionSecurity => T("Güvenlik ve tarayıcı", "Security and browser");
    public static string VirusTotalLabel => T("VirusTotal API anahtarı", "VirusTotal API key");
    public static string VirusTotalPlaceholder => T("64 karakter", "64 characters");
    public static string VirusTotalHelp => T(
        "İnen dosyalar 70 kadar antivirüsle taranır. Boş bırakırsan tarama yapılmaz. Değişiklik, Akıncı yeniden açılınca geçerli olur.",
        "Finished files are checked with about 70 antivirus engines. Leave it empty to skip the check. A change takes effect the next time Akıncı starts.");
    public static string ExtensionLabel => T("Chrome ve Edge eklentisi", "Chrome and Edge extension");
    public static string ExtensionHelp => T("Tarayıcıdaki indirmeleri Akıncı'ya aktarır.", "Hands browser downloads over to Akıncı.");
    public static string InstallExtension => T("Eklentiyi kur", "Install extension");

    // ── Tarayıcı eklentisi penceresi ────────────────────────────────────────
    public static string ExtensionDialogTitle => T("Tarayıcı eklentisi", "Browser extension");
    public static string ExtensionDialogHeader => T("Tarayıcıdaki indirmeler Akıncı'ya gelsin", "Send browser downloads to Akıncı");
    public static string ExtensionDialogBody => T(
        "Eklenti kurulunca Chrome ve Edge'de başlattığın indirmeyi Akıncı devralır. Giriş yaptığın sitelerin dosyaları da oturumunla birlikte aktarılır.",
        "With the extension, Akıncı takes over downloads you start in Chrome and Edge. Files from sites you are signed in to come with your session.");
    public static string ExtensionDialogStatus => T(
        "Eklentiyi kur dediğinde eklentinin Chrome Web Mağazası sayfası açılır. Orada “Chrome'a ekle” demen yeterli.",
        "Install extension opens its Chrome Web Store page. Choose “Add to Chrome” there.");
    public static string DontAskAgain => T("Bir daha sorma", "Don't ask again");
    public static string Later => T("Daha sonra", "Later");
    public static string ExtensionFilesNotFound => T(
        "Eklenti dosyaları bulunamadı. Akıncı klasöründe “extension” klasörü olmalı.",
        "Extension files not found. The Akıncı folder should contain an “extension” folder.");
    public static string ExtensionPermissionError(string message) => T(
        $"Kurulum izni yok: {message} Akıncı'yı yönetici olarak açıp yeniden dene.",
        $"No permission to install: {message} Run Akıncı as administrator and try again.");
    public static string ExtensionInstallFailed(string message) => T($"Eklenti kurulamadı: {message}", $"Couldn't install the extension: {message}");
    public static string ExtensionInstallFailedGeneric => T("Eklenti kurulamadı.", "Couldn't install the extension.");
}
