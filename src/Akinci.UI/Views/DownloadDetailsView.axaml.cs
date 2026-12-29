using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Akinci.UI.Views;

public partial class DownloadDetailsView : UserControl
{
    public event EventHandler? CloseRequested;

    public DownloadDetailsView()
    {
        InitializeComponent();
    }

    private void OnCloseClick(object? sender, RoutedEventArgs e) => CloseRequested?.Invoke(this, EventArgs.Empty);
}
