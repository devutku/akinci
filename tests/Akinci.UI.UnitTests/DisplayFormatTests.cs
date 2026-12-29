using Akinci.UI.Services;

namespace Akinci.UI.UnitTests;

public class DisplayFormatTests
{
    private const double MB = 1024 * 1024;

    [Theory]
    [InlineData(0, "0 B")]
    [InlineData(999, "999 B")]
    [InlineData(4.567 * MB, "4,57 MB")]
    [InlineData(48.3 * MB, "48,3 MB")]
    [InlineData(330 * MB, "330 MB")]
    [InlineData(1010 * MB, "0,99 GB")]
    public void Bytes_UsesThreeSignificantDigitsAndDecimalComma(double bytes, string expected) =>
        Assert.Equal(expected, DisplayFormat.Bytes(bytes));

    [Theory]
    [InlineData(0, "Yok")]
    [InlineData(2 * 1024 * 1024, "2 MB/sn")]
    [InlineData(10 * 1024 * 1024, "10 MB/sn")]
    [InlineData(750 * 1024, "750 KB/sn")]
    public void RateLimit_DropsEmptyDecimals(long limit, string expected) =>
        Assert.Equal(expected, DisplayFormat.RateLimit(limit));

    [Theory]
    [InlineData(30.88, "%30,8")]
    [InlineData(99.99, "%99,9")]
    [InlineData(100, "%100")]
    public void Percent_NeverRoundsUpToFinished(double value, string expected) =>
        Assert.Equal(expected, DisplayFormat.Percent(value));

    [Theory]
    [InlineData(0.2, "1 sn")]
    [InlineData(1251, "20 dk 51 sn")]
    [InlineData(7500, "2 sa 5 dk")]
    [InlineData(double.PositiveInfinity, "")]
    public void Duration_ShowsAtMostTwoUnits(double seconds, string expected) =>
        Assert.Equal(expected, DisplayFormat.Duration(seconds));

    [Fact]
    public void FinishedAt_ShowsTimeTodayAndDateLater()
    {
        var now = new DateTime(2026, 1, 1, 12, 0, 0);

        Assert.Equal("09.05", DisplayFormat.FinishedAt(new DateTime(2026, 1, 1, 9, 5, 0), now));
        Assert.Equal("Dün", DisplayFormat.FinishedAt(new DateTime(2025, 12, 31, 23, 59, 0), now));
        Assert.Equal("5 Ağu 2025", DisplayFormat.FinishedAt(new DateTime(2025, 8, 5, 10, 0, 0), now));
        Assert.Equal("", DisplayFormat.FinishedAt(null, now));
    }

    [Theory]
    [InlineData("ISO", "ubuntu.iso")]
    [InlineData("ışık", "Işık Gösterisi.mp4")]
    [InlineData("sinyal işleme", "SİNYAL İŞLEME.7z")]
    public void SearchKey_IgnoresCaseAndTurkishLetters(string query, string fileName) =>
        Assert.Contains(DisplayFormat.SearchKey(query), DisplayFormat.SearchKey(fileName));
}
