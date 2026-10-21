using Akinci.Domain.Enums;

namespace Akinci.Application.Ports;

/// <summary>
/// İndirme kuyruğu tamamlandığında bilgisayarı kapatma, uykuya alma veya uygulamadan çıkma gibi
/// sistem eylemlerini yürüten ve gerektiğinde iptal eden servis.
/// </summary>
public interface ISystemActionService
{
    /// <summary>
    /// Belirtilen sistem eylemini yürütür.
    /// </summary>
    /// <param name="action">Gerçekleştirilecek eylem.</param>
    /// <param name="reason">Kapatma / eylem gerekçesi.</param>
    /// <param name="countdownSeconds">Kapatma öncesi kullanıcıya iptal şansı tanıyan geri sayım süresi (Varsayılan: 60 saniye).</param>
    Task ExecuteActionAsync(PostDownloadAction action, string reason = "Akıncı indirmeleri tamamlandı.", int countdownSeconds = 60);

    /// <summary>
    /// Bekleyen bir zamanlı bilgisayar kapatma (shutdown) emrini iptal eder.
    /// </summary>
    void CancelPendingShutdown();

    /// <summary>
    /// Şu anda geri sayımı devam eden aktif bir kapatma emri olup olmadığını bildirir.
    /// </summary>
    bool HasPendingShutdown { get; }

    /// <summary>
    /// Kapatma emri verildiğinde veya iptal edildiğinde tetiklenen durum bildirimi olayı.
    /// </summary>
    event Action<bool>? ShutdownStateChanged;
}
