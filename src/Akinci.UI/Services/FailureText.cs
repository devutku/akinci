namespace Akinci.UI.Services;

/// <summary>
/// Motorun teknik hata metnini, kullanıcının ne yapacağını bilebileceği kısa bir nedene çevirir.
/// </summary>
public static class FailureText
{
    public const string Expired = "Bağlantının süresi doldu";
    public const string FileMissing = "Dosya diskten silinmiş";

    /// <param name="reason">DownloadTask.FailureReason ya da istisna iletisi.</param>
    /// <returns>Kısa neden ve yeni bir bağlantının işe yarayıp yaramayacağı.</returns>
    public static (string Text, bool NeedsNewLink) Describe(string? reason)
    {
        if (string.IsNullOrWhiteSpace(reason)) return ("İndirme durdu", false);

        bool Has(params string[] parts) => parts.Any(p => reason.Contains(p, StringComparison.OrdinalIgnoreCase));

        if (Has("diskten silinmiş")) return (FileMissing, false);
        if (Has("HTTP 401", "HTTP 403", "HTTP 410")) return (Expired, true);
        if (Has("HTTP 404")) return ("Dosya sunucuda yok", true);
        if (Has("web sayfası (HTML)")) return ("Bağlantı dosyaya değil, sayfaya gidiyor", true);
        if (Has("HTTP 429")) return ("Sunucu çok istek aldığı için bekletiyor", false);
        if (Has("HTTP 5")) return ("Sunucu yanıt vermiyor", false);
        if (Has("disk", "space", "yer yok")) return ("Diskte yer kalmadı", false);
        if (Has("host", "socket", "connection", "bağlantı", "network", "timed out", "timeout")) return ("İnternet bağlantısı koptu", false);
        return ("İndirme durdu", false);
    }
}
