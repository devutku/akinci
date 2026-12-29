using System.Buffers;
using System.Net;
using System.Net.Http.Headers;
using Akinci.Application.Exceptions;
using Akinci.Application.Ports;
using Akinci.Domain.Entities;
using Akinci.Domain.Exceptions;
using Akinci.Domain.ValueObjects;
using Akinci.Infrastructure.Resilience;

namespace Akinci.Infrastructure.Http;

/// <summary>
/// SocketsHttpHandler tabanlı HTTP Range istekleri ile parçaları indiren ve geçici ağ kopmalarında
/// exponential backoff ile otomatik kaldığı ofsetten devam eden dirençli (resilient) servis.
/// </summary>
public sealed class HttpChunkDownloader : IChunkDownloader
{
    private const int BufferSize = 128 * 1024; // 128 KB yüksek verimli aktarım tamponu
    private static readonly TimeSpan DefaultStallTimeout = TimeSpan.FromSeconds(30);
    private readonly int _maxRetries;
    private readonly TimeSpan _stallTimeout;

    /// <param name="stallTimeout">Sunucu bu süre boyunca hiç veri göndermezse bağlantı kopmuş sayılır ve yeniden bağlanılır.</param>
    public HttpChunkDownloader(int maxRetries = 5, TimeSpan? stallTimeout = null)
    {
        _maxRetries = maxRetries;
        _stallTimeout = stallTimeout ?? DefaultStallTimeout;
    }

    public async Task DownloadChunkAsync(
        DownloadUrl url,
        Chunk chunk,
        Func<long, ReadOnlyMemory<byte>, CancellationToken, Task> onDataReceived,
        DownloadCredentials? credentials = null,
        CancellationToken cancellationToken = default)
    {
        if (chunk.IsCompleted)
        {
            return;
        }

        // Ağ kopmalarında otomatik exponential backoff ile yeniden deneme
        await RetryPolicy.ExecuteAsync(
            async attempt =>
            {
                if (chunk.IsCompleted) return;

                using var client = HttpHandlerFactory.CreateClient(credentials);

                // Süre her başarılı okumada yenilenir; toplam indirme süresini sınırlamaz
                client.Timeout = Timeout.InfiniteTimeSpan;
                using var stall = new StallGuard(_stallTimeout, cancellationToken);

                long startOffset = chunk.CurrentOffset;
                long endOffset = chunk.Range.End;
                bool isUnbounded = endOffset >= long.MaxValue - 2;

                using var request = new HttpRequestMessage(HttpMethod.Get, url.Uri);
                if (!isUnbounded)
                {
                    request.Headers.Range = new RangeHeaderValue(startOffset, endOffset);
                }
                else if (startOffset > 0)
                {
                    request.Headers.Range = new RangeHeaderValue(startOffset, null);
                }

                using var response = await stall.RunAsync(token => client.SendAsync(
                    request,
                    HttpCompletionOption.ResponseHeadersRead,
                    token)).ConfigureAwait(false);

                if (response.StatusCode is not (HttpStatusCode.PartialContent or HttpStatusCode.OK))
                {
                    throw new ServerErrorStatusException(chunk.Index, response.StatusCode, response.ReasonPhrase);
                }

                // Web sayfası (HTML) koruması: Arşiv/Binary dosyası beklenirken HTML gelmesi durumu. Aralık denetiminden
                // önce gelir: süresi dolan bağlantı devam ederken 200 ile giriş sayfası döndürür, çözümü yeni bağlantıdır
                var mediaType = response.Content.Headers.ContentType?.MediaType;
                if (mediaType != null && mediaType.StartsWith("text/html", StringComparison.OrdinalIgnoreCase))
                {
                    var fn = url.GetFileNameFromUrl().ToLowerInvariant();
                    if (fn.EndsWith(".rar") || fn.EndsWith(".zip") || fn.EndsWith(".7z") ||
                        fn.EndsWith(".iso") || fn.EndsWith(".exe") || fn.EndsWith(".bin") ||
                        fn.EndsWith(".tar") || fn.EndsWith(".gz") || fn.EndsWith(".mp4"))
                    {
                        throw new HtmlInsteadOfFileException();
                    }
                }

                // Range Güvenlik Kontrolü: Ofset > 0 iken sunucu 200 OK (tüm dosya) dönerse veri bozulmasını engelle
                if (startOffset > 0 && response.StatusCode == HttpStatusCode.OK)
                {
                    // Parça dosyanın tamamıysa sunucu yalnızca baştan verebiliyordur: gelen yanıtı en baştan yaz
                    bool coversWholeFile = chunk.Range.Start == 0 &&
                        (isUnbounded || response.Content.Headers.ContentLength == chunk.Range.TotalBytes);
                    if (!coversWholeFile)
                    {
                        throw new RangeNotHonoredException(chunk.Index, startOffset);
                    }

                    chunk.Reset();
                    startOffset = 0;
                }

                await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);

                byte[] rentedBuffer = ArrayPool<byte>.Shared.Rent(BufferSize);
                try
                {
                    long currentOffset = startOffset;

                    if (isUnbounded)
                    {
                        // Boyut önceden bilinmiyorsa sunucu akışı kapatana kadar tüm baytları oku
                        while (true)
                        {
                            cancellationToken.ThrowIfCancellationRequested();
                            int bytesRead = await stall.RunAsync(token => stream.ReadAsync(rentedBuffer.AsMemory(0, BufferSize), token).AsTask()).ConfigureAwait(false);
                            if (bytesRead == 0)
                            {
                                break;
                            }

                            await onDataReceived(currentOffset, rentedBuffer.AsMemory(0, bytesRead), cancellationToken).ConfigureAwait(false);
                            currentOffset += bytesRead;
                        }
                        chunk.CompleteStream(currentOffset - chunk.Range.Start);
                    }
                    else
                    {
                        while (chunk.CurrentOffset <= chunk.Range.End)
                        {
                            cancellationToken.ThrowIfCancellationRequested();

                            long remainingInChunk = chunk.Range.End - chunk.CurrentOffset + 1;
                            if (remainingInChunk <= 0)
                            {
                                break;
                            }

                            int maxRead = (int)Math.Min(BufferSize, remainingInChunk);
                            int bytesRead = await stall.RunAsync(token => stream.ReadAsync(rentedBuffer.AsMemory(0, maxRead), token).AsTask()).ConfigureAwait(false);

                            if (bytesRead == 0)
                            {
                                break;
                            }

                            await onDataReceived(currentOffset, rentedBuffer.AsMemory(0, bytesRead), cancellationToken).ConfigureAwait(false);

                            currentOffset += bytesRead;
                        }

                        if (chunk.CurrentOffset <= chunk.Range.End)
                        {
                            throw new IOException(
                                $"Chunk #{chunk.Index} bağlantısı erken kesildi. İndirilen: {chunk.DownloadedBytes}/{chunk.Range.TotalBytes}. Yeniden bağlanılıyor...");
                        }
                    }
                }
                finally
                {
                    ArrayPool<byte>.Shared.Return(rentedBuffer);
                }
            },
            maxRetries: _maxRetries,
            initialDelay: TimeSpan.FromSeconds(1),
            cancellationToken: cancellationToken,
            progress: () => chunk.CurrentOffset).ConfigureAwait(false);
    }
}
