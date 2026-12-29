namespace Akinci.Application.DTOs;

/// <summary>
/// Sunucudan (HEAD/GET sorgusu ile) elde edilen dosya üstverisi.
/// </summary>
public sealed record FileMetadataDto(
    long? ContentLength,
    bool SupportsRangeRequests,
    string? SuggestedFileName,
    string? ETag,
    string? ContentType,
    DateTimeOffset? LastModified = null)
{
    /// <summary>
    /// Sunucu bu dosya yerine bir web sayfası mı veriyor? Süresi dolan bağlantılar çoğu sitede hata kodu değil,
    /// giriş sayfası döndürür; bu yanıt dosyanın değiştiği anlamına gelmez.
    /// </summary>
    public bool IsWebPageInsteadOf(string filePath) =>
        ContentType?.StartsWith("text/html", StringComparison.OrdinalIgnoreCase) == true &&
        Path.GetExtension(filePath).ToLowerInvariant() is not (".html" or ".htm" or ".xhtml");
}
