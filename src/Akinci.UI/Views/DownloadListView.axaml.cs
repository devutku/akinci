using Akinci.UI.Controls;
using Akinci.UI.Localization;
using Akinci.UI.ViewModels;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace Akinci.UI.Views;

public partial class DownloadListView : UserControl
{
    public event EventHandler<RoutedEventArgs>? AddRequested;

    public DownloadListView()
    {
        InitializeComponent();
    }

    private MainWindowViewModel? ViewModel => DataContext as MainWindowViewModel;

    private static DownloadItemViewModel? ItemOf(object? sender) => (sender as Control)?.DataContext as DownloadItemViewModel;

    private static bool IsOnButton(RoutedEventArgs e) =>
        e.Source is Visual source && source.GetSelfAndVisualAncestors().TakeWhile(v => v is not Border { Classes: var c } || !c.Contains("row")).Any(v => v is Button);

    private void OnAddClick(object? sender, RoutedEventArgs e) => AddRequested?.Invoke(this, e);

    private void OnRowTapped(object? sender, TappedEventArgs e)
    {
        if (ViewModel is { } vm && ItemOf(sender) is { } item && !IsOnButton(e))
        {
            vm.Selected = vm.Selected == item ? null : item;
        }
    }

    private void OnRowDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (ItemOf(sender) is not { } item || IsOnButton(e)) return;

        if (item.CanOpen) item.OpenFile();
        else if (!item.HasThreat) item.OpenFolder();
    }

    private void OnRowContextRequested(object? sender, ContextRequestedEventArgs e)
    {
        if (ViewModel is not { } vm || sender is not Control row || ItemOf(sender) is not { } item) return;

        vm.Selected = item;
        ShowMenu(row, item, atPointer: e.TryGetPosition(row, out _));
        e.Handled = true;
    }

    private void OnMoreClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Control button && ItemOf(sender) is { } item) ShowMenu(button, item, atPointer: false);
    }

    private async void OnRowKeyDown(object? sender, KeyEventArgs e)
    {
        // Satırın içindeki düğmede basılan boşluk o düğmenindir
        if (ViewModel is not { } vm || ItemOf(sender) is not { } item || e.Source != sender) return;

        switch (e.Key)
        {
            case Key.Up or Key.Down:
                e.Handled = true;
                var items = vm.VisibleItems.ToList();
                int next = items.IndexOf(item) + (e.Key == Key.Down ? 1 : -1);
                if (next >= 0 && next < items.Count)
                {
                    vm.Selected = items[next];
                    FocusRow(items[next]);
                }
                break;

            case Key.Enter:
                e.Handled = true;
                vm.Selected = item;
                break;

            case Key.Space:
                e.Handled = true;
                if (item.CanPause) await item.PauseAsync();
                else if (item.CanResume) await item.ContinueAsync();
                break;

            case Key.Delete:
                e.Handled = true;
                await item.DeleteAsync();
                break;
        }
    }

    private void FocusRow(DownloadItemViewModel item)
    {
        var row = this.GetVisualDescendants().OfType<Border>().FirstOrDefault(b => b.DataContext == item && b.Classes.Contains("row"));
        row?.Focus(NavigationMethod.Directional);
        row?.BringIntoView();
    }

    private void ShowMenu(Control anchor, DownloadItemViewModel item, bool atPointer)
    {
        var menu = new MenuFlyout();

        void Add(string icon, string text, System.Windows.Input.ICommand command, bool filled = false, bool danger = false)
        {
            var entry = new MenuItem
            {
                Header = text,
                Command = command,
                Icon = new LineIcon { Data = this.FindResource(icon) as Geometry, IsFilled = filled }
            };
            if (danger) entry.Classes.Add("danger");
            menu.Items.Add(entry);
        }

        if (item.CanOpen) Add("IconFile", Strings.OpenFile, item.OpenFileCommand);
        if (item.CanPause) Add("IconPause", Strings.Pause, item.PauseCommand, filled: true);
        if (item.CanResume) Add("IconPlay", item.IsQueued ? Strings.StartNow : item.IsFailed ? Strings.Retry : Strings.Resume, item.ResumeCommand, filled: true);
        Add("IconFolder", Strings.ShowInFolder, item.OpenFolderCommand);
        menu.Items.Add(new Separator());

        Add("IconCopy", Strings.CopyUrl, item.CopyUrlCommand);
        if (!item.IsCompleted) Add("IconLink", Strings.RefreshLinkMenu, item.RefreshUrlCommand);
        if (item.HasSha256) Add("IconHash", Strings.CopySha256, item.CopySha256Command);
        if (item.HasReport) Add("IconShield", Strings.OpenSecurityReport, item.OpenSecurityReportCommand);
        Add("IconRestart", Strings.Restart, item.RestartCommand);
        menu.Items.Add(new Separator());

        Add("IconTrash", Strings.DeleteMenu, item.DeleteCommand, danger: true);

        menu.Placement = PlacementMode.BottomEdgeAlignedLeft;
        menu.ShowAt(anchor, showAtPointer: atPointer);
    }
}
