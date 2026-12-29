using Akinci.Application.Ports;
using Akinci.Application.UseCases.CreateDownload;
using Akinci.Application.UseCases.PauseDownload;
using Akinci.Application.UseCases.RecoverInterruptedDownloads;
using Akinci.Application.UseCases.RestartDownload;
using Akinci.Application.UseCases.ResumeDownload;
using Akinci.Application.UseCases.ScanSecurity;
using Akinci.Application.UseCases.StartDownload;
using Akinci.Application.UseCases.UpdateDownloadUrl;
using Akinci.Infrastructure.Adapters;
using Akinci.Infrastructure.Persistence;
using Akinci.Infrastructure.Resilience;
using Akinci.Infrastructure.Power;
using Akinci.Infrastructure.Security;
using Akinci.Infrastructure.Storage;
using Akinci.Infrastructure.SystemActions;
using Akinci.UI.Localization;
using Akinci.UI.Services;
using Akinci.UI.ViewModels;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using Microsoft.Extensions.DependencyInjection;

namespace Akinci.UI;

public partial class App : Avalonia.Application
{
    public IServiceProvider? Services { get; private set; }

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        // Dependency Injection Konteynerini Kur
        var serviceCollection = new ServiceCollection();
        ConfigureServices(serviceCollection);
        Services = serviceCollection.BuildServiceProvider();

        // Arayüz dili, herhangi bir pencere veya metin oluşturulmadan önce seçilmeli
        Loc.Initialize(Services.GetRequiredService<SettingsService>().Current.Language);

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var mainWindowVm = Services.GetRequiredService<MainWindowViewModel>();
            var settingsService = Services.GetRequiredService<SettingsService>();
            var notificationService = Services.GetRequiredService<DesktopNotificationService>();
            var ipcServer = Services.GetRequiredService<IpcServerService>();

            BottomBarViewModel.ApplyTheme(settingsService.Current);
            var mainWindow = new MainWindow(mainWindowVm, settingsService, notificationService);
            desktop.MainWindow = mainWindow;

            _desktop = desktop;
            _mainWindow = mainWindow;
            _mainWindowVm = mainWindowVm;

            // Kurulum programı / ikinci örnek tarafından gönderilen yerel kontrol komutları
            ipcServer.ShutdownRequested = () => Dispatcher.UIThread.InvokeAsync(RequestGracefulShutdownAsync);
            ipcServer.ActivateRequested = () => Dispatcher.UIThread.Post(ShowMainWindow);

            // Arka plan IPC HTTP sunucusunu başlat (Tarayıcı eklentisi ve NativeHost dinleyici)
            ipcServer.Start();
            desktop.Exit += async (_, _) => await ipcServer.DisposeAsync();

            // Akıllı Zamanlayıcı ve Güç Yönetim Servisini Başlat
            var schedulerService = Services.GetRequiredService<DownloadSchedulerService>();
            schedulerService.Start();
            desktop.Exit += (_, _) => schedulerService.Dispose();

            // Sistem Tepsisi (TrayIcon) Yapılandırması
            SetupTrayIcon(mainWindow, mainWindowVm);
        }

        base.OnFrameworkInitializationCompleted();
    }

    private IClassicDesktopStyleApplicationLifetime? _desktop;
    private MainWindow? _mainWindow;
    private MainWindowViewModel? _mainWindowVm;
    private bool _shutdownInProgress;

    /// <summary>
    /// Devam eden indirmeleri duraklatıp kaydeder ve uygulamayı tamamen kapatır (tepsiye küçülmez).
    /// Tepsideki çıkış, "hepsi bitince Akıncı'yı kapat" ve kurulum programının "shutdown" komutu bu yolu kullanır.
    /// </summary>
    public async Task RequestGracefulShutdownAsync()
    {
        if (_shutdownInProgress || _desktop == null || _mainWindow == null || _mainWindowVm == null)
        {
            return;
        }

        _shutdownInProgress = true;

        // Motor son parça ofsetlerini yazana kadar bekle, takılan bir bağlantı için en fazla 5 sn
        await Task.WhenAny(_mainWindowVm.PauseForShutdownAsync(), Task.Delay(TimeSpan.FromSeconds(5)));

        _mainWindow.AllowClose = true;
        _desktop.Shutdown();
    }

    private void ShowMainWindow()
    {
        if (_mainWindow == null)
        {
            return;
        }

        _mainWindow.Show();
        _mainWindow.WindowState = WindowState.Normal;
        _mainWindow.Activate();
    }

    private void SetupTrayIcon(MainWindow mainWindow, MainWindowViewModel mainWindowVm)
    {
        var trayIcon = new TrayIcon
        {
            ToolTipText = "Akıncı",
            Icon = mainWindow.Icon,
            IsVisible = true
        };

        var menu = new NativeMenu();

        var showItem = new NativeMenuItem(Strings.TrayShow);
        showItem.Click += (_, _) => ShowMainWindow();
        menu.Add(showItem);

        menu.Add(new NativeMenuItemSeparator());

        var resumeAllItem = new NativeMenuItem(Strings.ResumeAll);
        resumeAllItem.Click += async (_, _) => await mainWindowVm.ResumeAllAsync();
        menu.Add(resumeAllItem);

        var pauseAllItem = new NativeMenuItem(Strings.PauseAll);
        pauseAllItem.Click += async (_, _) => await mainWindowVm.PauseAllAsync();
        menu.Add(pauseAllItem);

        menu.Add(new NativeMenuItemSeparator());

        var exitItem = new NativeMenuItem(Strings.TrayExit);
        exitItem.Click += async (_, _) => await RequestGracefulShutdownAsync();
        menu.Add(exitItem);

        trayIcon.Menu = menu;
        trayIcon.Clicked += (_, _) => ShowMainWindow();

        var icons = new TrayIcons { trayIcon };
        TrayIcon.SetIcons(this, icons);
    }

    /// <param name="dataDirectory">Ayarların ve veritabanının klasörü. Verilmezse kullanıcı klasöründeki .akinci.</param>
    internal static void ConfigureServices(IServiceCollection services, string? dataDirectory = null)
    {
        dataDirectory ??= Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".akinci");

        // 1. Ayar Servisi
        services.AddSingleton(new SettingsService(dataDirectory));

        // 2. Altyapı Katmanı (Infrastructure)
        services.AddSingleton<IFileStorageService, RandomAccessFileStorageService>();

        services.AddSingleton<IDownloadRepository>(_ => new SqliteDownloadRepository(Path.Combine(dataDirectory, "downloads.db")));

        services.AddSingleton<IHttpMetadataService, ProtocolMetadataService>();
        services.AddSingleton<IChunkDownloader, ProtocolChunkDownloader>();
        services.AddSingleton<IFileHashCalculator, StreamingFileHashCalculator>();

        services.AddSingleton<IFileSecurityScanner>(sp =>
        {
            var settings = sp.GetRequiredService<SettingsService>();
            return new VirusTotalSecurityScanner(apiKey: settings.Current.VirusTotalApiKey);
        });

        services.AddSingleton<IBandwidthThrottler>(sp =>
        {
            var settings = sp.GetRequiredService<SettingsService>();
            return new TokenBucketThrottler(settings.Current.SpeedLimitBytesPerSecond);
        });

        // 3. Kullanım Senaryoları (Application Use Cases)
        services.AddTransient<CreateDownloadCommandHandler>();
        services.AddTransient<StartDownloadCommandHandler>(sp => new StartDownloadCommandHandler(
            sp.GetRequiredService<IDownloadRepository>(),
            sp.GetRequiredService<IChunkDownloader>(),
            sp.GetRequiredService<IFileStorageService>(),
            sp.GetRequiredService<IFileHashCalculator>(),
            sp.GetRequiredService<IFileSecurityScanner>(),
            sp.GetRequiredService<IBandwidthThrottler>(),
            sp.GetRequiredService<IHttpMetadataService>()));
        services.AddTransient<PauseDownloadCommandHandler>();
        services.AddTransient<RestartDownloadCommandHandler>();
        services.AddTransient<ResumeDownloadCommandHandler>(sp => new ResumeDownloadCommandHandler(
            sp.GetRequiredService<IDownloadRepository>(),
            sp.GetRequiredService<IChunkDownloader>(),
            sp.GetRequiredService<IFileStorageService>(),
            sp.GetRequiredService<IFileHashCalculator>(),
            sp.GetRequiredService<IFileSecurityScanner>(),
            sp.GetRequiredService<IBandwidthThrottler>(),
            sp.GetRequiredService<IHttpMetadataService>()));
        services.AddTransient<ScanFileSecurityCommandHandler>();
        services.AddTransient<RecoverInterruptedDownloadsCommandHandler>();
        services.AddTransient<UpdateDownloadUrlCommandHandler>();

        services.AddSingleton<IPowerManagementService, WindowsPowerManagementService>();
        services.AddSingleton<INetworkConnectivityService, NetworkConnectivityService>();
        services.AddSingleton<ISystemActionService>(_ => new SystemActionService(() =>
            Dispatcher.UIThread.Post(async () => await ((App)Current!).RequestGracefulShutdownAsync())));
        services.AddSingleton<DownloadSchedulerService>();

        // 4. UI ve Bildirim Servisleri & ViewModels
        services.AddSingleton<DesktopNotificationService>();
        services.AddSingleton<INotificationService>(sp => sp.GetRequiredService<DesktopNotificationService>());
        services.AddSingleton<MainWindowViewModel>();
        services.AddSingleton<IpcServerService>();
    }
}