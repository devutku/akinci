namespace Akinci.Application.Ports;

/// <summary>
/// Sistemdeki ağ ve internet bağlantı durumunu dinleyen ve bağlantı koptuğunda / geri geldiğinde
/// haber veren port.
/// </summary>
public interface INetworkConnectivityService
{
    /// <summary>
    /// Şu anda geçerli bir ağ bağlantısı olup olmadığını belirtir.
    /// </summary>
    bool IsNetworkAvailable { get; }

    /// <summary>
    /// Ağ bağlantı durumu değiştiğinde tetiklenir (true = Bağlandı, false = Kesildi).
    /// </summary>
    event Action<bool>? ConnectivityChanged;
}
