using Akinci.Application.Ports;
using Akinci.Domain.Enums;
using Akinci.UI.Localization;
using Akinci.UI.ViewModels;
using Avalonia.Threading;

namespace Akinci.UI.Services;

/// <summary>
/// Belirlenen saatlerde indirmeleri otomatik başlatan/durduran, indirme sürerken
/// sistemin uykuya geçmesini engelleyen ve kuyruk bittiğinde kapatma eylemlerini yürüten zamanlayıcı servisi.
/// </summary>
public sealed class DownloadSchedulerService : IDisposable
{
    private readonly SettingsService _settingsService;
    private readonly MainWindowViewModel _mainViewModel;
    private readonly IPowerManagementService _powerManagement;
    private readonly ISystemActionService _systemAction;
    private readonly INotificationService? _notificationService;

    private DispatcherTimer? _timer;
    private int _lastStartTriggerMinute = -1;
    private int _lastStopTriggerMinute = -1;
    private bool _completionActionTriggered;
    private bool _hadActiveDownloads;

    public DownloadSchedulerService(
        SettingsService settingsService,
        MainWindowViewModel mainViewModel,
        IPowerManagementService powerManagement,
        ISystemActionService systemAction,
        INotificationService? notificationService = null)
    {
        _settingsService = settingsService ?? throw new ArgumentNullException(nameof(settingsService));
        _mainViewModel = mainViewModel ?? throw new ArgumentNullException(nameof(mainViewModel));
        _powerManagement = powerManagement ?? throw new ArgumentNullException(nameof(powerManagement));
        _systemAction = systemAction ?? throw new ArgumentNullException(nameof(systemAction));
        _notificationService = notificationService;
    }

    public void Start()
    {
        if (_timer != null) return;

        _timer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(5)
        };
        _timer.Tick += OnTimerTick;
        _timer.Start();
    }

    public void Stop()
    {
        if (_timer != null)
        {
            _timer.Stop();
            _timer.Tick -= OnTimerTick;
            _timer = null;
        }

        _powerManagement.AllowSleep();
    }

    private async void OnTimerTick(object? sender, EventArgs e)
    {
        var settings = _settingsService.Current;
        var now = DateTime.Now;
        int currentMinute = now.Hour * 60 + now.Minute;

        int activeCount = _mainViewModel.ActiveCount;
        int totalCount = _mainViewModel.TotalCount;

        // 1. Uyku Engelleme Yönetimi
        if (settings.PreventSleepWhileDownloading)
        {
            if (activeCount > 0)
            {
                _powerManagement.PreventSleep();
            }
            else
            {
                _powerManagement.AllowSleep();
            }
        }
        else
        {
            _powerManagement.AllowSleep();
        }

        // Aktif indirme durum geçiş takibi
        if (activeCount > 0)
        {
            _hadActiveDownloads = true;
            _completionActionTriggered = false;
        }

        // 2. Akıllı Zamanlayıcı (Scheduler) Kontrolü
        if (settings.SchedulerEnabled)
        {
            if (TryParseTime(settings.SchedulerStartTime, out int startMinute))
            {
                if (currentMinute == startMinute && _lastStartTriggerMinute != currentMinute)
                {
                    _lastStartTriggerMinute = currentMinute;

                    var hasPending = _mainViewModel.AllDownloads.Any(d => d.Status is DownloadStatus.Paused or DownloadStatus.Pending or DownloadStatus.Failed);
                    if (hasPending)
                    {
                        await _mainViewModel.ResumeAllAsync();
                        _notificationService?.ShowNotification(
                            Strings.ScheduleStarted,
                            Strings.ScheduleStartedAt(DisplayFormat.Time(settings.SchedulerStartTime)),
                            NotificationType.Information);
                    }
                }
            }

            if (settings.SchedulerStopDownloadsOnTime && TryParseTime(settings.SchedulerStopTime, out int stopMinute))
            {
                if (currentMinute == stopMinute && _lastStopTriggerMinute != currentMinute)
                {
                    _lastStopTriggerMinute = currentMinute;

                    if (activeCount > 0)
                    {
                        await _mainViewModel.PauseAllAsync();
                        _notificationService?.ShowNotification(
                            Strings.SchedulePaused,
                            Strings.SchedulePausedAt(DisplayFormat.Time(settings.SchedulerStopTime)),
                            NotificationType.Information);
                    }
                }
            }
        }

        // 3. Kuyruk Tamamlandığında Kapanma Eylemi
        if (settings.OnCompletionAction != PostDownloadAction.None && _hadActiveDownloads && !_completionActionTriggered)
        {
            bool allFinished = totalCount > 0 &&
                               activeCount == 0 &&
                               _mainViewModel.AllDownloads.All(d => d.Status is DownloadStatus.Completed or DownloadStatus.Failed);

            if (allFinished)
            {
                _completionActionTriggered = true;
                _hadActiveDownloads = false;

                string nextStep = settings.OnCompletionAction switch
                {
                    PostDownloadAction.Shutdown => Strings.AllFinishedShutdown,
                    PostDownloadAction.Sleep => Strings.AllFinishedSleep,
                    PostDownloadAction.ExitApplication => Strings.AllFinishedExit,
                    _ => ""
                };

                _notificationService?.ShowNotification(
                    Strings.AllFinished,
                    nextStep,
                    NotificationType.Warning);

                await _systemAction.ExecuteActionAsync(settings.OnCompletionAction, Strings.ShutdownReason, MainWindowViewModel.ShutdownCountdownSeconds);
            }
        }
    }

    public static bool TryParseTime(string? timeStr, out int totalMinutes)
    {
        return Akinci.Domain.ValueObjects.TimeSchedule.TryParseTime(timeStr, out totalMinutes);
    }

    public void Dispose()
    {
        Stop();
    }
}
