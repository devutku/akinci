using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;

namespace Akinci.UI.Views;

public partial class RefreshUrlDialog : Window
{
    private readonly string _currentUrl;

    public RefreshUrlDialog()
    {
        InitializeComponent();
        _currentUrl = string.Empty;
    }

    /// <param name="downloaded">İnen miktar, "101 MB" gibi.</param>
    public RefreshUrlDialog(string fileName, string currentUrl, string downloaded) : this()
    {
        _currentUrl = currentUrl ?? string.Empty;
        TxtExplanation.Text = $"Aynı dosyanın yeni bağlantısını yapıştır. İnen {downloaded} korunur, indirme kaldığı yerden sürer.";

        var txtFileName = this.FindControl<TextBlock>("TxtFileName");
        if (txtFileName != null)
        {
            txtFileName.Text = fileName;
        }

        var txtOldUrl = this.FindControl<TextBlock>("TxtOldUrl");
        if (txtOldUrl != null)
        {
            txtOldUrl.Text = _currentUrl;
        }

        Opened += async (_, _) =>
        {
            var txtNew = this.FindControl<TextBox>("TxtNewUrl");
            if (txtNew != null)
            {
                txtNew.Focus();

                // Panodaki linki akıllıca kontrol et
                if (Clipboard != null)
                {
                    try
                    {
                        var clipText = await Clipboard.TryGetTextAsync();
                        if (!string.IsNullOrWhiteSpace(clipText))
                        {
                            clipText = clipText.Trim();
                            if ((clipText.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                                 clipText.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
                                 clipText.StartsWith("ftp://", StringComparison.OrdinalIgnoreCase)) &&
                                !string.Equals(clipText, _currentUrl, StringComparison.OrdinalIgnoreCase))
                            {
                                txtNew.Text = clipText;
                                txtNew.SelectAll();
                            }
                        }
                    }
                    catch { }
                }
            }
        };
    }

    private async void OnPasteFromClipboardClick(object? sender, RoutedEventArgs e)
    {
        if (Clipboard != null)
        {
            try
            {
                var text = await Clipboard.TryGetTextAsync();
                var txtNew = this.FindControl<TextBox>("TxtNewUrl");
                if (txtNew != null && !string.IsNullOrWhiteSpace(text))
                {
                    txtNew.Text = text.Trim();
                }
            }
            catch { }
        }
    }

    private void OnCancelClick(object? sender, RoutedEventArgs e)
    {
        Close(null);
    }

    private void OnSaveClick(object? sender, RoutedEventArgs e)
    {
        var txtNew = this.FindControl<TextBox>("TxtNewUrl");
        var txtError = this.FindControl<TextBlock>("TxtError");

        var newUrl = txtNew?.Text?.Trim();

        if (string.IsNullOrWhiteSpace(newUrl))
        {
            ShowError(txtError, "Yeni bağlantıyı yapıştır.");
            return;
        }

        if (!Uri.TryCreate(newUrl, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeFtp))
        {
            ShowError(txtError, "http, https ya da ftp ile başlayan tek bir bağlantı yapıştır.");
            return;
        }

        if (string.Equals(newUrl, _currentUrl, StringComparison.OrdinalIgnoreCase))
        {
            ShowError(txtError, "Bu, eski bağlantının aynısı. Siteden yeni bir bağlantı al.");
            return;
        }

        Close(newUrl);
    }

    private static void ShowError(TextBlock? txtError, string message)
    {
        if (txtError != null)
        {
            txtError.Text = message;
            txtError.IsVisible = true;
        }
    }
}
