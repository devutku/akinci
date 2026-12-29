using System.Globalization;
using Akinci.Domain.ValueObjects;
using Akinci.UI.Localization;
using Akinci.UI.Services;
using Akinci.UI.ViewModels;

namespace Akinci.UI.UnitTests;

/// <summary>
/// <see cref="Loc.Current"/> statik olduğu için dili değiştiren testler aynı koleksiyonda sırayla çalışır.
/// </summary>
[CollectionDefinition("Localization", DisableParallelization = true)]
public sealed class LocalizationCollection;

[Collection("Localization")]
public sealed class LocalizationTests : IDisposable
{
    private const string SampleHash = "e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855";

    public void Dispose() => Loc.Initialize(Loc.TurkishCode);

    [Theory]
    [InlineData("tr", "en-US", AppLanguage.Turkish)]
    [InlineData("en", "tr-TR", AppLanguage.English)]
    [InlineData(null, "tr-TR", AppLanguage.Turkish)]
    [InlineData(null, "en-US", AppLanguage.English)]
    [InlineData(null, "de-DE", AppLanguage.English)]
    [InlineData("xx", "tr-TR", AppLanguage.Turkish)]
    public void Resolve_UsesSettingFirstThenWindowsLanguage(string? setting, string systemCulture, AppLanguage expected)
    {
        Assert.Equal(expected, Loc.Resolve(setting, new CultureInfo(systemCulture)));
    }

    [Fact]
    public void Strings_FollowSelectedLanguage()
    {
        Loc.Initialize(Loc.EnglishCode);
        Assert.Equal("Settings", Strings.Settings);
        Assert.Equal("3 connections", Strings.ConnectionCount(3));
        Assert.Equal("1 connection", Strings.ConnectionCount(1));

        Loc.Initialize(Loc.TurkishCode);
        Assert.Equal("Ayarlar", Strings.Settings);
        Assert.Equal("3 bağlantı", Strings.ConnectionCount(3));
    }

    [Fact]
    public void NumbersAndDates_FollowEnglishRules()
    {
        Loc.Initialize(Loc.EnglishCode);
        var now = new DateTime(2026, 1, 1, 12, 0, 0);

        Assert.Equal("4.57 MB/s", DisplayFormat.Rate(4.567 * 1024 * 1024));
        Assert.Equal("10 MB/s", DisplayFormat.RateLimit(10 << 20));
        Assert.Equal("Off", DisplayFormat.RateLimit(0));
        Assert.Equal("30.8%", DisplayFormat.Percent(30.88));
        Assert.Equal("20 min 51 s", DisplayFormat.Duration(1251));
        Assert.Equal("2 h 5 min", DisplayFormat.Duration(7500));
        Assert.Equal("09:05", DisplayFormat.FinishedAt(new DateTime(2026, 1, 1, 9, 5, 0), now));
        Assert.Equal("Yesterday", DisplayFormat.FinishedAt(new DateTime(2025, 12, 31, 23, 59, 0), now));
        Assert.Equal("5 Aug 2025", DisplayFormat.FinishedAt(new DateTime(2025, 8, 5, 10, 0, 0), now));
    }

    [Fact]
    public void FailureReason_IsTranslatedFromTheTurkishRecord()
    {
        Loc.Initialize(Loc.EnglishCode);

        Assert.Equal(("Link expired", FailureRemedy.NewLink), FailureText.Describe("Chunk #1 indirilemedi. Sunucu HTTP 403 (Forbidden) döndü."));
    }

    /// <summary>İngilizcesi unutulan ya da Türkçesi kopyalanan metin kalmasın.</summary>
    [Fact]
    public void EveryText_IsTranslated()
    {
        string[] sameInBoth = [nameof(Strings.LanguageLabel)];
        var texts = typeof(Strings).GetProperties().Where(p => !sameInBoth.Contains(p.Name)).ToList();

        Loc.Initialize(Loc.TurkishCode);
        var turkish = texts.ToDictionary(p => p.Name, p => (string)p.GetValue(null)!);
        Loc.Initialize(Loc.EnglishCode);

        Assert.All(texts, p =>
        {
            var english = (string)p.GetValue(null)!;
            Assert.NotEqual(turkish[p.Name], english);
            Assert.DoesNotMatch("[çğışöüÇĞİŞÖÜ]", english.Replace("Akıncı", ""));
        });
    }

    [Fact]
    public void NewDownloadDialog_WorksInEnglish()
    {
        Loc.Initialize(Loc.EnglishCode);
        var dialog = new AddDownloadDialogViewModel("C:/") { Url = "https://example.com/a[1-5].zip" };

        Assert.Equal("Download 5 files", dialog.SubmitButtonText);
        Assert.EndsWith("and 2 more files", dialog.DetectedFiles);
        Assert.False(dialog.IsAuthRequired);
        Assert.Null(dialog.BuildCredentials());
    }

    [Fact]
    public void SecurityBadge_IsWrittenInSelectedLanguage()
    {
        var noKey = SecurityVerdict.NoApiKey(SampleHash);
        var infected = SecurityVerdict.Infected(SampleHash, maliciousVotes: 5, totalEngines: 70);

        Loc.Initialize(Loc.EnglishCode);
        Assert.Equal("No VirusTotal API key (scan skipped)", SecurityVerdictText.Format(noKey));
        Assert.Equal("5/70 engines flagged this file!", SecurityVerdictText.Format(infected));
        Assert.Equal("Awaiting scan", SecurityVerdictText.Format(null));

        Loc.Initialize(Loc.TurkishCode);
        Assert.Equal("VirusTotal API anahtarı girilmedi (Tarama atlandı)", SecurityVerdictText.Format(noKey));
        Assert.Equal("5/70 motor zararlı uyarısı verdi!", SecurityVerdictText.Format(infected));
    }

    [Fact]
    public void SecurityBadge_InTurkish_MatchesCoreBadgeForScannedResults()
    {
        Loc.Initialize(Loc.TurkishCode);

        var clean = SecurityVerdict.Clean(SampleHash, harmlessVotes: 68, totalEngines: 70);
        var notFound = SecurityVerdict.NotFound(SampleHash);
        var noEngines = new SecurityVerdict(SampleHash, isScanned: true);

        Assert.Equal(clean.FormatBadge(), SecurityVerdictText.Format(clean));
        Assert.Equal(notFound.FormatBadge(), SecurityVerdictText.Format(notFound));
        Assert.Equal(noEngines.FormatBadge(), SecurityVerdictText.Format(noEngines));
    }
}
