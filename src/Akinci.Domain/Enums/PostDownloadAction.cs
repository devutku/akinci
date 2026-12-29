namespace Akinci.Domain.Enums;

/// <summary>
/// İndirme kuyruğundaki tüm görevler tamamlandığında uygulanabilecek sistem eylemleri.
/// </summary>
public enum PostDownloadAction
{
    /// <summary>
    /// Hiçbir eylem gerçekleştirme (Varsayılan).
    /// </summary>
    None = 0,

    /// <summary>
    /// Bilgisayarı kapat (Shutdown).
    /// </summary>
    Shutdown = 1,

    /// <summary>
    /// Bilgisayarı uyku moduna al (Sleep / Standby).
    /// </summary>
    Sleep = 2,

    /// <summary>
    /// Akıncı uygulamasını kapat (Exit Application).
    /// </summary>
    ExitApplication = 3
}
