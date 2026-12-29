using Akinci.Application.Ports;
using Akinci.Domain.Enums;
using Akinci.UI.Services;
using Avalonia.Styling;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Akinci.UI.ViewModels;

/// <summary>Alt çubuktaki açılır listelerden birinin seçeneği.</summary>
public partial class ChoiceViewModel(string label, long value) : ObservableObject
{
    public string Label { get; } = label;
    public long Value { get; } = value;

    [ObservableProperty]
    private bool _isSelected;
}

/// <summary>
/// Pencerenin altındaki çubuk: hız sınırı, zamanlayıcı, hepsi bitince ne olacağı ve tema.
/// Değişiklikler anında kaydedilir ve işler.
/// </summary>
public partial class BottomBarViewModel : ObservableObject
{
    private const long Megabyte = 1024 * 1024;

    private readonly SettingsService _settingsService;
    private readonly IBandwidthThrottler? _throttler;

    public BottomBarViewModel(SettingsService settingsService, IBandwidthThrottler? throttler = null)
    {
        _settingsService = settingsService;
        _throttler = throttler;
        SelectCurrent();
    }

    private AppSettings Settings => _settingsService.Current;

    private void Save()
    {
        _settingsService.SaveSettings(Settings);
        SelectCurrent();
        OnPropertyChanged(string.Empty);
    }

    private void SelectCurrent()
    {
        foreach (var choice in SpeedLimits) choice.IsSelected = choice.Value == Settings.SpeedLimitBytesPerSecond;
        foreach (var choice in CompletionActions) choice.IsSelected = choice.Value == (long)Settings.OnCompletionAction;
    }

    // --- Hız sınırı ---

    public IReadOnlyList<ChoiceViewModel> SpeedLimits { get; } =
    [
        new("Sınır yok", 0),
        new("1 MB/sn", Megabyte),
        new("2 MB/sn", 2 * Megabyte),
        new("5 MB/sn", 5 * Megabyte),
        new("10 MB/sn", 10 * Megabyte)
    ];

    public string SpeedLimitText => DisplayFormat.RateLimit(Settings.SpeedLimitBytesPerSecond);

    [ObservableProperty]
    private string _customLimit = "";

    [ObservableProperty]
    private string? _customLimitError;

    partial void OnCustomLimitChanged(string value) => CustomLimitError = null;

    [RelayCommand]
    private void SetSpeedLimit(ChoiceViewModel choice) => ApplySpeedLimit(choice.Value);

    /// <returns>Yazılan değer kullanılabilir bir sayıysa true.</returns>
    public bool TryApplyCustomLimit()
    {
        if (!long.TryParse(CustomLimit.Trim(), out long kilobytes) || kilobytes is <= 0 or > 100_000_000)
        {
            CustomLimitError = "Tam sayı yaz, örneğin 750";
            return false;
        }

        CustomLimit = "";
        ApplySpeedLimit(kilobytes * 1024);
        return true;
    }

    private void ApplySpeedLimit(long bytesPerSecond)
    {
        Settings.SpeedLimitBytesPerSecond = bytesPerSecond;
        if (_throttler != null) _throttler.LimitBytesPerSecond = bytesPerSecond;
        Save();
    }

    // --- Zamanlayıcı ---

    public string ScheduleText => ScheduleEnabled ? $"{ScheduleStart}–{ScheduleStop}" : "Kapalı";

    public bool ScheduleEnabled
    {
        get => Settings.SchedulerEnabled;
        set { Settings.SchedulerEnabled = value; Save(); }
    }

    public bool PauseAtStop
    {
        get => Settings.SchedulerStopDownloadsOnTime;
        set { Settings.SchedulerStopDownloadsOnTime = value; Save(); }
    }

    /// <summary>24 saatlik, noktalı yazılır (02.00). Okunamayan değer yazılırsa eskisi kalır.</summary>
    public string ScheduleStart
    {
        get => ShowTime(Settings.SchedulerStartTime);
        set { Settings.SchedulerStartTime = ReadTime(value) ?? Settings.SchedulerStartTime; Save(); }
    }

    public string ScheduleStop
    {
        get => ShowTime(Settings.SchedulerStopTime);
        set { Settings.SchedulerStopTime = ReadTime(value) ?? Settings.SchedulerStopTime; Save(); }
    }

    private static string ShowTime(string? stored) => (stored ?? "").Replace(':', '.');

    private static string? ReadTime(string? text)
    {
        var digits = (text ?? "").Trim().Replace('.', ':');
        if (!digits.Contains(':') && digits.Length == 4) digits = digits.Insert(2, ":");
        return DownloadSchedulerService.TryParseTime(digits, out int minutes) ? $"{minutes / 60:00}:{minutes % 60:00}" : null;
    }

    // --- Hepsi bitince ---

    public IReadOnlyList<ChoiceViewModel> CompletionActions { get; } =
    [
        new("Hiçbir şey yapma", (long)PostDownloadAction.None),
        new("Bilgisayarı kapat", (long)PostDownloadAction.Shutdown),
        new("Uyku moduna al", (long)PostDownloadAction.Sleep),
        new("Akıncı'yı kapat", (long)PostDownloadAction.ExitApplication)
    ];

    public string CompletionText => CompletionActions.First(a => a.Value == (long)Settings.OnCompletionAction).Label;

    [RelayCommand]
    private void SetCompletion(ChoiceViewModel choice)
    {
        Settings.OnCompletionAction = (PostDownloadAction)choice.Value;
        Save();
    }

    // --- Tema ---

    public bool IsDark => Settings.Theme != AppSettings.LightTheme;
    public bool IsLight => !IsDark;
    public string ThemeHint => IsDark ? "Açık temaya geç" : "Koyu temaya geç";

    [RelayCommand]
    private void ToggleTheme()
    {
        Settings.Theme = IsDark ? AppSettings.LightTheme : AppSettings.DarkTheme;
        Save();
        ApplyTheme(Settings);
    }

    public static void ApplyTheme(AppSettings settings)
    {
        if (Avalonia.Application.Current is { } app)
        {
            app.RequestedThemeVariant = settings.Theme == AppSettings.LightTheme ? ThemeVariant.Light : ThemeVariant.Dark;
        }
    }
}
