using System.Diagnostics;
using Akinci.Application.Ports;

namespace Akinci.Infrastructure.Resilience;

/// <summary>
/// Yüksek eşzamanlı parçalı indirmelerde bant genişliğini CPU dostu Token Bucket algoritmasıyla sınırlayan servis.
/// </summary>
public sealed class TokenBucketThrottler : IBandwidthThrottler
{
    private long _limitBytesPerSecond;
    private double _availableTokens;
    private long _lastRefillTicks;
    private readonly object _lock = new();

    public long LimitBytesPerSecond
    {
        get => Interlocked.Read(ref _limitBytesPerSecond);
        set
        {
            Interlocked.Exchange(ref _limitBytesPerSecond, Math.Max(0, value));
            lock (_lock)
            {
                _availableTokens = Math.Min(_availableTokens, Math.Max(0, value));
            }
        }
    }

    public void SetLimit(long limitBytesPerSecond)
    {
        LimitBytesPerSecond = limitBytesPerSecond;
    }

    public TokenBucketThrottler(long limitBytesPerSecond = 0)
    {
        _limitBytesPerSecond = Math.Max(0, limitBytesPerSecond);
        _availableTokens = _limitBytesPerSecond;
        _lastRefillTicks = Stopwatch.GetTimestamp();
    }

    public async ValueTask ThrottleAsync(int bytes, CancellationToken cancellationToken = default)
    {
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();

            // Beklerken sınır değişmiş ya da kaldırılmış olabilir
            var limit = LimitBytesPerSecond;
            if (limit <= 0 || bytes <= 0)
            {
                return;
            }

            int delayMs = 0;

            lock (_lock)
            {
                var now = Stopwatch.GetTimestamp();
                double elapsedSeconds = (double)(now - _lastRefillTicks) / Stopwatch.Frequency;
                if (elapsedSeconds > 0)
                {
                    double tokensToAdd = elapsedSeconds * limit;
                    _availableTokens = Math.Min(limit, _availableTokens + tokensToAdd);
                    _lastRefillTicks = now;
                }

                // Kova en çok bir saniyelik hak tutar. Daha büyük blok dolu kovayla geçer, aşan kısım borç yazılır;
                // yoksa düşük sınırda blok sonsuza kadar bekler ve indirme donar
                double required = Math.Min(bytes, limit);
                if (_availableTokens >= required)
                {
                    _availableTokens -= bytes;
                    return;
                }

                // Yetersiz token: Ne kadar beklemeliyiz?
                double needed = required - _availableTokens;
                delayMs = (int)Math.Ceiling(needed / limit * 1000.0);
                delayMs = Math.Clamp(delayMs, 1, 500);
            }

            if (delayMs > 0)
            {
                await Task.Delay(delayMs, cancellationToken).ConfigureAwait(false);
            }
        }
    }
}
