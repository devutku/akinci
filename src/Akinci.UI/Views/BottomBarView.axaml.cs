using Akinci.UI.ViewModels;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace Akinci.UI.Views;

public partial class BottomBarView : UserControl
{
    public event EventHandler<RoutedEventArgs>? SettingsRequested;

    public BottomBarView()
    {
        InitializeComponent();
    }

    private void OnSettingsClick(object? sender, RoutedEventArgs e) => SettingsRequested?.Invoke(this, e);

    // Seçim burada uygulanır, Command ile değil: Click önce çalışır, menü kapanınca komutun bağlantısı kopar ve seçim kaybolur
    private void OnSpeedLimitClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is BottomBarViewModel vm && ChoiceOf(sender) is { } choice) vm.SetSpeedLimitCommand.Execute(choice);
        LimitButton.Flyout?.Hide();
    }

    private void OnCompletionClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is BottomBarViewModel vm && ChoiceOf(sender) is { } choice) vm.SetCompletionCommand.Execute(choice);
        CompletionButton.Flyout?.Hide();
    }

    private static ChoiceViewModel? ChoiceOf(object? sender) => (sender as Control)?.DataContext as ChoiceViewModel;

    private void OnCustomLimitKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) ApplyCustomLimit();
    }

    private void OnCustomLimitClick(object? sender, RoutedEventArgs e) => ApplyCustomLimit();

    private void ApplyCustomLimit()
    {
        if (DataContext is not BottomBarViewModel vm) return;

        if (vm.TryApplyCustomLimit())
        {
            LimitButton.Flyout?.Hide();
        }
        else
        {
            CustomLimitBox.Focus();
            CustomLimitBox.SelectAll();
        }
    }
}
