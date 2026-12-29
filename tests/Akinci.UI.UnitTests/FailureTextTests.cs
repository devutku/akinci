using Akinci.UI.Services;

namespace Akinci.UI.UnitTests;

public class FailureTextTests
{
    [Theory]
    [InlineData("Chunk #1 indirilemedi. Sunucu HTTP 403 (Forbidden) döndü.", "Bağlantının süresi doldu", true)]
    [InlineData("Sunucu HTTP 404 (NotFound) döndü.", "Dosya sunucuda yok", true)]
    [InlineData("Sunucu HTTP 503 (ServiceUnavailable) döndü.", "Sunucu yanıt vermiyor", false)]
    [InlineData("There is not enough space on the disk.", "Diskte yer kalmadı", false)]
    [InlineData("No such host is known. (example.com:443)", "İnternet bağlantısı koptu", false)]
    [InlineData(null, "İndirme durdu", false)]
    public void Describe_SaysWhatHappenedAndWhetherANewLinkHelps(string? reason, string text, bool needsNewLink) =>
        Assert.Equal((text, needsNewLink), FailureText.Describe(reason));
}
