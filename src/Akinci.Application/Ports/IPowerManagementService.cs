namespace Akinci.Application.Ports;

/// <summary>
/// İndirmeler devam ederken sistemin otomatik uykuya / hazırda bekletmeye geçmesini yöneten güç servisi.
/// </summary>
public interface IPowerManagementService
{
    /// <summary>
    /// Aktif indirmeler varken sistemin otomatik uyku moduna geçmesini engeller.
    /// </summary>
    void PreventSleep();

    /// <summary>
    /// Uyku engellemesini kaldırarak işletim sisteminin normal güç politikalarına dönmesini sağlar.
    /// </summary>
    void AllowSleep();

    /// <summary>
    /// Sistemin uyku moduna geçmesinin şu an engellenip engellenmediğini bildirir.
    /// </summary>
    bool IsSleepPrevented { get; }
}
