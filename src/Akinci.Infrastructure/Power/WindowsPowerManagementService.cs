using System.Runtime.InteropServices;
using Akinci.Application.Ports;

namespace Akinci.Infrastructure.Power;

/// <summary>
/// Windows kernel32 SetThreadExecutionState API'sini kullanarak indirmeler sürerken
/// sistemin uyku veya bekleme moduna geçmesini engelleyen güç yönetim servisi.
/// </summary>
public sealed class WindowsPowerManagementService : IPowerManagementService
{
    [Flags]
    private enum ExecutionState : uint
    {
        EsAwaymodeRequired = 0x00000040,
        EsContinuous = 0x80000000,
        EsSystemRequired = 0x00000001
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern ExecutionState SetThreadExecutionState(ExecutionState esFlags);

    private readonly object _lock = new();
    private bool _isSleepPrevented;

    public bool IsSleepPrevented
    {
        get
        {
            lock (_lock)
            {
                return _isSleepPrevented;
            }
        }
    }

    public void PreventSleep()
    {
        lock (_lock)
        {
            if (_isSleepPrevented)
            {
                return;
            }

            if (OperatingSystem.IsWindows())
            {
                try
                {
                    // Sistemi ve arka plan görevini ayakta tut
                    SetThreadExecutionState(
                        ExecutionState.EsContinuous |
                        ExecutionState.EsSystemRequired |
                        ExecutionState.EsAwaymodeRequired);

                    _isSleepPrevented = true;
                }
                catch
                {
                    // Windows dışı veya P/Invoke izin kısıtlaması durumunda güvenle yoksay
                }
            }
            else
            {
                _isSleepPrevented = true;
            }
        }
    }

    public void AllowSleep()
    {
        lock (_lock)
        {
            if (!_isSleepPrevented)
            {
                return;
            }

            if (OperatingSystem.IsWindows())
            {
                try
                {
                    // Varsayılan sistem güç yönetimine geri dön
                    SetThreadExecutionState(ExecutionState.EsContinuous);
                    _isSleepPrevented = false;
                }
                catch
                {
                    // Güvenle yoksay
                }
            }
            else
            {
                _isSleepPrevented = false;
            }
        }
    }
}
