using Akinci.Application.Ports;
using Akinci.Domain.Enums;
using Akinci.UI.Localization;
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
        new(Strings.NoLimit, 0),
        .. new[] { 1, 2, 5, 10 }.Select(megabytes => new ChoiceViewModel(DisplayFormat.RateLimit(megabytes * Megabyte), megabytes * Megabyte))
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
            CustomLimitError = Strings.CustomLimitError;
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

    public string ScheduleText => ScheduleEnabled ? $"{ScheduleStart}–{ScheduleStop}" : Strings.ScheduleOff;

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

    /// <summary>24 saatlik; hem 02.00 hem 02:00 okunur. Okunamayan değer yazılırsa eskisi kalır.</summary>
    public string ScheduleStart
    {
        get => DisplayFormat.Time(Settings.SchedulerStartTime);
        set { Settings.SchedulerStartTime = ReadTime(value) ?? Settings.SchedulerStartTime; Save(); }
    }

    public string ScheduleStop
    {
        get => DisplayFormat.Time(Settings.SchedulerStopTime);
        set { Settings.SchedulerStopTime = ReadTime(value) ?? Settings.SchedulerStopTime; Save(); }
    }

    private static string? ReadTime(string? text)
    {
        var digits = (text ?? "").Trim().Replace('.', ':');
        if (!digits.Contains(':') && digits.Length == 4) digits = digits.Insert(2, ":");
        return DownloadSchedulerService.TryParseTime(digits, out int minutes) ? $"{minutes / 60:00}:{minutes % 60:00}" : null;
    }

    // --- Hepsi bitince ---

    public IReadOnlyList<ChoiceViewModel> CompletionActions { get; } =
    [
        new(Strings.CompletionNothing, (long)PostDownloadAction.None),
        new(Strings.CompletionShutdown, (long)PostDownloadAction.Shutdown),
        new(Strings.CompletionSleep, (long)PostDownloadAction.Sleep),
        new(Strings.CompletionExit, (long)PostDownloadAction.ExitApplication)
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
    public string ThemeHint => IsDark ? Strings.SwitchToLight : Strings.SwitchToDark;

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
