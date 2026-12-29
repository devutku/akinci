using System.Diagnostics;
using Akinci.Application.DTOs;
using Akinci.Application.Ports;
using Akinci.Application.UseCases.PauseDownload;
using Akinci.Application.UseCases.RestartDownload;
using Akinci.Application.UseCases.ResumeDownload;
using Akinci.Application.UseCases.StartDownload;
using Akinci.Application.UseCases.UpdateDownloadUrl;
using Akinci.Domain.Entities;
using Akinci.Domain.Enums;
using Akinci.Domain.Exceptions;
using Akinci.Domain.ValueObjects;
using Akinci.UI.Localization;
using Akinci.UI.Services;
using Avalonia.Input.Platform;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Akinci.UI.ViewModels;

public partial class DownloadItemViewModel : ObservableObject
{
    /// <summary>Bu süre boyunca veri gelmezse hız sıfır gösterilir.</summary>
    private const int StallMilliseconds = 3000;

    private const int HistoryLength = 61;

    private readonly StartDownloadCommandHandler _startHandler;
    private readonly PauseDownloadCommandHandler _pauseHandler;
    private readonly ResumeDownloadCommandHandler _resumeHandler;
    private readonly RestartDownloadCommandHandler _restartHandler;
    private readonly UpdateDownloadUrlCommandHandler? _updateUrlHandler;
    private readonly IDownloadRepository _repository;
    private readonly INotificationService? _notificationService;
    private readonly ConnectionMap _connections = new();

    private CancellationTokenSource? _downloadCts;

    /// <summary>Satırın son işi. Başlatma ve duraklatma sıraya girer: biri diske son halini yazmadan öbürü başlamaz.</summary>
    private Task _run = System.Threading.Tasks.Task.CompletedTask;

    /// <summary>Listeden çıktı; arkada duran motorun sonucu artık gösterilmez.</summary>
    private bool _isRemoved;
    private Task _removal = System.Threading.Tasks.Task.CompletedTask;

    /// <summary>Kayıttaki neden; çekirdek onu hep Türkçe yazar.</summary>
    private string? _failureReason;

    /// <summary>Bu oturumda alınan hatanın arayüz dilindeki tam metni.</summary>
    private string? _failureDetail;

    private long _downloadedBytes;
    private long? _totalBytes;
    private long _lastProgressAt;

    /// <summary>Depodaki son hali. Motor kendi kopyası üzerinde çalıştığı için her indirme bitişinde yeniden okunur.</summary>
    public DownloadTask Task { get; private set; }

    public Guid Id => Task.Id;
    public string Url => Task.Url.Value;
    public string DestinationFilePath => Task.DestinationFilePath;
    public string FileName => Path.GetFileName(Task.DestinationFilePath);
    public string Folder => Path.GetDirectoryName(Task.DestinationFilePath) ?? "";
    public string Host => Uri.TryCreate(Url, UriKind.Absolute, out var uri) ? uri.Host : Url;
    public FileCategory Category => FileCategoryDetector.Detect(FileName);

    /// <summary>Satır başındaki kutuda görünen uzantı.</summary>
    public string Extension
    {
        get
        {
            var extension = Path.GetExtension(FileName).TrimStart('.').ToLowerInvariant();
            return extension.Length is > 0 and <= 5 ? extension : "?";
        }
    }

    [ObservableProperty]
    private DownloadStatus _status;

    /// <summary>Dosya indi, özeti hesaplanıyor ve VirusTotal'e soruluyor.</summary>
    [ObservableProperty]
    private bool _isScanning;

    [ObservableProperty]
    private bool _isSelected;

    /// <summary>Kuyruktaki yeri, 1'den başlar. Kuyrukta değilse 0.</summary>
    [ObservableProperty]
    private int _queuePosition;

    [ObservableProperty]
    private double _currentSpeedBytesPerSecond;

    /// <summary>Saniyede bir alınan hız örnekleri, eskiden yeniye.</summary>
    [ObservableProperty]
    private IReadOnlyList<double> _speedHistory = [];

    // --- Durum ---

    public bool CanPause => Status == DownloadStatus.Downloading;
    public bool CanResume => Status is DownloadStatus.Paused or DownloadStatus.Failed or DownloadStatus.Pending;
    public bool IsActive => Status == DownloadStatus.Downloading;
    public bool IsCompleted => Status == DownloadStatus.Completed;
    public bool IsNotCompleted => !IsCompleted;
    public bool IsFailed => Status == DownloadStatus.Failed;
    public bool IsPaused => Status is DownloadStatus.Paused or DownloadStatus.Canceled;
    public bool IsQueued => Status == DownloadStatus.Pending;
    public bool NeedsNewLink => IsFailed && FailureText.Describe(_failureReason).Remedy == FailureRemedy.NewLink;
    public bool NeedsRestart => IsFailed && FailureText.Describe(_failureReason).Remedy == FailureRemedy.StartOver;
    public bool HasProgress => _downloadedBytes > 0;

    public string StatusText => Status switch
    {
        DownloadStatus.Pending => QueuePosition > 0 ? Strings.QueuePosition(QueuePosition) : Strings.StatusQueued,
        DownloadStatus.Failed => FailureText.Describe(_failureReason).Text,
        DownloadStatus.Downloading => Strings.StatusDownloading,
        DownloadStatus.Completed => Strings.StatusCompleted,
        _ => Strings.StatusPaused
    };

    /// <summary>Hatanın tamamı; satırda kısası görünür, bu ipucunda çıkar.</summary>
    public string? StatusDetail => !IsFailed ? null
        : _failureDetail ?? (Loc.Current == AppLanguage.Turkish ? _failureReason : null);

    /// <summary>Bekleyen satırdaki düğme.</summary>
    public string ContinueLabel => Status switch
    {
        DownloadStatus.Pending => Strings.StartNow,
        DownloadStatus.Failed => NeedsNewLink ? Strings.RefreshLink : NeedsRestart ? Strings.Restart : Strings.Retry,
        _ => Strings.Resume
    };

    // --- Sayılar ---

    public double? RemainingSeconds => _totalBytes is > 0 && CurrentSpeedBytesPerSecond > 0
        ? Math.Max(0, _totalBytes.Value - _downloadedBytes) / CurrentSpeedBytesPerSecond
        : null;

    public string DownloadedText => DisplayFormat.Bytes(_downloadedBytes);
    public string SizeText => _totalBytes is > 0 ? DisplayFormat.Bytes(_totalBytes.Value) : IsCompleted ? DownloadedText : Strings.Unknown;
    public string AmountText => !HasProgress ? _totalBytes is > 0 ? SizeText : Strings.SizeUnknown
        : _totalBytes is > 0 ? $"{DownloadedText} / {SizeText}"
        : Strings.DownloadedAmount(DownloadedText);
    public string PercentText => _totalBytes is > 0 ? DisplayFormat.Percent(100.0 * _downloadedBytes / _totalBytes.Value) : "";
    public string SpeedText => DisplayFormat.Rate(CurrentSpeedBytesPerSecond);
    public string EtaText => RemainingSeconds is { } seconds ? DisplayFormat.Duration(seconds) : "";
    public string FinishedText => DisplayFormat.FinishedAt(Task.CompletedAt, DateTime.Now);

    // --- Ayrıntı paneli ---

    /// <summary>Büyük yazı: yüzde, boyut bilinmiyorsa inen miktar.</summary>
    public string Headline => _totalBytes is > 0 ? PercentText : DownloadedText;
    public string HeadlineStatus => !IsActive ? IsQueued ? Strings.StatusQueued : StatusText
        : EtaText.Length > 0 ? Strings.TimeLeft(EtaText)
        : CurrentSpeedBytesPerSecond > 0 ? Strings.TimeLeftUnknown : Strings.WaitingForData;
    public string HeadlineAmount => IsActive ? SpeedText : AmountText;

    public IReadOnlyList<ChunkSegment> Segments => _connections.Segments;
    public IReadOnlyList<ConnectionLane> Lanes => _connections.Lanes;

    /// <summary>Boyut bilinmiyorken dolgunun yeri: her 16 MB'ta bir şeridi baştan sona geçer.</summary>
    public double? Sweep => _totalBytes is > 0 ? null : _downloadedBytes % (16 << 20) / (double)(16 << 20);

    public bool ShowLaneSpeeds => IsActive;
    public string ConnectionsText => IsActive && Lanes.Count <= Controls.ConnectionColumns.MaxLabels
        ? Strings.ConnectionCountWithSpeeds(Lanes.Count)
        : Strings.ConnectionCount(Lanes.Count);

    public string ConnectionsHint
    {
        get
        {
            if (Lanes.Count <= 1 && (!Task.SupportsRangeRequests || _totalBytes is not > 0))
                return Strings.HintSingleConnection;
            if (IsQueued && !HasProgress)
                return Strings.HintQueued(Lanes.Count);
            if (IsActive && _connections.LastTakeover is { } take)
                return Strings.HintTakeover(take.By, take.From);
            return Strings.HintSharing;
        }
    }

    // --- Güvenlik ---

    public SecurityVerdict? SecurityVerdict => Task.SecurityVerdict;
    public bool HasThreat => SecurityVerdict?.HasThreat == true;
    public bool IsSafe => SecurityVerdict is { IsSafe: true, TotalEngines: > 0 };
    public bool IsUnverified => !HasThreat && !IsSafe;
    public bool HasReport => !string.IsNullOrEmpty(SecurityVerdict?.ScanUrl);
    public bool HasSha256 => !string.IsNullOrEmpty(Task.Sha256Hash);
    public bool CanOpen => IsCompleted && !HasThreat;
    public string Sha256Short => Task.Sha256Hash is { Length: > 20 } hash ? $"{hash[..10]}…{hash[^6..]}" : Task.Sha256Hash ?? "";

    private int Warnings => (SecurityVerdict?.MaliciousVotes ?? 0) + (SecurityVerdict?.SuspiciousVotes ?? 0);

    public string VerdictText => IsScanning ? Strings.VerdictScanning
        : HasThreat ? Strings.VerdictWarnings(Warnings)
        : IsSafe ? Strings.VerdictClean
        : SecurityVerdict is { Reason: SecurityVerdictReason.NotFound } ? Strings.VerdictNoRecord
        : Strings.VerdictNotScanned;

    public string VerdictDetail => IsScanning ? Strings.VerdictScanning
        : HasThreat ? Strings.VerdictWarningsOf(Warnings, SecurityVerdict!.TotalEngines)
        : IsSafe ? Strings.VerdictCleanIn(SecurityVerdict!.TotalEngines)
        : SecurityVerdict is null or { IsScanned: false, Reason: SecurityVerdictReason.None } ? Strings.VerdictNotScanned
        : SecurityVerdictText.Format(SecurityVerdict);

    public Func<DownloadItemViewModel, Task<string?>>? RequestRefreshUrlHandler { get; set; }
    public Func<DownloadItemViewModel, Task<Views.DeleteDownloadOption>>? ConfirmDeleteHandler { get; set; }

    /// <summary>Baştan indirirken en çok kaç bağlantı açılacağı. Devralmalar parça sayısını şişirdiği için gerekir.</summary>
    public Func<int> DefaultConnections { get; set; } = () => 8;

    public event Action<DownloadItemViewModel, Views.DeleteDownloadOption>? Deleted;
    public event Action<DownloadItemViewModel>? StateChanged;

    public DownloadItemViewModel(
        DownloadTask task,
        StartDownloadCommandHandler startHandler,
        PauseDownloadCommandHandler pauseHandler,
        ResumeDownloadCommandHandler resumeHandler,
        IDownloadRepository repository,
        RestartDownloadCommandHandler restartHandler,
        INotificationService? notificationService = null,
        UpdateDownloadUrlCommandHandler? updateUrlHandler = null)
    {
        Task = task;
        _startHandler = startHandler;
        _pauseHandler = pauseHandler;
        _resumeHandler = resumeHandler;
        _restartHandler = restartHandler;
        _updateUrlHandler = updateUrlHandler;
        _repository = repository;
        _notificationService = notificationService;

        _status = task.Status;
        ReadTask();
    }

    partial void OnStatusChanged(DownloadStatus value)
    {
        if (value != DownloadStatus.Downloading) CurrentSpeedBytesPerSecond = 0;
        OnPropertyChanged(string.Empty);
        StateChanged?.Invoke(this);
    }

    partial void OnQueuePositionChanged(int value) => OnPropertyChanged(nameof(StatusText));

    partial void OnIsScanningChanged(bool value)
    {
        OnPropertyChanged(nameof(VerdictText));
        OnPropertyChanged(nameof(VerdictDetail));
    }

    private void ReadTask()
    {
        _downloadedBytes = Task.DownloadedBytes;
        _totalBytes = Task.TotalBytes;
        _failureReason = Task.FailureReason;
        _failureDetail = null;
        _connections.Load(Task.Chunks.Select(c => new ChunkProgressDto(
            c.Index, c.Range.Start, c.Range.End, c.CurrentOffset, c.DownloadedBytes, c.ProgressPercentage, c.IsCompleted)));
    }

    private async Task ReloadAsync()
    {
        Task = await _repository.GetByIdAsync(Id) ?? Task;
        ReadTask();
        Status = Task.Status;
        OnPropertyChanged(string.Empty);
    }

    public void UpdateFromProgress(DownloadProgressDto dto)
    {
        if (!Dispatcher.UIThread.CheckAccess())
        {
            Dispatcher.UIThread.Post(() => UpdateFromProgress(dto));
            return;
        }

        // Duraklat'a basıldıktan sonra yolda kalan bildirimler satırı yeniden "iniyor" yapmasın
        if (Status != DownloadStatus.Downloading) return;

        _downloadedBytes = dto.DownloadedBytes;
        _totalBytes = dto.TotalBytes;
        _connections.Update(dto.Chunks, dto.Speed.BytesPerSecond);

        if (dto.Status == DownloadStatus.Downloading)
        {
            _lastProgressAt = Environment.TickCount64;
            CurrentSpeedBytesPerSecond = CurrentSpeedBytesPerSecond > 0
                ? CurrentSpeedBytesPerSecond + (dto.Speed.BytesPerSecond - CurrentSpeedBytesPerSecond) * 0.35
                : dto.Speed.BytesPerSecond;
            NotifyProgress();
        }
        else if (dto.Status == DownloadStatus.Completed)
        {
            IsScanning = dto.SecurityVerdict == null;
            Status = DownloadStatus.Completed;
        }
    }

    private void NotifyProgress()
    {
        OnPropertyChanged(nameof(HasProgress));
        OnPropertyChanged(nameof(AmountText));
        OnPropertyChanged(nameof(PercentText));
        OnPropertyChanged(nameof(SpeedText));
        OnPropertyChanged(nameof(EtaText));
        OnPropertyChanged(nameof(Headline));
        OnPropertyChanged(nameof(HeadlineStatus));
        OnPropertyChanged(nameof(HeadlineAmount));
        OnPropertyChanged(nameof(Segments));
        OnPropertyChanged(nameof(Lanes));
        OnPropertyChanged(nameof(Sweep));
        OnPropertyChanged(nameof(ConnectionsText));
        OnPropertyChanged(nameof(ConnectionsHint));
    }

    /// <summary>Saniyede bir çağrılır: hız örneği alır, akış kesildiyse hızı sıfırlar.</summary>
    public void Tick()
    {
        if (!IsActive) return;

        if (Environment.TickCount64 - _lastProgressAt > StallMilliseconds && CurrentSpeedBytesPerSecond > 0)
        {
            CurrentSpeedBytesPerSecond = 0;
            _connections.Stall();
            NotifyProgress();
        }

        SpeedHistory = [.. SpeedHistory.TakeLast(HistoryLength - 1), CurrentSpeedBytesPerSecond];
    }

    public Task StartDownloadAsync() =>
        _run = RunAsync(_run, (progress, token) => _startHandler.HandleAsync(new StartDownloadCommand(Id, progress), token));

    // İndirme bitene kadar süren komutlar düğmeleri kilitlemesin diye eşzamanlı çalışabilir
    [RelayCommand(AllowConcurrentExecutions = true)]
    public Task ResumeAsync() => !CanResume
        ? System.Threading.Tasks.Task.CompletedTask
        : _run = RunAsync(_run, (progress, token) => _resumeHandler.HandleAsync(new ResumeDownloadCommand(Id, progress), token));

    private async Task RunAsync(Task previous, Func<IProgress<DownloadProgressDto>, CancellationToken, Task> download)
    {
        var cancellation = new CancellationTokenSource();
        _downloadCts = cancellation;
        SpeedHistory = [];
        Status = DownloadStatus.Downloading;

        await Settled(previous);
        if (cancellation.IsCancellationRequested) return;

        Status = DownloadStatus.Downloading;
        _lastProgressAt = Environment.TickCount64;

        Exception? error = null;
        try
        {
            var progress = new Progress<DownloadProgressDto>(dto =>
            {
                if (_downloadCts == cancellation) UpdateFromProgress(dto);
            });
            await download(progress, cancellation.Token);
        }
        catch (OperationCanceledException)
        {
            // Kullanıcı duraklattı; son durum depodan okunur
        }
        catch (Exception ex)
        {
            error = ex;
        }

        // Duraklatıldıysa satırı FinishPauseAsync tazeler; ardından Devam et'e basıldıysa satır artık yeni işe ait
        if (_isRemoved || cancellation.IsCancellationRequested) return;

        IsScanning = false;
        await ReloadAsync();

        if (error != null)
        {
            _failureReason ??= error.Message;
            _failureDetail = DownloadErrorText.Format(error);
            Status = DownloadStatus.Failed;
            OnPropertyChanged(string.Empty);
        }

        AnnounceResult();
    }

    /// <summary>Önceki işin bitmesini bekler. Hatası onu başlatanın sorunudur, sıradakini durdurmaz.</summary>
    private static async Task Settled(Task previous) =>
        await previous.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing | ConfigureAwaitOptions.ContinueOnCapturedContext);

    private void AnnounceResult()
    {
        if (IsFailed)
        {
            _notificationService?.ShowNotification(Strings.DownloadFailed(FileName), StatusText, NotificationType.Error);
        }
        else if (IsCompleted && HasThreat && HasReport)
        {
            _notificationService?.ShowNotification(FileName, VerdictText, NotificationType.Warning, Strings.ViewReport, OpenSecurityReport);
        }
        else if (IsCompleted && HasThreat)
        {
            _notificationService?.ShowNotification(FileName, VerdictText, NotificationType.Warning);
        }
        else if (IsCompleted)
        {
            _notificationService?.ShowNotification(Strings.DownloadFinished(FileName), "", NotificationType.Success, Strings.OpenFile, OpenFile);
        }
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    public Task PauseAsync()
    {
        if (!IsActive && !IsQueued) return System.Threading.Tasks.Task.CompletedTask;

        _downloadCts?.Cancel();
        Status = DownloadStatus.Paused;
        return _run = FinishPauseAsync(_run);
    }

    private async Task FinishPauseAsync(Task previous)
    {
        var paused = _downloadCts;
        await Settled(previous);
        if (_isRemoved) return;

        try
        {
            await _pauseHandler.HandleAsync(new PauseDownloadCommand(Id));
        }
        catch (DomainException)
        {
            // Bu arada tamamlanmış ya da hata vermiş; aşağıda gerçek durumu okunur
        }

        // Beklerken Devam et'e basıldıysa satırın durumu artık sıradaki işe ait
        if (!_isRemoved && _downloadCts == paused && Status == DownloadStatus.Paused)
        {
            IsScanning = false;
            await ReloadAsync();
            AnnounceResult(); // Tam o sırada bitmiş ya da hata vermiş olabilir
        }
    }

    public void MarkAsPending()
    {
        if (Status is DownloadStatus.Paused or DownloadStatus.Failed)
        {
            Status = DownloadStatus.Pending;
        }
    }

    /// <summary>Bekleyen satırdaki düğme ve boşluk tuşu.</summary>
    [RelayCommand(AllowConcurrentExecutions = true)]
    public Task ContinueAsync() => NeedsNewLink ? Once(RefreshUrlCommand) : NeedsRestart ? Once(RestartCommand) : ResumeAsync();

    /// <summary>Çift basışta ikinci kez başlatmaz.</summary>
    private static Task Once(IAsyncRelayCommand command) =>
        command.IsRunning ? System.Threading.Tasks.Task.CompletedTask : command.ExecuteAsync(null);

    [RelayCommand]
    public Task RestartAsync()
    {
        if (CanPause)
        {
            _ = PauseAsync();
        }

        return _run = FinishRestartAsync(_run);
    }

    private async Task FinishRestartAsync(Task previous)
    {
        await Settled(previous);
        if (_isRemoved) return;

        var before = _downloadCts;
        try
        {
            Task = await _restartHandler.HandleAsync(new RestartDownloadCommand(Id, DefaultConnections()));
        }
        catch (Exception ex)
        {
            // Bağlantı artık çalışmıyorsa eldeki dosyaya dokunulmaz, satır eski durumunda kalır
            _notificationService?.ShowNotification(Strings.RestartFailed(FileName), DownloadErrorText.Format(ex), NotificationType.Error);
            return;
        }

        if (_isRemoved) return;
        ReadTask();
        OnPropertyChanged(string.Empty);

        // Sunucu yanıtlarken Devam et'e basıldıysa sıradaki iş zaten baştan indirecek
        if (_downloadCts == before) _ = StartDownloadAsync();
    }

    [RelayCommand]
    public async Task RefreshUrlAsync()
    {
        if (RequestRefreshUrlHandler == null || _updateUrlHandler == null)
        {
            return;
        }

        if (CanPause)
        {
            await PauseAsync();
        }

        var newUrl = await RequestRefreshUrlHandler(this);
        if (string.IsNullOrWhiteSpace(newUrl))
        {
            return;
        }

        try
        {
            // Başka bir dosyanın bağlantısı kabul edilse inen kısım çöpe giderdi
            await _updateUrlHandler.HandleAsync(new UpdateDownloadUrlCommand(Id, newUrl, ValidateWithServer: true));
            await ReloadAsync();
            _notificationService?.ShowNotification(Strings.LinkRefreshed, FileName, NotificationType.Success);
            _ = ResumeAsync();
        }
        catch (Exception ex)
        {
            _notificationService?.ShowNotification(Strings.LinkRefreshFailed, DownloadErrorText.Format(ex), NotificationType.Error);
        }
    }

    [RelayCommand]
    public Task CopyUrlAsync() => CopyAsync(Url, Strings.LinkCopied);

    [RelayCommand]
    public Task CopySha256Async() => CopyAsync(Task.Sha256Hash, Strings.Sha256Copied);

    private async Task CopyAsync(string? text, string message)
    {
        if (!string.IsNullOrEmpty(text) &&
            Avalonia.Application.Current?.ApplicationLifetime is Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime desktop &&
            desktop.MainWindow?.Clipboard is { } clipboard)
        {
            await clipboard.SetTextAsync(text);
            _notificationService?.ShowNotification(message, "", NotificationType.Information);
        }
    }

    [RelayCommand]
    public void OpenFile()
    {
        if (!File.Exists(DestinationFilePath))
        {
            _notificationService?.ShowNotification(Strings.FileNotFoundTitle, Strings.FileNotFoundBody, NotificationType.Warning);
            return;
        }

        Launch(new ProcessStartInfo { FileName = DestinationFilePath, UseShellExecute = true }, Strings.CannotOpenFile);
    }

    [RelayCommand]
    public void OpenFolder()
    {
        if (OperatingSystem.IsWindows() && File.Exists(DestinationFilePath))
        {
            // Klasörü açar ve dosyayı seçili gösterir
            Launch(new ProcessStartInfo { FileName = "explorer.exe", Arguments = $"/select,\"{DestinationFilePath}\"" }, Strings.CannotOpenFolder);
        }
        else if (Directory.Exists(Folder))
        {
            Launch(new ProcessStartInfo { FileName = Folder, UseShellExecute = true }, Strings.CannotOpenFolder);
        }
        else
        {
            _notificationService?.ShowNotification(Strings.FolderNotFound, Folder, NotificationType.Warning);
        }
    }

    [RelayCommand]
    public void OpenSecurityReport()
    {
        if (HasReport)
        {
            Launch(new ProcessStartInfo { FileName = SecurityVerdict!.ScanUrl, UseShellExecute = true }, Strings.CannotOpenReport);
        }
    }

    private void Launch(ProcessStartInfo start, string failure)
    {
        try
        {
            Process.Start(start);
        }
        catch (Exception ex)
        {
            _notificationService?.ShowNotification(failure, ex.Message, NotificationType.Error);
        }
    }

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

        // Motor durana kadar bekletmez: satır hemen kalkar, gerisi arkada tamamlanır
        if (IsActive)
        {
            _ = PauseAsync();
        }

        bool deleteFile = option == Views.DeleteDownloadOption.DeleteFileAndList;
        var deletion = deleteFile ? System.Threading.Tasks.Task.Run(DeleteFile) : System.Threading.Tasks.Task.CompletedTask;
        await System.Threading.Tasks.Task.WhenAny(deletion, System.Threading.Tasks.Task.Delay(1000));
        if (deletion.IsFaulted)
        {
            // Dosya başka bir programda açık; satır kalsın ki yeniden denenebilsin
            _notificationService?.ShowNotification(Strings.DeleteFailed(FileName), deletion.Exception.GetBaseException().Message, NotificationType.Error);
            return;
        }

        _isRemoved = true;
        _removal = deleteFile ? FinishDeletionAsync(deletion) : FinishRemovalAsync();
        Deleted?.Invoke(this, option);
        await _removal;
    }

    private void DeleteFile()
    {
        if (File.Exists(DestinationFilePath))
        {
            File.Delete(DestinationFilePath);
        }
    }

    private async Task FinishDeletionAsync(Task deletion)
    {
        // Önce kayıt: Akıncı şimdi kapansa bile silinen indirme geri gelmesin
        await _repository.DeleteAsync(Id);

        try
        {
            await deletion;
            await Settled(_run);

            // Motor durmadan önce dosyayı yeniden oluşturmuş olabilir. Bu arada aynı adla eklenen indirmenin dosyasına dokunma
            var others = await _repository.GetAllAsync();
            if (!others.Any(t => string.Equals(t.DestinationFilePath, DestinationFilePath, StringComparison.OrdinalIgnoreCase)))
            {
                await System.Threading.Tasks.Task.Run(DeleteFile);
            }
        }
        catch (Exception ex)
        {
            _notificationService?.ShowNotification(Strings.DeleteFailed(FileName), ex.Message, NotificationType.Error);
        }
    }

    private async Task FinishRemovalAsync()
    {
        await Settled(_run); // Motor inen miktarı yazsın ki geri alınca kaldığı yerden sürsün
        Task = await _repository.GetByIdAsync(Id) ?? Task;
        await _repository.DeleteAsync(Id);
    }

    /// <summary>Listeden kaldırmayı geri alır.</summary>
    public async Task RestoreAsync()
    {
        await _removal;
        await _repository.AddAsync(Task);
        _isRemoved = false;
        ReadTask();
        Status = Task.Status;
        OnPropertyChanged(string.Empty);
    }
}
