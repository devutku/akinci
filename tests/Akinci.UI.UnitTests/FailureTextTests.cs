using Akinci.Application.Exceptions;
using Akinci.UI.Services;

namespace Akinci.UI.UnitTests;

public class FailureTextTests
{
    [Theory]
    [InlineData("Chunk #1 indirilemedi. Sunucu HTTP 403 (Forbidden) döndü.", "Bağlantının süresi doldu", FailureRemedy.NewLink)]
    [InlineData("Sunucu HTTP 404 (NotFound) döndü.", "Dosya sunucuda yok", FailureRemedy.NewLink)]
    [InlineData("Sunucu HTTP 503 (ServiceUnavailable) döndü.", "Sunucu yanıt vermiyor", FailureRemedy.Retry)]
    [InlineData("Sunucu 30 saniyedir veri göndermiyor.", "Sunucu yanıt vermiyor", FailureRemedy.Retry)]
    [InlineData("There is not enough space on the disk.", "Diskte yer kalmadı", FailureRemedy.Retry)]
    [InlineData("No such host is known. (example.com:443)", "İnternet bağlantısı koptu", FailureRemedy.Retry)]
    [InlineData(null, "İndirme durdu", FailureRemedy.Retry)]
    public void Describe_SaysWhatHappenedAndWhatHelps(string? reason, string text, FailureRemedy remedy) =>
        Assert.Equal((text, remedy), FailureText.Describe(reason));

    /// <summary>Kısa neden, çekirdeğin yazdığı metinden bulunur; o metin değişirse bu test düşer.</summary>
    [Fact]
    public void Describe_RecognizesTheCoreExceptions()
    {
        Assert.Equal(FailureRemedy.NewLink, FailureText.Describe(new HtmlInsteadOfFileException().Message).Remedy);
        Assert.Equal(FailureRemedy.StartOver, FailureText.Describe(new RangeNotHonoredException(1, 500).Message).Remedy);
        Assert.Equal("Yayın korumalı (DRM), indirilemez",
            FailureText.Describe(new HlsStreamException(HlsStreamFailure.UnsupportedEncryption).Message).Text);
    }
}
