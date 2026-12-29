using System.Collections.ObjectModel;
using System.Diagnostics;
using Akinci.Application.DTOs;
using Akinci.Application.Ports;
using Akinci.Application.UseCases.PauseDownload;
using Akinci.Application.UseCases.RestartDownload;
using Akinci.Application.UseCases.ResumeDownload;
using Akinci.Application.UseCases.StartDownload;
using Akinci.Domain.Entities;
using Akinci.Domain.Enums;
using Akinci.Domain.ValueObjects;
using Akinci.UI.Localization;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Akinci.UI.ViewModels;

public partial class DownloadItemViewModel : ObservableObject
{
    private readonly StartDownloadCommandHandler _startHandler;
    private readonly PauseDownloadCommandHandler _pauseHandler;
    private readonly ResumeDownloadCommandHandler _resumeHandler;
    private readonly IDownloadRepository _repository;
    private readonly INotificationService? _notificationService;
    private readonly IFileStorageService? _fileStorage;
    private readonly RestartDownloadCommandHandler _restartHandler;
    private CancellationTokenSource? _downloadCts;
    private Task? _activeRun;
    private bool _isPausing;

    /// <summary>
    /// Görevin son bilinen hâli. İndirme işleyicileri depodan yüklenen kendi kopyalarıyla çalıştığı için
    /// her çalıştırmadan sonra <see cref="ReloadTaskAsync"/> ile tazelenir.
    /// </summary>
    public DownloadTask Task { get; private set; }
    public Guid Id => Task.Id;
    public string Url => Task.Url.Value;
    public string DestinationFilePath => Task.DestinationFilePath;
    public string FileName => Path.GetFileName(Task.DestinationFilePath);
    public bool HasSha256 => !string.IsNullOrEmpty(Task.Sha256Hash);
    public FileCategory Category => FileCategoryDetector.Detect(FileName);

    [ObservableProperty]
    private DownloadStatus _status;

    [ObservableProperty]
    private double _progressPercentage;

    [ObservableProperty]
    private bool _isIndeterminate;

    [ObservableProperty]
    private string _speedText = "0 B/s";

    [ObservableProperty]
    private double _currentSpeedBytesPerSecond;

    [ObservableProperty]
    private string _progressText = "";

    [ObservableProperty]
    private string _totalSizeText = "";

    [ObservableProperty]
    private string _downloadedAndTotalText = "";

    [ObservableProperty]
    private string _etaText = "";

    [ObservableProperty]
    private string _connectionsText = "";

    [ObservableProperty]
    private string _progressBarColor = "#38BDF8";

    [ObservableProperty]
    private string _statusText = Strings.StatusPending;

    [ObservableProperty]
    private string _statusColor = "#94A3B8";

    [ObservableProperty]
    private string _statusTextColor = "#94A3B8";

    [ObservableProperty]
    private string _statusBgColor = "#1E293B";

    [ObservableProperty]
    private string _statusBorderColor = "#334155";

    [ObservableProperty]
    private SecurityVerdict? _securityVerdict;

    [ObservableProperty]
    private string _securityBadgeText = Strings.SecurityAwaitingScan;

    [ObservableProperty]
    private string _securityBgColor = "#1E293B";

    [ObservableProperty]
    private string _securityBorderColor = "#334155";

    [ObservableProperty]
    private string _securityTextColor = "#94A3B8";

    [ObservableProperty]
    private bool _hasThreat;

    [ObservableProperty]
    private bool _isSafe;

    [ObservableProperty]
    private bool _canPause;

    [ObservableProperty]
    private bool _canResume;

    [ObservableProperty]
    private bool _isCompleted;

    public ObservableCollection<ChunkViewModel> Chunks { get; } = new();

    public event Action<DownloadItemViewModel>? Deleted;
    public event Action<DownloadItemViewModel>? StateChanged;

    public DownloadItemViewModel(
        DownloadTask task,
        StartDownloadCommandHandler startHandler,
        PauseDownloadCommandHandler pauseHandler,
        ResumeDownloadCommandHandler resumeHandler,
        IDownloadRepository repository,
        RestartDownloadCommandHandler restartHandler,
        INotificationService? notificationService = null,
        IFileStorageService? fileStorage = null)
    {
        Task = task;
        _startHandler = startHandler;
        _pauseHandler = pauseHandler;
        _resumeHandler = resumeHandler;
        _repository = repository;
        _restartHandler = restartHandler;
        _notificationService = notificationService;
        _fileStorage = fileStorage;

        _status = task.Status;
        _progressPercentage = task.ProgressPercentage;
        _securityVerdict = task.SecurityVerdict;

        RebuildChunks();

        UpdateStatusState(task.Status);
        UpdateProgressMetrics(task.DownloadedBytes, task.TotalBytes, 0);
        UpdateSecurityDisplay(task.SecurityVerdict);
    }

    public void UpdateFromProgress(DownloadProgressDto dto)
    {
        Dispatcher.UIThread.Post(() =>
        {
            // Duraklatma istendikten sonra gelen raporlar satırı yeniden "İndiriliyor" göstermesin
            if (_isPausing) return;

            CurrentSpeedBytesPerSecond = dto.Speed.BytesPerSecond;
            ProgressPercentage = dto.ProgressPercentage;
            SpeedText = dto.Speed.FormatHumanReadable();
            UpdateProgressMetrics(dto.DownloadedBytes, dto.TotalBytes, dto.Speed.BytesPerSecond);
            UpdateStatusState(dto.Status);

            // Chunk'ları güncelle
            foreach (var chunkDto in dto.Chunks)
            {
                if (chunkDto.Index < Chunks.Count)
                {
                    Chunks[chunkDto.Index].UpdateProgress(chunkDto.CurrentOffset);
                }
            }

            if (dto.SecurityVerdict != null)
            {
                UpdateSecurityDisplay(dto.SecurityVerdict);
            }
        });
    }

    private void UpdateProgressMetrics(long downloaded, long? total, double speedBps)
    {
        TotalSizeText = total.HasValue ? FormatBytes(total.Value) : Strings.SizeUnknown;
        string downloadedStr = FormatBytes(downloaded);
        string totalStr = total.HasValue ? FormatBytes(total.Value) : Strings.TotalUnknown;

        DownloadedAndTotalText = $"{downloadedStr} / {totalStr}";
        ProgressText = total.HasValue
            ? $"{downloadedStr} / {totalStr} ({ProgressPercentage:F1}%)"
            : Strings.DownloadedAmount(downloadedStr);
        ConnectionsText = Chunks.Count > 0 ? Strings.ConnectionCount(Chunks.Count) : "";

        bool hasUnknownSize = !total.HasValue || total.Value <= 0;
        IsIndeterminate = hasUnknownSize && Status == DownloadStatus.Downloading;

        UpdateEta(downloaded, total, speedBps);
    }

    private void UpdateEta(long downloaded, long? total, double speedBps)
    {
        if (Status != DownloadStatus.Downloading || speedBps <= 0 || !total.HasValue)
        {
            EtaText = Status switch
            {
                DownloadStatus.Completed => Strings.StatusCompleted,
                DownloadStatus.Paused => Strings.StatusPaused,
                DownloadStatus.Failed => Strings.EtaFailed,
                DownloadStatus.Canceled => Strings.EtaCanceled,
                _ => ""
            };
            return;
        }

        long remainingBytes = Math.Max(0, total.Value - downloaded);
        double seconds = remainingBytes / speedBps;

        if (seconds < 1)
        {
            EtaText = Strings.EtaUnderOneSecond;
        }
        else if (seconds < 60)
        {
            EtaText = Strings.EtaSeconds((int)seconds);
        }
        else if (seconds < 3600)
        {
            int mins = (int)(seconds / 60);
            int secs = (int)(seconds % 60);
            EtaText = Strings.EtaMinutes(mins, secs);
        }
        else
        {
            int hours = (int)(seconds / 3600);
            int mins = (int)((seconds % 3600) / 60);
            EtaText = Strings.EtaHours(hours, mins);
        }
    }

    private static string FormatBytes(long bytes)
    {
        string[] suffixes = { "B", "KB", "MB", "GB", "TB" };
        int i = 0;
        double dbl = bytes;
        while (dbl >= 1024 && i < suffixes.Length - 1)
        {
            dbl /= 1024;
            i++;
        }
        return $"{dbl:0.##} {suffixes[i]}";
    }

    private void UpdateStatusState(DownloadStatus status)
    {
        Status = status;
        CanPause = status == DownloadStatus.Downloading;
        CanResume = status is DownloadStatus.Paused or DownloadStatus.Failed or DownloadStatus.Pending;
        IsCompleted = status == DownloadStatus.Completed;
        IsIndeterminate = (!Task.TotalBytes.HasValue || Task.TotalBytes.Value <= 0) && status == DownloadStatus.Downloading;

        if (status != DownloadStatus.Downloading)
        {
            CurrentSpeedBytesPerSecond = 0;
            SpeedText = "0 B/s";
        }

        (StatusText, StatusTextColor, StatusBgColor, StatusBorderColor, ProgressBarColor) = status switch
        {
            DownloadStatus.Downloading => (Strings.StatusDownloading, "#93C5FD", "#0C2B45", "#1E4E79", "#38BDF8"),  // Pastel Mavi
            DownloadStatus.Completed   => (Strings.StatusCompleted, "#34D399", "#063A29", "#0D6348", "#10B981"),    // Pastel Yeşil
            DownloadStatus.Paused      => (Strings.StatusPaused, "#94A3B8", "#1E293B", "#334155", "#475569"),       // Monokrom Gri
            DownloadStatus.Failed      => (Strings.StatusFailed, "#F87171", "#3C1313", "#6E2222", "#EF4444"),       // Pastel Kırmızı
            DownloadStatus.Canceled    => (Strings.StatusCanceled, "#64748B", "#182234", "#283548", "#334155"),
            _                          => (Strings.StatusPending, "#94A3B8", "#1E293B", "#334155", "#38BDF8")
        };
        StatusColor = StatusTextColor;
    }

    private void UpdateSecurityDisplay(SecurityVerdict? verdict)
    {
        SecurityVerdict = verdict;
        if (verdict == null)
        {
            SecurityBadgeText = SecurityVerdictText.Format(null);
            SecurityBgColor = "#1E293B";
            SecurityBorderColor = "#334155";
            SecurityTextColor = "#64748B";
            HasThreat = false;
            IsSafe = false;
            return;
        }

        SecurityBadgeText = SecurityVerdictText.Format(verdict);
        HasThreat = verdict.HasThreat;
        IsSafe = verdict.IsSafe;

        if (verdict.HasThreat)
        {
            SecurityBgColor = "#3C1313";
            SecurityBorderColor = "#6E2222";
            SecurityTextColor = "#F87171";
        }
        else if (verdict.IsSafe)
        {
            SecurityBgColor = "#063A29";
            SecurityBorderColor = "#0D6348";
            SecurityTextColor = "#34D399";
        }
        else
        {
            SecurityBgColor = "#1E293B";
            SecurityBorderColor = "#334155";
            SecurityTextColor = "#94A3B8";
        }
    }

    private void RebuildChunks()
    {
        Chunks.Clear();
        foreach (var chunk in Task.Chunks)
        {
            Chunks.Add(new ChunkViewModel(chunk.Index, chunk.Range.Start, chunk.Range.End, chunk.CurrentOffset));
        }
    }

    private async Task ReloadTaskAsync()
    {
        Task = await _repository.GetByIdAsync(Id) ?? Task;
        OnPropertyChanged(nameof(HasSha256));
    }

    /// <summary>Kaydedilmiş görevi arayüze yansıtır.</summary>
    private void ShowTaskState()
    {
        RebuildChunks();
        ProgressPercentage = Task.ProgressPercentage;
        UpdateStatusState(Task.Status);
        UpdateProgressMetrics(Task.DownloadedBytes, Task.TotalBytes, 0);
        UpdateSecurityDisplay(Task.SecurityVerdict);
    }

    public Task StartDownloadAsync() =>
        RunAsync((progress, token) => _startHandler.HandleAsync(new StartDownloadCommand(Id, progress), token));

    [RelayCommand]
    public Task ResumeAsync() =>
        RunAsync((progress, token) => _resumeHandler.HandleAsync(new ResumeDownloadCommand(Id, progress), token));

    private Task RunAsync(Func<IProgress<DownloadProgressDto>, CancellationToken, Task> download)
    {
        // Aynı indirme iki kez çalışırsa iki işleyici aynı dosyaya ve kayda yazar
        if (_activeRun is { IsCompleted: false })
        {
            return _activeRun;
        }

        _downloadCts = new CancellationTokenSource();
        return _activeRun = RunCoreAsync(download, _downloadCts.Token);
    }

    private async Task RunCoreAsync(Func<IProgress<DownloadProgressDto>, CancellationToken, Task> download, CancellationToken token)
    {
        UpdateStatusState(DownloadStatus.Downloading);
        StateChanged?.Invoke(this);

        Exception? failure = null;
        try
        {
            await download(new Progress<DownloadProgressDto>(UpdateFromProgress), token);
        }
        catch (Exception ex)
        {
            failure = ex;
        }

        // İşleyici iptali kendi içinde yakalayıp normal döner; gerçek sonuç kaydedilen durumdur
        await ReloadTaskAsync();
        _isPausing = false;
        ShowTaskState();

        if (failure is null or OperationCanceledException)
        {
            OnDownloadFinished(true);
        }
        else
        {
            UpdateStatusState(DownloadStatus.Failed);
            StatusText = Strings.StatusError(DownloadErrorText.Format(failure));
            OnDownloadFinished(false, failure);
        }
    }

    [RelayCommand]
    public async Task PauseAsync()
    {
        if (_activeRun is { IsCompleted: false } run)
        {
            // Durumu çalışan işleyici kaydeder; bitmesini beklemek, geç gelen kaydın sonraki işlemi ezmesini önler
            ShowPausing();
            _downloadCts?.Cancel();
            await run;
            return;
        }

        if (Status is DownloadStatus.Downloading or DownloadStatus.Pending)
        {
            await _pauseHandler.HandleAsync(new PauseDownloadCommand(Id));
            await ReloadTaskAsync();
            UpdateStatusState(DownloadStatus.Paused);
            StateChanged?.Invoke(this);
        }
    }

    /// <summary>
    /// Süren disk yazımının bitmesi zaman alabilir; kullanıcı isteğinin alındığını hemen görsün.
    /// İndirme gerçekten durana kadar <see cref="Status"/> değişmez, böylece kuyruk yerini başkasına vermez.
    /// </summary>
    private void ShowPausing()
    {
        _isPausing = true;
        CanPause = false;
        CurrentSpeedBytesPerSecond = 0;
        SpeedText = "0 B/s";
        EtaText = "";
        StatusText = Strings.StatusPausing;
    }

    public void MarkAsPending()
    {
        if (Status is DownloadStatus.Paused or DownloadStatus.Failed)
        {
            UpdateStatusState(DownloadStatus.Pending);
            StateChanged?.Invoke(this);
        }
    }

    [RelayCommand]
    public async Task RestartAsync()
    {
        await PauseAsync();

        try
        {
            Task = await _restartHandler.HandleAsync(new RestartDownloadCommand(Id));
        }
        catch (Exception ex)
        {
            // Dosyaya dokunulmadı; indirme önceki durumunda kalır
            _notificationService?.ShowNotification(
                Strings.DownloadErrorTitle,
                $"{FileName}: {DownloadErrorText.Format(ex)}",
                NotificationType.Error);
            return;
        }

        OnPropertyChanged(nameof(HasSha256));
        ShowTaskState();
        _ = StartDownloadAsync();
    }

    [RelayCommand]
    public async Task CopyUrlAsync()
    {
        if (Avalonia.Application.Current?.ApplicationLifetime is Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime desktop &&
            desktop.MainWindow?.Clipboard != null)
        {
            await desktop.MainWindow.Clipboard.SetTextAsync(Url);
            _notificationService?.ShowNotification(
                Strings.LinkCopiedTitle,
                Strings.LinkCopiedBody,
                NotificationType.Information);
        }
    }

    [RelayCommand]
    public async Task CopySha256Async()
    {
        if (!string.IsNullOrEmpty(Task.Sha256Hash) &&
            Avalonia.Application.Current?.ApplicationLifetime is Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime desktop &&
            desktop.MainWindow?.Clipboard != null)
        {
            await desktop.MainWindow.Clipboard.SetTextAsync(Task.Sha256Hash);
            _notificationService?.ShowNotification(
                Strings.Sha256CopiedTitle,
                Strings.Sha256CopiedBody,
                NotificationType.Information);
        }
    }

    private void OnDownloadFinished(bool isSuccess, Exception? ex = null)
    {
        StateChanged?.Invoke(this);

        if (isSuccess && Task.Status == DownloadStatus.Completed)
        {
            _notificationService?.ShowNotification(
                Strings.DownloadCompletedTitle,
                Strings.DownloadCompletedBody(FileName),
                NotificationType.Success);

            if (Task.SecurityVerdict != null)
            {
                if (Task.SecurityVerdict.HasThreat)
                {
                    _notificationService?.ShowNotification(
                        Strings.SecurityWarningTitle,
                        $"{FileName}: {SecurityVerdictText.Format(Task.SecurityVerdict)}",
                        NotificationType.Warning);
                }
                else if (Task.SecurityVerdict.IsSafe)
                {
                    _notificationService?.ShowNotification(
                        Strings.SecurityCleanTitle,
                        $"{FileName}: {SecurityVerdictText.Format(Task.SecurityVerdict)}",
                        NotificationType.Success);
                }
            }
        }
        else if (!isSuccess && ex != null)
        {
            _notificationService?.ShowNotification(
                Strings.DownloadErrorTitle,
                $"{FileName}: {DownloadErrorText.Format(ex)}",
                NotificationType.Error);
        }
    }

    [RelayCommand]
    public void OpenFile()
    {
        try
        {
            if (File.Exists(DestinationFilePath))
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = DestinationFilePath,
                    UseShellExecute = true
                });
            }
            else
            {
                OpenFolder();
            }
        }
        catch (Exception ex)
        {
            _notificationService?.ShowNotification(
                Strings.CannotOpenFileTitle,
                Strings.CannotOpenFileBody(ex.Message),
                NotificationType.Error);
        }
    }

    [RelayCommand]
    public void OpenFolder()
    {
        var directory = Path.GetDirectoryName(DestinationFilePath);
        if (!string.IsNullOrEmpty(directory) && Directory.Exists(directory))
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = directory,
                UseShellExecute = true
            });
        }
    }

    [RelayCommand]
    public void OpenSecurityReport()
    {
        if (!string.IsNullOrEmpty(SecurityVerdict?.ScanUrl))
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = SecurityVerdict.ScanUrl,
                UseShellExecute = true
            });
        }
    }

    public Func<DownloadItemViewModel, Task<Views.DeleteDownloadOption>>? ConfirmDeleteHandler { get; set; }

    [RelayCommand]
    public async Task DeleteAsync()
    {
        var option = Views.DeleteDownloadOption.RemoveFromListOnly;
        if (ConfirmDeleteHandler != null)
        {
            option = await ConfirmDeleteHandler(this);
            if (option == Views.DeleteDownloadOption.Cancel)
            {
                return;
            }
        }

        await PauseAsync();

        if (option == Views.DeleteDownloadOption.DeleteFileAndList)
        {
            try
            {
                // Yalnızca indirilen dosyanın kendisi: adı onunla başlayan diğer dosyalar kullanıcıya aittir
                _fileStorage?.DeleteFile(DestinationFilePath);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Dosya meşgul veya kilitli olabilir
            }
        }

        await _repository.DeleteAsync(Task.Id);
        Deleted?.Invoke(this);
    }
}
