using System.Diagnostics;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;

namespace Akinci.UI.Services;

/// <summary>
/// Pencere tepsideyken kullanılmayan belleği işletim sistemine geri verir. Pencere açılınca gereken sayfalar
/// kendiliğinden geri gelir.
/// </summary>
public sealed class TrayMemoryTrimmer : IDisposable
{
    private readonly Window _window;
    private readonly Action _release;
    private readonly DispatcherTimer _timer;

    /// <param name="delay">Pencere bu süre boyunca gizli kalırsa bellek geri verilir; hemen geri açılan pencere yavaşlamaz.</param>
    public TrayMemoryTrimmer(Window window, TimeSpan? delay = null, Action? release = null)
    {
        _window = window ?? throw new ArgumentNullException(nameof(window));
        _release = release ?? ReleaseUnusedMemory;
        _timer = new DispatcherTimer { Interval = delay ?? TimeSpan.FromSeconds(3) };
        _timer.Tick += OnTick;
        _window.PropertyChanged += OnWindowPropertyChanged;
    }

    private void OnWindowPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property != Visual.IsVisibleProperty) return;

        _timer.Stop();
        if (!_window.IsVisible) _timer.Start();
    }

    private void OnTick(object? sender, EventArgs e)
    {
        _timer.Stop();
        _release();
    }

    private static void ReleaseUnusedMemory()
    {
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);

        if (OperatingSystem.IsWindows())
        {
            using var process = Process.GetCurrentProcess();
            EmptyWorkingSet(process.Handle);
        }
    }

    public void Dispose()
    {
        _timer.Stop();
        _timer.Tick -= OnTick;
        _window.PropertyChanged -= OnWindowPropertyChanged;
    }

    [DllImport("psapi.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EmptyWorkingSet(IntPtr process);
}
