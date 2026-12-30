using Akinci.Domain.ValueObjects;
using Akinci.UI.Localization;
using Akinci.UI.Services;
using Akinci.UI.ViewModels;
using Akinci.UI.Views;
using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;

namespace Akinci.UI;

public partial class MainWindow : Window
{
    /// <summary>Bundan dar pencerede ayrıntı paneli listeyi sıkıştırmak yerine üstüne açılır.</summary>
    private const double NarrowWidth = 980;

    private readonly SettingsService? _settingsService;
    private readonly DesktopNotificationService? _notificationService;
    private ClipboardMonitorService? _clipboardMonitor;
    private readonly TrayMemoryTrimmer? _memoryTrimmer;

    public bool AllowClose { get; set; } = false;

    public MainWindow()
    {
        InitializeComponent();
    }

    public MainWindow(
        MainWindowViewModel viewModel,
        SettingsService settingsService,
        DesktopNotificationService notificationService) : this()
    {
        DataContext = viewModel;
        _settingsService = settingsService;
        _notificationService = notificationService;
        _memoryTrimmer = new TrayMemoryTrimmer(this);

        if (_settingsService != null)
        {
            _clipboardMonitor = new ClipboardMonitorService(_settingsService);
            _clipboardMonitor.UrlDetected += async (url) =>
            {
                // Tarayıcı eklentisi etkinken veya kullanıcı başka bir uygulamada çalışırken
                // link kopyalandığında ekranı zorla ele geçirip indirme penceresi açmamak için:
                // Yalnızca Akıncı masaüstü penceresi zaten aktif/odaktaysa ve simge durumunda değilse sor.
                if (IsActive && WindowState != WindowState.Minimized)
                {
                    await PromptAddDownloadAsync(url);
                }
            };
        }

        viewModel.ConfirmDeleteHandler = async (item) =>
        {
            var dialog = new DeleteDownloadDialog(item.FileName, item.DownloadedText);
            return await dialog.ShowDialog<DeleteDownloadOption>(this);
        };

        viewModel.RequestRefreshUrlHandler = async (item) =>
        {
            var dialog = new RefreshUrlDialog(item.FileName, item.Url, item.DownloadedText);
            return await dialog.ShowDialog<string?>(this);
        };

        Loaded += async (s, e) =>
        {
            _notificationService.AttachWindow(this);
            _clipboardMonitor?.Start(this);
            await viewModel.InitializeAsync();
            CheckAndPromptExtensionInstallation();
        };

        Closed += (s, e) =>
        {
            _clipboardMonitor?.Dispose();
            _memoryTrimmer.Dispose();
        };

        Details.CloseRequested += (_, _) => viewModel.Selected = null;

        KeyDown += async (s, e) =>
        {
            if (e.KeyModifiers == Avalonia.Input.KeyModifiers.Control && e.Key == Avalonia.Input.Key.V)
            {
                await PromptAddDownloadAsync(await ReadCopiedLinksAsync());
            }
            else if (e.KeyModifiers == Avalonia.Input.KeyModifiers.Control && e.Key == Avalonia.Input.Key.F)
            {
                SearchInputBox.Focus();
                SearchInputBox.SelectAll();
            }
            else if (e.Key == Avalonia.Input.Key.Escape)
            {
                if (SearchInputBox.IsFocused && viewModel.SearchQuery.Length > 0) viewModel.SearchQuery = "";
                else viewModel.Selected = null;
            }
        };
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);

        bool narrow = e.NewSize.Width < NarrowWidth;
        Grid.SetColumnSpan(List, narrow ? 2 : 1);
        Details.Classes.Set("over", narrow);
    }

    /// <summary>Panodaki metin indirilebilir bağlantı içeriyorsa döner.</summary>
    private async Task<string?> ReadCopiedLinksAsync()
    {
        try
        {
            var text = Clipboard == null ? null : await Clipboard.TryGetTextAsync();
            return new AddDownloadDialogViewModel("") { Url = text?.Trim() ?? "" }.DetectedUrlCount > 0 ? text!.Trim() : null;
        }
        catch
        {
            return null; // Pano başka bir programda açık olabilir
        }
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        if (!AllowClose)
        {
            e.Cancel = true;
            Hide();
            _notificationService?.ShowNotification(
                Strings.RunningInBackgroundTitle,
                Strings.RunningInBackgroundBody,
                Application.Ports.NotificationType.Information);
            return;
        }

        base.OnClosing(e);
    }

    private async void OnAddDownloadClick(object? sender, RoutedEventArgs e)
    {
        await PromptAddDownloadAsync();
    }

    public async Task PromptAddDownloadAsync(string? initialUrl = null)
    {
        if (DataContext is MainWindowViewModel vm && _settingsService != null)
        {
            var settings = _settingsService.Current;
            var dialogVm = new AddDownloadDialogViewModel(
                settings.DefaultDownloadDirectory,
                settings.DefaultConnections);

            if (!string.IsNullOrWhiteSpace(initialUrl))
            {
                dialogVm.Url = initialUrl;
            }

            var dialog = new AddDownloadDialog
            {
                DataContext = dialogVm
            };

            var result = await dialog.ShowDialog<bool>(this);
            var validUrls = dialogVm.GetValidUrls();

            if (result && validUrls.Count > 0)
            {
                var creds = dialogVm.BuildCredentials();
                foreach (var url in validUrls)
                {
                    // Tek link ise özel dosya adı geçerli; çoklu link ise her biri kendi adını otomatik alır
                    string? customName = validUrls.Count == 1 ? dialogVm.CustomFileName : null;
                    try
                    {
                        var added = await vm.AddDownloadAsync(
                            url,
                            dialogVm.DestinationDirectory,
                            dialogVm.Connections,
                            customName,
                            creds);
                        if (validUrls.Count == 1) vm.Selected = added;
                    }
                    catch (Exception ex)
                    {
                        // Sunucuya ulaşılamadı ya da diskte yer yok; diğer bağlantılar eklenmeye devam etsin
                        _notificationService?.ShowNotification(
                            Strings.AddFailed(string.IsNullOrWhiteSpace(customName) ? DownloadUrl.Create(url).GetFileNameFromUrl() : customName),
                            DownloadErrorText.Format(ex),
                            Application.Ports.NotificationType.Error);
                    }
                }
            }
        }
    }

    private async void OnSettingsClick(object? sender, RoutedEventArgs e)
    {
        if (_settingsService != null)
        {
            try
            {
                var dialogVm = new SettingsDialogViewModel(_settingsService);
                var dialog = new SettingsDialog
                {
                    DataContext = dialogVm
                };

                if (await dialog.ShowDialog<bool>(this))
                {
                    // Aynı anda inen dosya sayısı artmış olabilir
                    (DataContext as MainWindowViewModel)?.ProcessQueue();
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Settings Error] {ex}");
            }
        }
    }

    private void OnTitleBarPointerPressed(object? sender, Avalonia.Input.PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            if (e.ClickCount == 2)
            {
                WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
            }
            else
            {
                BeginMoveDrag(e);
            }
        }
    }

    private void OnMinimizeClick(object? sender, RoutedEventArgs e)
    {
        WindowState = WindowState.Minimized;
    }

    private void OnMaximizeClick(object? sender, RoutedEventArgs e)
    {
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    }

    private void OnCloseClick(object? sender, RoutedEventArgs e)
    {
        Close();
    }

    private async void CheckAndPromptExtensionInstallation()
    {
        if (_settingsService == null) return;

        var settings = _settingsService.Current;
        if (!settings.ExtensionPromptDismissed && !BrowserIntegrationService.IsNativeHostRegistered())
        {
            // UI yüklendikten sonra zarif bir bekleme (800ms)
            await Task.Delay(800);
            var dialog = new InstallExtensionDialog(_settingsService);
            await dialog.ShowDialog<bool>(this);
        }
    }
}