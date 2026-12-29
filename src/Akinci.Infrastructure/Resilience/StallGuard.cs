namespace Akinci.Infrastructure.Resilience;

/// <summary>
/// Yanıt vermeyen ağ işlemlerini keser. Süre her işlem için yeniden başlar. Süre dolduğunda kullanıcı iptaliyle
/// karışmaması ve yeniden denenebilmesi için <see cref="TimeoutException"/> fırlatılır.
/// </summary>
internal sealed class StallGuard : IDisposable
{
    private readonly TimeSpan _timeout;
    private readonly CancellationToken _userToken;
    private readonly CancellationTokenSource _cts;

    public StallGuard(TimeSpan timeout, CancellationToken userToken)
    {
        _timeout = timeout;
        _userToken = userToken;
        _cts = CancellationTokenSource.CreateLinkedTokenSource(userToken);
    }

    public async Task<T> RunAsync<T>(Func<CancellationToken, Task<T>> operation)
    {
        _cts.CancelAfter(_timeout);
        try
        {
            return await operation(_cts.Token).ConfigureAwait(false);
        }
        catch (Exception) when (_cts.IsCancellationRequested && !_userToken.IsCancellationRequested)
        {
            throw new TimeoutException($"Sunucu {_timeout.TotalSeconds:0.#} saniyedir veri göndermiyor.");
        }
        finally
        {
            // İşlemler arasında (disk yazımı, hız sınırı beklemesi) süre işlemesin
            if (!_cts.IsCancellationRequested)
            {
                _cts.CancelAfter(Timeout.InfiniteTimeSpan);
            }
        }
    }

    public void Dispose() => _cts.Dispose();
}
