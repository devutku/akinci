using Akinci.UI.Localization;
using Akinci.UI.ViewModels;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;

namespace Akinci.UI.Views;

public partial class SettingsDialog : Window
{
    public SettingsDialog()
    {
        InitializeComponent();
        DialogPlacement.KeepOnScreen(this);
        TxtVersion.Text = $"Akıncı {typeof(SettingsDialog).Assembly.GetName().Version?.ToString(3)}";
    }

    private async void OnBrowseFolderClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is SettingsDialogViewModel vm)
        {
            var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
            {
                Title = Strings.ChooseDownloadFolder,
                AllowMultiple = false
            });

            if (folders.Count > 0)
            {
                vm.DefaultDirectory = folders[0].Path.LocalPath;
            }
        }
    }

    private void OnSaveClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is SettingsDialogViewModel vm)
        {
            vm.Save();
            Close(true);
        }
    }

    private async void OnInstallExtensionClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is SettingsDialogViewModel vm)
        {
            var dialog = new InstallExtensionDialog(vm.SettingsService);
            await dialog.ShowDialog<bool>(this);
        }
    }

    private void OnCancelClick(object? sender, RoutedEventArgs e)
    {
        Close(false);
    }
}
