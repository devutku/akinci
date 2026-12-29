using Akinci.UI.Localization;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Akinci.UI.Views;

public enum DeleteDownloadOption
{
    Cancel,
    RemoveFromListOnly,
    DeleteFileAndList
}

public partial class DeleteDownloadDialog : Window
{
    public DeleteDownloadDialog()
    {
        InitializeComponent();
        DialogPlacement.KeepOnScreen(this);
    }

    /// <param name="downloaded">İnen miktar, "101 MB" gibi.</param>
    public DeleteDownloadDialog(string fileName, string downloaded) : this()
    {
        TxtFileName.Text = fileName;
        TxtExplanation.Text = Strings.DeleteExplanation(downloaded);
        Opened += (_, _) => BtnRemove.Focus();
    }

    private void OnRemoveFromListClick(object? sender, RoutedEventArgs e)
    {
        Close(DeleteDownloadOption.RemoveFromListOnly);
    }

    private void OnDeleteFileAndListClick(object? sender, RoutedEventArgs e)
    {
        Close(DeleteDownloadOption.DeleteFileAndList);
    }

    private void OnCancelClick(object? sender, RoutedEventArgs e)
    {
        Close(DeleteDownloadOption.Cancel);
    }
}
