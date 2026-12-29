using Akinci.Domain.ValueObjects;
using Xunit;

namespace Akinci.Domain.UnitTests;

public class SafeFileNameTests
{
    [Theory]
    [InlineData("Türkçe dosya.pdf", "Türkçe dosya.pdf")]
    [InlineData("a:b?.zip", "a_b_.zip")]
    [InlineData("setup.exe. ", "setup.exe")]
    [InlineData("nul.txt", "_nul.txt")]
    [InlineData("fatura\u202Efdp.exe", "faturafdp.exe")]
    [InlineData("klasor/", "download.bin")]
    [InlineData(null, "download.bin")]
    public void Sanitize_ReturnsUsableName(string? name, string expected) =>
        Assert.Equal(expected, SafeFileName.Sanitize(name));

    [Fact]
    public void Sanitize_LongName_KeepsExtension()
    {
        var result = SafeFileName.Sanitize(new string('a', 400) + ".zip");

        Assert.Equal(200, result.Length);
        Assert.EndsWith(".zip", result);
    }

    [Theory]
    [InlineData("https://example.com/T%C3%BCrk%C3%A7e%20dosya.pdf", "Türkçe dosya.pdf")]
    [InlineData("https://example.com/%E0%A4%A.zip", "%E0%A4%A.zip")]
    public void UrlFileName_IsDecoded(string url, string expected) =>
        Assert.Equal(expected, DownloadUrl.Create(url).GetFileNameFromUrl());
}
