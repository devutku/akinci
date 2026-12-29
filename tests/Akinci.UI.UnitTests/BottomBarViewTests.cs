using Akinci.Infrastructure.Resilience;
using Akinci.UI.Services;
using Akinci.UI.ViewModels;
using Akinci.UI.Views;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;

namespace Akinci.UI.UnitTests;

[Collection(AvaloniaCollection.Name)]
public sealed class BottomBarViewTests(AvaloniaFixture avalonia) : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("Akinci_UI_").FullName;
    private readonly TokenBucketThrottler _throttler = new();

    [Fact]
    public Task SpeedLimitMenu_AppliesTheClickedChoice() => Show((window, bar) =>
    {
        var button = Find<Button>(window, "Hız sınırı");
        foreach (var (label, expected) in new[] { ("2 MB/sn", 2 << 20), ("10 MB/sn", 10 << 20), ("Sınır yok", 0) })
        {
            Click(window, button);
            Click(window, Find<RadioButton>(window, label));

            Assert.Equal(expected, _throttler.LimitBytesPerSecond);
            Assert.Equal(expected, new SettingsService(_directory).Current.SpeedLimitBytesPerSecond);
            Assert.False(button.Flyout!.IsOpen);
        }
    });

    [Fact]
    public Task CompletionMenu_AppliesTheClickedChoice() => Show((window, bar) =>
    {
        Click(window, Find<Button>(window, "Hepsi bitince"));
        Click(window, Find<RadioButton>(window, "Uyku moduna al"));

        Assert.Equal("Uyku moduna al", bar.CompletionText);
    });

    [Fact]
    public Task CustomLimit_AppliesOrSaysWhyNot() => Show((window, bar) =>
    {
        var button = Find<Button>(window, "Hız sınırı");
        Click(window, button);
        var box = window.GetVisualDescendants().OfType<TextBox>().Single();

        Click(window, box);
        window.KeyTextInput("hızlı");
        Click(window, Find<Button>(window, "Uygula"));
        Assert.True(button.Flyout!.IsOpen);
        Assert.True(Find<TextBlock>(window, bar.CustomLimitError!).IsEffectivelyVisible);

        box.SelectAll();
        window.KeyTextInput("750");
        Assert.Null(bar.CustomLimitError);
        Click(window, Find<Button>(window, "Uygula"));
        Assert.Equal(750 * 1024, _throttler.LimitBytesPerSecond);
        Assert.False(button.Flyout.IsOpen);
    });

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    private Task Show(Action<Window, BottomBarViewModel> test) => avalonia.Run(() =>
    {
        var bar = new BottomBarViewModel(new SettingsService(_directory), _throttler);
        var window = new Window { Width = 900, Height = 500, Content = new BottomBarView { DataContext = bar, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Bottom } };
        window.Show();
        test(window, bar);
        window.Close();
        return Task.CompletedTask;
    });

    private static T Find<T>(Window window, string text) where T : Control
    {
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        return window.GetVisualDescendants().OfType<T>()
            .First(c => c.GetSelfAndVisualDescendants().OfType<TextBlock>().Any(t => t.Text == text));
    }

    private static void Click(Window window, Control control)
    {
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        var point = control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), window)!.Value;
        window.MouseMove(point);
        window.MouseDown(point, MouseButton.Left);
        window.MouseUp(point, MouseButton.Left);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
    }
}
