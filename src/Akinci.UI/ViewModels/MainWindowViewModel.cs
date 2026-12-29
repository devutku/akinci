using System.Collections.ObjectModel;
using Akinci.Application.Ports;
using Akinci.Application.UseCases.CreateDownload;
using Akinci.Application.UseCases.PauseDownload;
using Akinci.Application.UseCases.RecoverInterruptedDownloads;
using Akinci.Application.UseCases.RestartDownload;
using Akinci.Application.UseCases.ResumeDownload;
using Akinci.Application.UseCases.StartDownload;
using Akinci.Application.UseCases.UpdateDownloadUrl;
using Akinci.Domain.Entities;
using Akinci.Domain.Enums;
using Akinci.Domain.ValueObjects;
using Akinci.UI.Localization;
using Akinci.UI.Services;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Akinci.UI.ViewModels;

public partial class MainWindowViewModel : ObservableObject
{
    /// <summary>DownloadSchedulerService'in kapatmadan önce tanıdığı süre.</summary>
    public const int ShutdownCountdownSeconds = 60;

    private readonly CreateDownloadCommandHandler _createHandler;
    private readonly StartDownloadCommandHandler _startHandler;
    private readonly PauseDownloadCommandHandler _pauseHandler;
    private readonly ResumeDownloadCommandHandler _resumeHandler;
    private readonly RestartDownloadCommandHandler _restartHandler;
    private readonly RecoverInterruptedDownloadsCommandHandler _recoverHandler;
    private readonly UpdateDownloadUrlCommandHandler? _updateUrlHandler;
    private readonly IDownloadRepository _repository;
    private readonly SettingsService _settingsService;
    private readonly INotificationService? _notificationService;
    private readonly ISystemActionService? _systemAction;
    private readonly INetworkConnectivityService? _networkService;
    private bool _initialized;
    private bool _queueSuspended;

    /// <summary>Bütün indirmeler, en yenisi başta.</summary>
    public ObservableCollection<DownloadItemViewModel> AllDownloads { get; } = new();

    // Ekrandaki üç bölüm; arama ve tür süzgeci uygulanmış halleri
    public ObservableCollection<DownloadItemViewModel> Active { get; } = new();
    public ObservableCollection<DownloadItemViewModel> Waiting { get; } = new();
    public ObservableCollection<DownloadItemViewModel> Done { get; } = new();

    public IReadOnlyList<FileTypeViewModel> FileTypes { get; } =
        Enum.GetValues<FileCategory>().Select(c => new FileTypeViewModel(c)).ToList();

    public BottomBarViewModel BottomBar { get; }

    public Func<DownloadItemViewModel, Task<Views.DeleteDownloadOption>>? ConfirmDeleteHandler { get; set; }
    public Func<DownloadItemViewModel, Task<string?>>? RequestRefreshUrlHandler { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelection))]
    private DownloadItemViewModel? _selected;

    public bool HasSelection => Selected != null;

    [ObservableProperty]
    private string _searchQuery = "";

    [ObservableProperty]
    private bool _hasPendingShutdown;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShutdownText))]
    private int _shutdownSeconds;

    public string ShutdownText => Strings.ShutdownCountdown(ShutdownSeconds);

    [ObservableProperty]
    private string _totalSpeedText = "";

    /// <summary>"Hepsi 20 dk 51 sn sonra biter"; hesaplanamıyorsa boş.</summary>
    [ObservableProperty]
    private string _allDoneText = "";

    [ObservableProperty]
    private int _activeCount;

    [ObservableProperty]
    private int _totalCount;

    public bool HasActive => Active.Count > 0;
    public bool HasWaiting => Waiting.Count > 0;
    public bool HasDone => Done.Count > 0;
    public bool CanStartAll => Waiting.Any(d => d.IsPaused);
    public bool IsEmpty => _initialized && AllDownloads.Count == 0;
    public bool HasDownloads => AllDownloads.Count > 0;
    public bool HasNoMatch => HasDownloads && !HasActive && !HasWaiting && !HasDone;
    public string NoMatchText => string.IsNullOrWhiteSpace(SearchQuery)
        ? Strings.NoneOfThisType
        : Strings.NoMatch(SearchQuery.Trim());

    /// <summary>Ekrandaki sırayla görünen satırlar; ok tuşları bunu izler.</summary>
    public IEnumerable<DownloadItemViewModel> VisibleItems => Active.Concat(Waiting).Concat(Done);

    public MainWindowViewModel(
        CreateDownloadCommandHandler createHandler,
        StartDownloadCommandHandler startHandler,
        PauseDownloadCommandHandler pauseHandler,
        ResumeDownloadCommandHandler resumeHandler,
        RestartDownloadCommandHandler restartHandler,
        IDownloadRepository repository,
        SettingsService settingsService,
        RecoverInterruptedDownloadsCommandHandler recoverHandler,
        INotificationService? notificationService = null,
        ISystemActionService? systemAction = null,
        UpdateDownloadUrlCommandHandler? updateUrlHandler = null,
        INetworkConnectivityService? networkService = null,
        IBandwidthThrottler? throttler = null)
    {
        _createHandler = createHandler;
        _startHandler = startHandler;
        _pauseHandler = pauseHandler;
        _resumeHandler = resumeHandler;
        _restartHandler = restartHandler;
        _recoverHandler = recoverHandler;
        _repository = repository;
        _settingsService = settingsService;
        _notificationService = notificationService;
        _systemAction = systemAction;
        _updateUrlHandler = updateUrlHandler;
        _networkService = networkService;
        BottomBar = new BottomBarViewModel(settingsService, throttler);

        if (_systemAction != null)
        {
            _systemAction.ShutdownStateChanged += (pending) =>
            {
                Dispatcher.UIThread.Post(() => HasPendingShutdown = pending);
            };
        }

        if (_networkService != null)
        {
            _networkService.ConnectivityChanged += OnNetworkConnectivityChanged;
        }

        // Hız örnekleri, toplamlar ve kapatma geri sayımı (1 sn)
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        timer.Tick += (s, e) => OnSecondPassed();
        timer.Start();
    }

    private void OnSecondPassed()
    {
        foreach (var item in AllDownloads) item.Tick();
        UpdateAggregateStatistics();
        if (HasPendingShutdown && ShutdownSeconds > 0) ShutdownSeconds--;
    }

    partial void OnHasPendingShutdownChanged(bool value)
    {
        if (value) ShutdownSeconds = ShutdownCountdownSeconds;
    }

    private void OnNetworkConnectivityChanged(bool isAvailable)
    {
        if (!isAvailable || !_settingsService.Current.AutoResumeOnReconnect)
        {
            return;
        }

        Dispatcher.UIThread.Post(() =>
        {
            var reconnectable = AllDownloads
                .Where(d => d.Status == DownloadStatus.Failed || d.Status == DownloadStatus.Pending)
                .ToList();

            if (reconnectable.Count > 0)
            {
                _notificationService?.ShowNotification(
                    Strings.InternetBack,
                    "",
                    NotificationType.Information);

                foreach (var item in reconnectable)
                {
                    if (item.Status == DownloadStatus.Failed)
                    {
                        item.MarkAsPending();
                    }
                }

                ProcessQueue();
            }
        });
    }

    [RelayCommand]
    public void CancelShutdown()
    {
        _systemAction?.CancelPendingShutdown();
        HasPendingShutdown = false;
        _notificationService?.ShowNotification(Strings.ShutdownCanceled, "", NotificationType.Information);
    }

    public async Task InitializeAsync()
    {
        // Pencere tepsiden geri açıldığında çalışan indirmelerin satırları yeniden kurulmasın
        if (_initialized) return;

        // Akıncı indirme sürerken kapandıysa kayıtta hâlâ "iniyor" yazar; bunlar duraklatılmış görünsün
        await _recoverHandler.HandleAsync();

        var tasks = await _repository.GetAllAsync();
        Dispatcher.UIThread.Post(() =>
        {
            AllDownloads.Clear();
            foreach (var task in tasks)
            {
                AllDownloads.Add(CreateItemViewModel(task));
            }

            _initialized = true;
            Refresh();
            ProcessQueue();
        });
    }

    private DownloadItemViewModel CreateItemViewModel(DownloadTask task)
    {
        var itemVm = new DownloadItemViewModel(
            task,
            _startHandler,
            _pauseHandler,
            _resumeHandler,
            _repository,
            _restartHandler,
            _notificationService,
            _updateUrlHandler);

        itemVm.Deleted += OnItemDeleted;
        itemVm.StateChanged += OnItemStateChanged;
        itemVm.ConfirmDeleteHandler = ConfirmDeleteHandler;
        itemVm.RequestRefreshUrlHandler = RequestRefreshUrlHandler;
        itemVm.DefaultConnections = () => _settingsService.Current.DefaultConnections;
        return itemVm;
    }

    private void OnItemStateChanged(DownloadItemViewModel item)
    {
        Dispatcher.UIThread.Post(() =>
        {
            Refresh();
            ProcessQueue();
        });
    }

    private void OnItemDeleted(DownloadItemViewModel item, Views.DeleteDownloadOption option)
    {
        int index = AllDownloads.IndexOf(item);
        AllDownloads.Remove(item);
        if (Selected == item) Selected = null;
        Refresh();
        ProcessQueue();

        if (option == Views.DeleteDownloadOption.DeleteFileAndList)
        {
            _notificationService?.ShowNotification(Strings.FileDeleted, item.FileName, NotificationType.Information);
        }
        else
        {
            _notificationService?.ShowNotification(Strings.RemovedFromList, item.FileName, NotificationType.Information,
                Strings.Undo, async () => await UndoRemoveAsync(item, index));
        }
    }

    private async Task UndoRemoveAsync(DownloadItemViewModel item, int index)
    {
        await item.RestoreAsync();
        AllDownloads.Insert(Math.Clamp(index, 0, AllDownloads.Count), item);
        Refresh();
        ProcessQueue();
    }

    public async Task<DownloadItemViewModel> AddDownloadAsync(
        string url,
        string destinationDir,
        int connections,
        string? customName,
        DownloadCredentials? credentials)
    {
        var command = new CreateDownloadCommand(url, destinationDir, connections, customName, credentials);
        var task = await _createHandler.HandleAsync(command);

        // Tarayıcı eklentisinden gelen istekler arka plan iş parçacığındadır
        return await Dispatcher.UIThread.InvokeAsync(() =>
        {
            var itemVm = CreateItemViewModel(task);
            AllDownloads.Insert(0, itemVm);
            Refresh();
            ProcessQueue();
            return itemVm;
        });
    }

    /// <summary>Sıradakiler, ilk eklenen önce.</summary>
    private IEnumerable<DownloadItemViewModel> Queue => AllDownloads.Where(d => d.Status == DownloadStatus.Pending).Reverse();

    /// <summary>
    /// Akıncı kapanırken inenleri duraklatır. Sıradakiler sırada kalır ve bir sonraki açılışta başlar.
    /// </summary>
    public Task PauseForShutdownAsync()
    {
        _queueSuspended = true;
        return Task.WhenAll(AllDownloads.Where(d => d.IsActive).ToList().Select(d => d.PauseAsync()));
    }

    public void ProcessQueue()
    {
        if (_queueSuspended) return;

        int maxConcurrent = _settingsService.Current.MaxConcurrentDownloads;
        int availableSlots = maxConcurrent <= 0
            ? int.MaxValue
            : maxConcurrent - AllDownloads.Count(d => d.Status == DownloadStatus.Downloading);

        if (availableSlots > 0)
        {
            foreach (var item in Queue.Take(availableSlots).ToList())
            {
                _ = item.StartDownloadAsync();
            }
        }
    }

    partial void OnSearchQueryChanged(string value) => Refresh();

    partial void OnSelectedChanged(DownloadItemViewModel? oldValue, DownloadItemViewModel? newValue)
    {
        if (oldValue != null) oldValue.IsSelected = false;
        if (newValue != null) newValue.IsSelected = true;
    }

    [RelayCommand]
    private void SelectFileType(FileTypeViewModel type)
    {
        foreach (var other in FileTypes) other.IsSelected = other == type;
        Refresh();
    }

    [RelayCommand]
    private void ShowAll()
    {
        SearchQuery = "";
        SelectFileType(FileTypes[0]);
    }

    /// <summary>Satırları bölümlere dağıtır, tür sayılarını ve toplamları yeniler.</summary>
    public void Refresh()
    {
        var query = DisplayFormat.SearchKey(SearchQuery.Trim());
        var found = AllDownloads
            .Where(d => query.Length == 0 || DisplayFormat.SearchKey($"{d.FileName} {d.Host}").Contains(query))
            .ToList();

        foreach (var type in FileTypes)
        {
            bool all = type.Category == FileCategory.All;
            type.IsPresent = all || AllDownloads.Any(d => d.Category == type.Category);
            type.Count = all ? found.Count : found.Count(d => d.Category == type.Category);
        }

        // Seçili türün son dosyası silindiyse boş ekranda kalma
        if (FileTypes.FirstOrDefault(t => t.IsSelected) is not { IsPresent: true } selected)
        {
            selected = FileTypes[0];
            foreach (var type in FileTypes) type.IsSelected = type == selected;
        }

        var visible = found.Where(d => selected.Category == FileCategory.All || d.Category == selected.Category).ToList();

        int position = 0;
        foreach (var item in Queue.ToList()) item.QueuePosition = ++position;
        foreach (var item in AllDownloads.Where(d => !d.IsQueued)) item.QueuePosition = 0;

        Sync(Active, visible.Where(d => d.IsActive));
        Sync(Waiting, visible.Where(d => d.IsFailed)
            .Concat(visible.Where(d => d.IsQueued).OrderBy(d => d.QueuePosition))
            .Concat(visible.Where(d => d.IsPaused)));
        Sync(Done, visible.Where(d => d.IsCompleted).OrderByDescending(d => d.Task.CompletedAt ?? DateTime.MinValue));

        OnPropertyChanged(nameof(HasActive));
        OnPropertyChanged(nameof(HasWaiting));
        OnPropertyChanged(nameof(HasDone));
        OnPropertyChanged(nameof(CanStartAll));
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(HasDownloads));
        OnPropertyChanged(nameof(HasNoMatch));
        OnPropertyChanged(nameof(NoMatchText));
        UpdateAggregateStatistics();
    }

    /// <summary>Yalnızca değişen satırlara dokunur; odak ve kaydırma yeri korunur.</summary>
    private static void Sync(ObservableCollection<DownloadItemViewModel> target, IEnumerable<DownloadItemViewModel> source)
    {
        var wanted = source.ToList();
        for (int i = target.Count - 1; i >= 0; i--)
        {
            if (!wanted.Contains(target[i])) target.RemoveAt(i);
        }

        for (int i = 0; i < wanted.Count; i++)
        {
            int current = target.IndexOf(wanted[i]);
            if (current < 0) target.Insert(i, wanted[i]);
            else if (current != i) target.Move(current, i);
        }
    }

    private void UpdateAggregateStatistics()
    {
        TotalCount = AllDownloads.Count;

        var active = AllDownloads.Where(d => d.Status == DownloadStatus.Downloading).ToList();
        ActiveCount = active.Count;
        TotalSpeedText = DisplayFormat.Rate(active.Sum(d => d.CurrentSpeedBytesPerSecond));

        var remaining = active.Select(d => d.RemainingSeconds).ToList();
        var text = remaining.Count > 0 && remaining.All(r => r.HasValue)
            ? DisplayFormat.Duration(remaining.Max()!.Value)
            : "";
        AllDoneText = text.Length > 0 ? Strings.AllDoneIn(text) : "";
    }

    [RelayCommand]
    public async Task PauseAllAsync()
    {
        // Önce sıradakiler: yoksa boşalan yere sıradaki indirme başlar
        foreach (var item in AllDownloads.Where(d => d.IsQueued).ToList())
        {
            await item.PauseAsync();
        }

        await Task.WhenAll(AllDownloads.Where(d => d.CanPause).ToList().Select(d => d.PauseAsync()));
    }

    [RelayCommand]
    public async Task ResumeAllAsync()
    {
        var pausedItems = AllDownloads.Where(d => d.CanResume).ToList();
        foreach (var item in pausedItems)
        {
            item.MarkAsPending();
        }
        ProcessQueue();
        await Task.CompletedTask;
    }
}
