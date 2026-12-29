using Akinci.UI.Localization;
using Akinci.UI.Services;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Akinci.UI.ViewModels;

/// <summary>Ayarlardaki dil seçeneği. <see cref="Code"/> <c>null</c> ise sistem dili izlenir.</summary>
public sealed record LanguageOption(string? Code, string DisplayName);

/// <summary>
/// Ayarlar penceresi. Hız sınırı, zamanlayıcı, bitince yapılacak iş ve tema alt çubuktadır (BottomBarViewModel).
/// </summary>
public partial class SettingsDialogViewModel : ObservableObject
{
    private readonly SettingsService _settingsService;

    [ObservableProperty]
    private string _defaultDirectory;

    [ObservableProperty]
    private decimal? _defaultConnections;

    [ObservableProperty]
    private decimal? _maxConcurrentDownloads;

    [ObservableProperty]
    private string _virusTotalApiKey;

    [ObservableProperty]
    private bool _enableClipboardMonitor;

    [ObservableProperty]
    private bool _preventSleepWhileDownloading;

    [ObservableProperty]
    private bool _autoResumeOnReconnect;

    public IReadOnlyList<LanguageOption> LanguageOptions { get; } =
    [
        new LanguageOption(null, Strings.LanguageSystem),
        new LanguageOption(Loc.TurkishCode, "Türkçe"),
        new LanguageOption(Loc.EnglishCode, "English")
    ];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsLanguageChanged))]
    private LanguageOption _selectedLanguage;

    /// <summary>Seçilen dil şu an kullanılan dilden farklıysa yeniden başlatma notu gösterilir.</summary>
    public bool IsLanguageChanged =>
        Loc.Resolve(SelectedLanguage.Code, System.Globalization.CultureInfo.CurrentUICulture) != Loc.Current;

    public SettingsService SettingsService => _settingsService;

    public SettingsDialogViewModel(SettingsService settingsService)
    {
        _settingsService = settingsService;
        var current = settingsService.Current;
        _defaultDirectory = current.DefaultDownloadDirectory;
        _defaultConnections = current.DefaultConnections;
        _maxConcurrentDownloads = current.MaxConcurrentDownloads;
        _virusTotalApiKey = current.VirusTotalApiKey ?? "";
        _enableClipboardMonitor = current.EnableClipboardMonitor;
        _preventSleepWhileDownloading = current.PreventSleepWhileDownloading;
        _autoResumeOnReconnect = current.AutoResumeOnReconnect;
        _selectedLanguage = LanguageOptions.FirstOrDefault(o => o.Code == current.Language) ?? LanguageOptions[0];
    }

    public void Save()
    {
        var current = _settingsService.Current;

        // Boş bırakılan alan eski değerini korur
        if (!string.IsNullOrWhiteSpace(DefaultDirectory)) current.DefaultDownloadDirectory = DefaultDirectory.Trim();
        current.DefaultConnections = (int)Math.Clamp(DefaultConnections ?? current.DefaultConnections, 1, 32);
        current.MaxConcurrentDownloads = (int)Math.Max(0, MaxConcurrentDownloads ?? current.MaxConcurrentDownloads);
        current.VirusTotalApiKey = string.IsNullOrWhiteSpace(VirusTotalApiKey) ? null : VirusTotalApiKey.Trim();
        current.EnableClipboardMonitor = EnableClipboardMonitor;
        current.PreventSleepWhileDownloading = PreventSleepWhileDownloading;
        current.AutoResumeOnReconnect = AutoResumeOnReconnect;
        current.Language = SelectedLanguage.Code;

        _settingsService.SaveSettings(current);
    }
}
