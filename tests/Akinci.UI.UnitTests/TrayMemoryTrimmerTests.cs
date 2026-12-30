using Akinci.UI.Services;
using Avalonia.Controls;

namespace Akinci.UI.UnitTests;

[Collection(AvaloniaCollection.Name)]
public sealed class TrayMemoryTrimmerTests(AvaloniaFixture avalonia)
{
    private static readonly TimeSpan Delay = TimeSpan.FromMilliseconds(100);

    [Fact]
    public Task HiddenWindow_ReleasesMemoryOnce() => Run(async (window, releases) =>
    {
        window.Hide();
        Assert.Equal(0, releases());

        await Task.Delay(Delay * 5);

        Assert.Equal(1, releases());
    });

    [Fact]
    public Task HiddenAgain_ReleasesMemoryAgain() => Run(async (window, releases) =>
    {
        window.Hide();
        await Task.Delay(Delay * 5);
        window.Show();
        window.Hide();
        await Task.Delay(Delay * 5);

        Assert.Equal(2, releases());
    });

    [Fact]
    public Task WindowReopenedQuickly_KeepsItsMemory() => Run(async (window, releases) =>
    {
        window.Hide();
        window.Show();
        await Task.Delay(Delay * 5);

        Assert.Equal(0, releases());
    });

    [Fact]
    public Task OpenWindow_KeepsItsMemory() => Run(async (window, releases) =>
    {
        await Task.Delay(Delay * 5);

        Assert.Equal(0, releases());
    });

    private Task Run(Func<Window, Func<int>, Task> test) => avalonia.Run(async () =>
    {
        int count = 0;
        var window = new Window();
        using var trimmer = new TrayMemoryTrimmer(window, Delay, () => count++);
        window.Show();
        try
        {
            await test(window, () => count);
        }
        finally
        {
            window.Close();
        }
    });
}
