namespace Akinci.Application.Ports;

/// <summary>
/// Dosya diski üzerinde sparse (in-place) yazım, pre-allocation ve dosya işlemlerini yöneten port arayüzü.
/// </summary>
public interface IFileStorageService
{
    /// <summary>
    /// Hedef dosyayı oluşturur ve toplam boyut biliniyorsa diske yer tahsis eder (pre-allocation).
    /// </summary>
    Task PreAllocateAsync(string filePath, long totalBytes, CancellationToken cancellationToken = default);

    /// <summary>
    /// Belirtilen dosya ofsetine eşzamanlı/güvenli olarak veri bloğunu yazar (RandomAccess).
    /// </summary>
    Task WriteAtAsync(string filePath, long fileOffset, ReadOnlyMemory<byte> data, CancellationToken cancellationToken = default);

    /// <summary>
    /// Dosyanın diskte var olup olmadığını döner.
    /// </summary>
    bool FileExists(string filePath);

    /// <summary>
    /// Mevcut dosyanın boyutunu bayt cinsinden döner.
    /// </summary>
    long GetFileSize(string filePath);

    /// <summary>
    /// Dosyayı diskten siler.
    /// </summary>
    void DeleteFile(string filePath);

    /// <summary>
    /// Dosya üzerinde açık tutulan dosya tanıtıcısını (handle) derhal kapatır ve serbest bırakır.
    /// </summary>
    void CloseHandle(string filePath);

    /// <summary>
    /// İndirme eksiksiz bitince çağrılır: tanıtıcıyı kapatır ve dosyayı diğer programların beklediği olağan haline getirir.
    /// </summary>
    void FinishFile(string filePath) => CloseHandle(filePath);

    /// <summary>
    /// Dosyanın diskte gerçekten kapladığı yer. Seyrek dosyada boyutundan küçüktür.
    /// </summary>
    long GetAllocatedSize(string filePath) => GetFileSize(filePath);

    /// <summary>
    /// Belirtilen hedef dizinin bulunduğu sürücüdeki kullanılabilir boş alanı bayt cinsinden döner (erişilemezse null).
    /// </summary>
    long? GetAvailableFreeSpace(string directoryPath);
}
