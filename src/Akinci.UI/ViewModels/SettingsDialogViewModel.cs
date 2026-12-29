using Akinci.UI.Services;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Akinci.UI.ViewModels;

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

        _settingsService.SaveSettings(current);
    }
}
