using Akinci.Application.Ports;
using Akinci.Application.UseCases.CreateDownload;
using Akinci.Application.UseCases.PauseDownload;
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
using Akinci.UI.Services;
using Akinci.UI.ViewModels;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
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

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var mainWindowVm = Services.GetRequiredService<MainWindowViewModel>();
            var settingsService = Services.GetRequiredService<SettingsService>();
            var notificationService = Services.GetRequiredService<DesktopNotificationService>();
            var ipcServer = Services.GetRequiredService<IpcServerService>();

            BottomBarViewModel.ApplyTheme(settingsService.Current);
            var mainWindow = new MainWindow(mainWindowVm, settingsService, notificationService);
            desktop.MainWindow = mainWindow;

            // Arka plan IPC HTTP sunucusunu başlat (Tarayıcı eklentisi ve NativeHost dinleyici)
            ipcServer.Start();
            desktop.Exit += async (_, _) => await ipcServer.DisposeAsync();

            // Akıllı Zamanlayıcı ve Güç Yönetim Servisini Başlat
            var schedulerService = Services.GetRequiredService<DownloadSchedulerService>();
            schedulerService.Start();
            desktop.Exit += (_, _) => schedulerService.Dispose();

            // Sistem Tepsisi (TrayIcon) Yapılandırması
            SetupTrayIcon(desktop, mainWindow, mainWindowVm);
        }

        base.OnFrameworkInitializationCompleted();
    }

    private void SetupTrayIcon(
        IClassicDesktopStyleApplicationLifetime desktop,
        MainWindow mainWindow,
        MainWindowViewModel mainWindowVm)
    {
        var trayIcon = new TrayIcon
        {
            ToolTipText = "Akıncı",
            Icon = mainWindow.Icon,
            IsVisible = true
        };

        var menu = new NativeMenu();

        var showItem = new NativeMenuItem("Göster");
        showItem.Click += (_, _) =>
        {
            mainWindow.Show();
            mainWindow.WindowState = WindowState.Normal;
            mainWindow.Activate();
        };
        menu.Add(showItem);

        menu.Add(new NativeMenuItemSeparator());

        var resumeAllItem = new NativeMenuItem("Tümünü başlat");
        resumeAllItem.Click += async (_, _) => await mainWindowVm.ResumeAllAsync();
        menu.Add(resumeAllItem);

        var pauseAllItem = new NativeMenuItem("Tümünü duraklat");
        pauseAllItem.Click += async (_, _) => await mainWindowVm.PauseAllAsync();
        menu.Add(pauseAllItem);

        menu.Add(new NativeMenuItemSeparator());

        var exitItem = new NativeMenuItem("Akıncı'yı kapat");
        exitItem.Click += (_, _) =>
        {
            mainWindow.AllowClose = true;
            desktop.Shutdown();
        };
        menu.Add(exitItem);

        trayIcon.Menu = menu;
        trayIcon.Clicked += (_, _) =>
        {
            mainWindow.Show();
            mainWindow.WindowState = WindowState.Normal;
            mainWindow.Activate();
        };

        var icons = new TrayIcons { trayIcon };
        TrayIcon.SetIcons(this, icons);
    }

    private static void ConfigureServices(IServiceCollection services)
    {
        // 1. Ayar Servisi
        var settingsService = new SettingsService();
        services.AddSingleton(settingsService);

        // 2. Altyapı Katmanı (Infrastructure)
        services.AddSingleton<IFileStorageService, RandomAccessFileStorageService>();

        var dbPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            ".akinci",
            "downloads.db");
        services.AddSingleton<IDownloadRepository>(_ => new SqliteDownloadRepository(dbPath));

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
            sp.GetRequiredService<IBandwidthThrottler>()));
        services.AddTransient<PauseDownloadCommandHandler>();
        services.AddTransient<ResumeDownloadCommandHandler>(sp => new ResumeDownloadCommandHandler(
            sp.GetRequiredService<IDownloadRepository>(),
            sp.GetRequiredService<IChunkDownloader>(),
            sp.GetRequiredService<IFileStorageService>(),
            sp.GetRequiredService<IFileHashCalculator>(),
            sp.GetRequiredService<IFileSecurityScanner>(),
            sp.GetRequiredService<IBandwidthThrottler>()));
        services.AddTransient<ScanFileSecurityCommandHandler>();
        services.AddTransient<UpdateDownloadUrlCommandHandler>();

        services.AddSingleton<IPowerManagementService, WindowsPowerManagementService>();
        services.AddSingleton<INetworkConnectivityService, NetworkConnectivityService>();
        services.AddSingleton<ISystemActionService>(sp => new SystemActionService(() =>
        {
            Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            {
                if (Avalonia.Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
                {
                    if (desktop.MainWindow is MainWindow mw)
                    {
                        mw.AllowClose = true;
                    }
                    desktop.Shutdown();
                }
                else
                {
                    Environment.Exit(0);
                }
            });
        }));
        services.AddSingleton<DownloadSchedulerService>();

        // 4. UI ve Bildirim Servisleri & ViewModels
        services.AddSingleton<DesktopNotificationService>();
        services.AddSingleton<INotificationService>(sp => sp.GetRequiredService<DesktopNotificationService>());
        services.AddSingleton<MainWindowViewModel>(sp => new MainWindowViewModel(
            sp.GetRequiredService<CreateDownloadCommandHandler>(),
            sp.GetRequiredService<StartDownloadCommandHandler>(),
            sp.GetRequiredService<PauseDownloadCommandHandler>(),
            sp.GetRequiredService<ResumeDownloadCommandHandler>(),
            sp.GetRequiredService<IDownloadRepository>(),
            sp.GetRequiredService<SettingsService>(),
            sp.GetRequiredService<INotificationService>(),
            sp.GetRequiredService<IFileStorageService>(),
            sp.GetRequiredService<ISystemActionService>(),
            sp.GetRequiredService<UpdateDownloadUrlCommandHandler>(),
            sp.GetRequiredService<INetworkConnectivityService>(),
            sp.GetRequiredService<IBandwidthThrottler>()));
        services.AddSingleton<IpcServerService>();
    }
}