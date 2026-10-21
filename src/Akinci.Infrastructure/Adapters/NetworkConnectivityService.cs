using System.Diagnostics;
using System.Net.NetworkInformation;
using Akinci.Application.Ports;

namespace Akinci.Infrastructure.Adapters;

/// <summary>
/// İşletim sisteminin ağ olaylarını (NetworkAvailabilityChanged, NetworkAddressChanged)
/// dinleyerek internet kesintilerini ve yeniden bağlanmaları saptayan servis.
/// </summary>
public sealed class NetworkConnectivityService : INetworkConnectivityService, IDisposable
{
    private readonly Func<bool> _availabilityChecker;
    private readonly TimeSpan _debounceDelay;
    private readonly CancellationTokenSource _cts = new();
    private readonly object _stateLock = new();

    private bool _lastReportedState;
    private CancellationTokenSource? _debounceCts;
    private bool _disposed;

    public bool IsNetworkAvailable => _availabilityChecker();

    public event Action<bool>? ConnectivityChanged;

    public NetworkConnectivityService(
        Func<bool>? availabilityChecker = null,
        TimeSpan? debounceDelay = null)
    {
        _availabilityChecker = availabilityChecker ?? CheckSystemNetworkAvailability;
        _debounceDelay = debounceDelay ?? TimeSpan.FromSeconds(2);
        _lastReportedState = _availabilityChecker();

        try
        {
            NetworkChange.NetworkAvailabilityChanged += OnNetworkAvailabilityChanged;
            NetworkChange.NetworkAddressChanged += OnNetworkAddressChanged;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[NetworkConnectivity] Ağ dinleyicisi başlatılamadı: {ex.Message}");
        }
    }

    private static bool CheckSystemNetworkAvailability()
    {
        try
        {
            if (!NetworkInterface.GetIsNetworkAvailable())
            {
                return false;
            }

            // En az bir aktif ve loopback/tunnel olmayan ağ bağdaştırıcısı kontrolü
            var interfaces = NetworkInterface.GetAllNetworkInterfaces();
            return interfaces.Any(ni =>
                ni.OperationalStatus == OperationalStatus.Up &&
                ni.NetworkInterfaceType != NetworkInterfaceType.Loopback &&
                ni.NetworkInterfaceType != NetworkInterfaceType.Tunnel);
        }
        catch
        {
            return false;
        }
    }

    private void OnNetworkAvailabilityChanged(object? sender, NetworkAvailabilityEventArgs e)
    {
        ScheduleStateEvaluation();
    }

    private void OnNetworkAddressChanged(object? sender, EventArgs e)
    {
        ScheduleStateEvaluation();
    }

    /// <summary>
    /// Ağ bağdaştırıcıları bağlanırken arka arkaya çok sayıda IP/DNS olayı üretebilir.
    /// Debounce ile kararlı duruma ulaşıldığında tek bir bildirim üretilir.
    /// </summary>
    public void ScheduleStateEvaluation()
    {
        lock (_stateLock)
        {
            if (_disposed) return;

            _debounceCts?.Cancel();
            _debounceCts?.Dispose();
            _debounceCts = new CancellationTokenSource();
            var token = _debounceCts.Token;

            _ = Task.Run(async () =>
            {
                try
                {
                    await Task.Delay(_debounceDelay, token).ConfigureAwait(false);
                    EvaluateAndNotifyState();
                }
                catch (OperationCanceledException)
                {
                    // Yeni bir olay geldi, önceki ertelendi
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"[NetworkConnectivity] Değerlendirme hatası: {ex.Message}");
                }
            }, token);
        }
    }

    public void EvaluateAndNotifyState()
    {
        lock (_stateLock)
        {
            if (_disposed) return;

            bool currentState = _availabilityChecker();
            if (currentState != _lastReportedState)
            {
                _lastReportedState = currentState;
                ConnectivityChanged?.Invoke(currentState);
            }
        }
    }

    public void Dispose()
    {
        lock (_stateLock)
        {
            if (_disposed) return;
            _disposed = true;

            try
            {
                NetworkChange.NetworkAvailabilityChanged -= OnNetworkAvailabilityChanged;
                NetworkChange.NetworkAddressChanged -= OnNetworkAddressChanged;
            }
            catch { }

            _debounceCts?.Cancel();
            _debounceCts?.Dispose();
            _cts.Cancel();
            _cts.Dispose();
        }
    }
}
