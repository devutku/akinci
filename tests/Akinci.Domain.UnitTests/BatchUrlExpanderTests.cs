using Akinci.Domain.ValueObjects;
using Xunit;

namespace Akinci.Domain.UnitTests;

public class BatchUrlExpanderTests
{
    [Fact]
    public void Expand_PaddedNumberRange_GeneratesFormattedSequence()
    {
        string pattern = "https://example.com/albums/track_[01-05].mp3";
        var result = BatchUrlExpander.Expand(pattern);

        Assert.Equal(5, result.Count);
        Assert.Equal("https://example.com/albums/track_01.mp3", result[0]);
        Assert.Equal("https://example.com/albums/track_02.mp3", result[1]);
        Assert.Equal("https://example.com/albums/track_03.mp3", result[2]);
        Assert.Equal("https://example.com/albums/track_04.mp3", result[3]);
        Assert.Equal("https://example.com/albums/track_05.mp3", result[4]);
    }

    [Fact]
    public void Expand_UnpaddedNumberRange_GeneratesRegularNumbers()
    {
        string pattern = "https://cdn.example.com/parts/part[8-11].rar";
        var result = BatchUrlExpander.Expand(pattern);

        Assert.Equal(4, result.Count);
        Assert.Equal("https://cdn.example.com/parts/part8.rar", result[0]);
        Assert.Equal("https://cdn.example.com/parts/part9.rar", result[1]);
        Assert.Equal("https://cdn.example.com/parts/part10.rar", result[2]);
        Assert.Equal("https://cdn.example.com/parts/part11.rar", result[3]);
    }

    [Fact]
    public void Expand_LetterRange_GeneratesSequentialLetters()
    {
        string pattern = "https://example.com/docs/chapter_[a-d].pdf";
        var result = BatchUrlExpander.Expand(pattern);

        Assert.Equal(4, result.Count);
        Assert.Equal("https://example.com/docs/chapter_a.pdf", result[0]);
        Assert.Equal("https://example.com/docs/chapter_b.pdf", result[1]);
        Assert.Equal("https://example.com/docs/chapter_c.pdf", result[2]);
        Assert.Equal("https://example.com/docs/chapter_d.pdf", result[3]);
    }

    [Fact]
    public void Expand_MultipleLinesAndPatterns_CombinesAll()
    {
        string input = """
            https://example.com/file1.zip
            https://example.com/images/img_[01-03].png
            https://example.com/file2.iso
            """;

        var result = BatchUrlExpander.Expand(input);

        Assert.Equal(5, result.Count);
        Assert.Equal("https://example.com/file1.zip", result[0]);
        Assert.Equal("https://example.com/images/img_01.png", result[1]);
        Assert.Equal("https://example.com/images/img_02.png", result[2]);
        Assert.Equal("https://example.com/images/img_03.png", result[3]);
        Assert.Equal("https://example.com/file2.iso", result[4]);
    }

    [Fact]
    public void Expand_SafetyMaxCap_EnforcesLimit()
    {
        string pattern = "https://example.com/file_[1-100].zip";
        var result = BatchUrlExpander.Expand(pattern, maxItems: 10);

        Assert.Equal(10, result.Count);
        Assert.Equal("https://example.com/file_1.zip", result[0]);
        Assert.Equal("https://example.com/file_10.zip", result[9]);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Expand_EmptyOrWhitespace_ReturnsEmptyList(string? input)
    {
        var result = BatchUrlExpander.Expand(input);
        Assert.Empty(result);
    }
}
