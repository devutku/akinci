namespace Akinci.Application.Exceptions;

public enum HlsStreamFailure
{
    /// <summary>Akış, desteklenmeyen bir yöntemle (ör. SAMPLE-AES / DRM) şifreli.</summary>
    UnsupportedEncryption,

    /// <summary>Oynatma listesinde indirilecek segment yok.</summary>
    NoSegments
}

/// <summary>
/// HLS akışı indirilemeyecek durumda olduğunda fırlatılır; yeniden denemek işe yaramaz.
/// </summary>
public sealed class HlsStreamException : InvalidOperationException
{
    public HlsStreamFailure Failure { get; }

    public HlsStreamException(HlsStreamFailure failure)
        : base(failure == HlsStreamFailure.UnsupportedEncryption
            ? "Bu yayın desteklenmeyen bir yöntemle (DRM) şifrelenmiş, indirilemez."
            : "Oynatma listesinde indirilecek video bölümü bulunamadı.")
    {
        Failure = failure;
    }
}
