using Akinci.UI.Localization;

namespace Akinci.UI.Services;

/// <summary>Duran indirmeyi sürdürmek için kullanıcının yapacağı iş.</summary>
public enum FailureRemedy
{
    Retry,
    NewLink,
    StartOver
}

/// <summary>
/// Kayıttaki teknik hata metnini, kullanıcının ne yapacağını bilebileceği kısa bir nedene çevirir.
/// Çekirdek bu metni arayüz dili ne olursa olsun Türkçe yazar; aranan parçalar bu yüzden Türkçedir.
/// </summary>
public static class FailureText
{
    /// <param name="reason">DownloadTask.FailureReason ya da istisna iletisi.</param>
    public static (string Text, FailureRemedy Remedy) Describe(string? reason)
    {
        if (string.IsNullOrWhiteSpace(reason)) return (Strings.FailureStopped, FailureRemedy.Retry);

        bool Has(params string[] parts) => parts.Any(p => reason.Contains(p, StringComparison.OrdinalIgnoreCase));

        if (Has("diskten silinmiş")) return (Strings.FailureFileMissing, FailureRemedy.StartOver);
        if (Has("HTTP 206")) return (Strings.FailureCannotContinue, FailureRemedy.StartOver);
        if (Has("web sayfası (HTML)")) return (Strings.FailureLinkIsPage, FailureRemedy.NewLink);
        if (Has("(DRM)")) return (Strings.FailureProtected, FailureRemedy.Retry);
        if (Has("HTTP 401", "HTTP 403", "HTTP 410")) return (Strings.FailureExpired, FailureRemedy.NewLink);
        if (Has("HTTP 404")) return (Strings.FailureNotOnServer, FailureRemedy.NewLink);
        if (Has("HTTP 429")) return (Strings.FailureServerBusy, FailureRemedy.Retry);
        if (Has("HTTP 5", "veri göndermiyor", "zamanında indirilemedi")) return (Strings.FailureServerSilent, FailureRemedy.Retry);
        if (Has("disk", "space", "yer yok")) return (Strings.FailureDiskFull, FailureRemedy.Retry);
        if (Has("host", "socket", "connection", "bağlantı", "network", "timed out", "timeout")) return (Strings.FailureNoInternet, FailureRemedy.Retry);
        return (Strings.FailureStopped, FailureRemedy.Retry);
    }
}
