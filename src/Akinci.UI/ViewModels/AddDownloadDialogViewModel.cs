using Akinci.Domain.ValueObjects;
using Akinci.UI.Localization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Akinci.UI.ViewModels;

public partial class AddDownloadDialogViewModel : ObservableObject
{
    [ObservableProperty]
    private string _url = "";

    [ObservableProperty]
    private int _detectedUrlCount;

    [ObservableProperty]
    private string _submitButtonText = Strings.StartDownload;

    /// <summary>Birden çok bağlantıda ilk üç dosyanın adı ve kalanların sayısı.</summary>
    [ObservableProperty]
    private string _detectedFiles = "";

    /// <summary>Bağlantı olarak okunamayan ilk satır.</summary>
    [ObservableProperty]
    private string _unreadableLine = "";

    public bool HasUrls => DetectedUrlCount > 0;
    public bool HasSingleUrl => DetectedUrlCount == 1;
    public bool HasManyUrls => DetectedUrlCount > 1;
    public bool HasUnreadableLine => UnreadableLine.Length > 0;

    /// <summary>Kaydırıcının altındaki örnek şerit.</summary>
    public IReadOnlyList<ChunkSegment> ConnectionPreview =>
        Enumerable.Repeat(new ChunkSegment(1, 0.38, null), Math.Max(1, Connections)).ToList();

    [ObservableProperty]
    private string _destinationDirectory;

    [ObservableProperty]
    private int _connections = 8;

    [ObservableProperty]
    private string? _customFileName;

    [ObservableProperty]
    private string _selectedAuthType = Strings.AuthNone;

    [ObservableProperty]
    private string? _userName;

    [ObservableProperty]
    private string? _password;

    [ObservableProperty]
    private string? _domain;

    [ObservableProperty]
    private bool _useDefaultCredentials;

    public string[] AvailableAuthTypes { get; } = [Strings.AuthNone, "Basic", "NTLM", "Kerberos", "Negotiate"];

    public bool IsAuthRequired => SelectedAuthType != Strings.AuthNone;
    public bool IsWindowsAuth => SelectedAuthType is "NTLM" or "Kerberos" or "Negotiate";
    public bool ShowAccountFields => IsAuthRequired && !(IsWindowsAuth && UseDefaultCredentials);
    public bool ShowDomainField => IsWindowsAuth && !UseDefaultCredentials;

    public AddDownloadDialogViewModel(string defaultDirectory, int defaultConnections = 8, string? initialUrl = null)
    {
        _destinationDirectory = defaultDirectory;
        _connections = defaultConnections;
        if (!string.IsNullOrWhiteSpace(initialUrl))
        {
            Url = initialUrl.Trim();
        }
    }

    partial void OnUrlChanged(string value)
    {
        var urls = GetValidUrls();
        DetectedUrlCount = urls.Count;
        SubmitButtonText = urls.Count > 1 ? Strings.StartDownloads(urls.Count) : Strings.StartDownload;

        var names = urls.Take(3).Select(u => DownloadUrl.Create(u).GetFileNameFromUrl()).ToList();
        if (urls.Count > 3) names.Add(Strings.AndMoreFiles(urls.Count - 3));
        DetectedFiles = string.Join('\n', names);

        UnreadableLine = BatchUrlExpander.Expand(value).FirstOrDefault(line => !IsDownloadable(line)) ?? "";

        OnPropertyChanged(nameof(HasUrls));
        OnPropertyChanged(nameof(HasSingleUrl));
        OnPropertyChanged(nameof(HasManyUrls));
        OnPropertyChanged(nameof(HasUnreadableLine));
    }

    partial void OnConnectionsChanged(int value) => OnPropertyChanged(nameof(ConnectionPreview));

    partial void OnUseDefaultCredentialsChanged(bool value)
    {
        OnPropertyChanged(nameof(ShowAccountFields));
        OnPropertyChanged(nameof(ShowDomainField));
    }

    private static bool IsDownloadable(string line) =>
        Uri.TryCreate(line, UriKind.Absolute, out var uri) &&
        (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == "ftp" || uri.Scheme == "ftps");

    public List<string> GetValidUrls()
    {
        if (string.IsNullOrWhiteSpace(Url)) return [];

        return BatchUrlExpander.Expand(Url, maxItems: 500).Where(IsDownloadable).ToList();
    }

    partial void OnSelectedAuthTypeChanged(string value)
    {
        OnPropertyChanged(nameof(IsAuthRequired));
        OnPropertyChanged(nameof(IsWindowsAuth));
        OnPropertyChanged(nameof(ShowAccountFields));
        OnPropertyChanged(nameof(ShowDomainField));
    }

    public DownloadCredentials? BuildCredentials()
    {
        if (SelectedAuthType == Strings.AuthNone) return null;

        if (IsWindowsAuth && UseDefaultCredentials)
        {
            return SelectedAuthType switch
            {
                "NTLM" => DownloadCredentials.WindowsDefault(Akinci.Domain.Enums.AuthenticationType.Ntlm),
                "Kerberos" => DownloadCredentials.WindowsDefault(Akinci.Domain.Enums.AuthenticationType.Kerberos),
                _ => DownloadCredentials.WindowsDefault(Akinci.Domain.Enums.AuthenticationType.Negotiate)
            };
        }

        if (string.IsNullOrWhiteSpace(UserName)) return null;

        return SelectedAuthType switch
        {
            "NTLM" => DownloadCredentials.Ntlm(UserName, Password ?? "", Domain),
            "Kerberos" => DownloadCredentials.Kerberos(UserName, Password ?? "", Domain),
            "Negotiate" => DownloadCredentials.Negotiate(UserName, Password ?? "", Domain),
            _ => DownloadCredentials.Basic(UserName, Password ?? "")
        };
    }
}
