using System.Diagnostics;
using System.Runtime.InteropServices;
using Akinci.Application.Ports;
using Akinci.Domain.Enums;

namespace Akinci.Infrastructure.SystemActions;

/// <summary>
/// İndirmeler tamamlandığında bilgisayarı kapatma, uykuya alma veya uygulamadan çıkma gibi
/// sistem düzeyindeki eylemleri platformlar arası yürüten servis.
/// </summary>
public sealed class SystemActionService : ISystemActionService
{
    [DllImport("powrprof.dll", SetLastError = true)]
    private static extern bool SetSuspendState(bool hibernate, bool forceCritical, bool disableWakeEvent);

    private readonly Action? _exitAppCallback;
    private readonly Func<string, string, bool>? _processRunner;
    private bool _hasPendingShutdown;

    public bool HasPendingShutdown => _hasPendingShutdown;

    public event Action<bool>? ShutdownStateChanged;

    public SystemActionService(Action? exitAppCallback = null, Func<string, string, bool>? processRunner = null)
    {
        _exitAppCallback = exitAppCallback;
        _processRunner = processRunner;
    }

    public async Task ExecuteActionAsync(PostDownloadAction action, string reason = "Akıncı indirmeleri tamamlandı.", int countdownSeconds = 60)
    {
        switch (action)
        {
            case PostDownloadAction.Shutdown:
                await InitiateShutdownAsync(reason, countdownSeconds);
                break;

            case PostDownloadAction.Sleep:
                await InitiateSleepAsync();
                break;

            case PostDownloadAction.ExitApplication:
                InitiateExit();
                break;

            case PostDownloadAction.None:
            default:
                break;
        }
    }

    private bool RunProcess(string fileName, string arguments)
    {
        if (_processRunner != null)
        {
            return _processRunner(fileName, arguments);
        }

        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = fileName,
                Arguments = arguments,
                CreateNoWindow = true,
                UseShellExecute = false
            };
            Process.Start(psi);
            return true;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[SystemAction] Process run error: {ex.Message}");
            return false;
        }
    }

    private async Task InitiateShutdownAsync(string reason, int countdownSeconds)
    {
        countdownSeconds = Math.Max(10, countdownSeconds);

        if (OperatingSystem.IsWindows())
        {
            var cleanReason = reason.Replace("\"", "'");
            var args = $"/s /t {countdownSeconds} /c \"{cleanReason} (İptal etmek için Akıncı üzerinden İptal Et'e tıklayın)\"";
            if (RunProcess("shutdown.exe", args))
            {
                _hasPendingShutdown = true;
            }
        }
        else if (OperatingSystem.IsLinux())
        {
            int minutes = Math.Max(1, (int)Math.Ceiling(countdownSeconds / 60.0));
            if (RunProcess("shutdown", $"-h +{minutes} \"{reason}\""))
            {
                _hasPendingShutdown = true;
            }
        }
        else if (OperatingSystem.IsMacOS())
        {
            if (RunProcess("osascript", "-e 'tell app \"System Events\" to shut down'"))
            {
                _hasPendingShutdown = true;
            }
        }

        if (_hasPendingShutdown)
        {
            ShutdownStateChanged?.Invoke(true);
        }

        await Task.CompletedTask;
    }

    private async Task InitiateSleepAsync()
    {
        if (OperatingSystem.IsWindows())
        {
            try
            {
                // Standby (Sleep) çağrısı
                bool success = SetSuspendState(false, false, false);
                if (!success)
                {
                    RunProcess("rundll32.exe", "powrprof.dll,SetSuspendState 0,1,0");
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[SystemAction] Windows Uyku hatası: {ex.Message}");
            }
        }
        else if (OperatingSystem.IsLinux())
        {
            RunProcess("systemctl", "suspend");
        }
        else if (OperatingSystem.IsMacOS())
        {
            RunProcess("pmset", "sleepnow");
        }

        await Task.CompletedTask;
    }

    private void InitiateExit()
    {
        if (_exitAppCallback != null)
        {
            _exitAppCallback.Invoke();
        }
        else
        {
            Environment.Exit(0);
        }
    }

    public void CancelPendingShutdown()
    {
        if (!_hasPendingShutdown)
        {
            return;
        }

        if (OperatingSystem.IsWindows())
        {
            RunProcess("shutdown.exe", "/a");
            _hasPendingShutdown = false;
        }
        else if (OperatingSystem.IsLinux())
        {
            RunProcess("shutdown", "-c");
            _hasPendingShutdown = false;
        }
        else
        {
            _hasPendingShutdown = false;
        }

        ShutdownStateChanged?.Invoke(false);
    }
}
