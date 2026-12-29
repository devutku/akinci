using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using Akinci.Application.Exceptions;
using Akinci.Application.Ports;
using Akinci.Domain.Entities;
using Akinci.Domain.ValueObjects;
using Akinci.Infrastructure.Http;
using Akinci.Infrastructure.Resilience;

namespace Akinci.Infrastructure.Hls;

/// <summary>
/// HLS (.m3u8) akışlarındaki video/ses segmentlerini sırayla indirip dosya havuzuna aktaran,
/// hem VOD hem de canlı yayın kaydı (rolling window) destekleyen parça indirme motoru.
/// </summary>
public sealed class HlsChunkDownloader : IChunkDownloader
{
    private readonly int _maxRetries;

    public HlsChunkDownloader(int maxRetries = 3)
    {
        _maxRetries = maxRetries;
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

        using var client = HttpHandlerFactory.CreateClient(credentials);

        // 1. Ana oynatma listesini çöz
        var effectiveUri = url.Uri;
        string playlistContent = await client.GetStringAsync(effectiveUri, cancellationToken).ConfigureAwait(false);
        var playlist = HlsPlaylistParser.Parse(playlistContent, effectiveUri);

        // Master playlist ise en kaliteli varyantı seç
        if (playlist.IsMaster && playlist.Variants.Count > 0)
        {
            var best = playlist.Variants[0];
            effectiveUri = new Uri(best.Url);
            playlistContent = await client.GetStringAsync(effectiveUri, cancellationToken).ConfigureAwait(false);
            playlist = HlsPlaylistParser.Parse(playlistContent, effectiveUri);
        }

        // Canlı listede sıra numarası yoksa kayan pencerede segmentler ancak adresleriyle tanınabilir
        bool identifyByUrl = playlist.IsLive && !playlist.HasMediaSequence;
        string KeyOf(HlsSegment s) => identifyByUrl
            ? $"{s.Url}|{s.ByteRange?.Offset}"
            : s.SequenceNumber.ToString(CultureInfo.InvariantCulture);

        var processed = new HashSet<string>(StringComparer.Ordinal);
        var lastSegmentKey = RestorePosition(chunk);
        if (lastSegmentKey != null)
        {
            MarkAlreadyWritten(chunk, playlist, lastSegmentKey, identifyByUrl, KeyOf, processed);
        }

        long fileOffset = chunk.CurrentOffset;
        HlsInitSection? writtenInitSection = fileOffset > chunk.Range.Start
            ? playlist.Segments.LastOrDefault(s => processed.Contains(KeyOf(s)))?.InitSection
            : null;
        var keyCache = new Dictionary<string, byte[]>(StringComparer.Ordinal);

        // 2. VOD veya Canlı Yayın Döngüsü
        while (true)
        {
            foreach (var segment in playlist.Segments.Where(s => !processed.Contains(KeyOf(s))).ToList())
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (segment.InitSection != null && segment.InitSection != writtenInitSection)
                {
                    var init = await FetchAsync(client, segment.InitSection.Url, segment.InitSection.ByteRange, cancellationToken).ConfigureAwait(false);
                    init = await DecryptAsync(client, init, segment.InitSection.Key, segment.SequenceNumber, keyCache, cancellationToken).ConfigureAwait(false);
                    if (init.Length > 0)
                    {
                        await onDataReceived(fileOffset, init, cancellationToken).ConfigureAwait(false);
                        fileOffset += init.Length;
                    }
                    writtenInitSection = segment.InitSection;
                }

                var data = await FetchAsync(client, segment.Url, segment.ByteRange, cancellationToken).ConfigureAwait(false);
                data = await DecryptAsync(client, data, segment.Key, segment.SequenceNumber, keyCache, cancellationToken).ConfigureAwait(false);
                if (data.Length > 0)
                {
                    // Diske sparse/ardışık olarak yaz
                    await onDataReceived(fileOffset, data, cancellationToken).ConfigureAwait(false);
                    fileOffset += data.Length;
                }

                processed.Add(KeyOf(segment));
                chunk.SetResumeMarker($"{fileOffset.ToString(CultureInfo.InvariantCulture)}|{KeyOf(segment)}");
            }

            // Eğer oynatma listesinde #EXT-X-ENDLIST varsa (VOD) veya tüm parçalar bittiyse tamamla
            if (playlist.HasEndList)
            {
                break;
            }

            // Canlı Yayın (Rolling Window): Yeni segmentlerin sunucuya eklenmesi için hedef süre kadar bekle
            var waitSec = playlist.TargetDuration > 0 ? playlist.TargetDuration : 2.0;
            await Task.Delay(TimeSpan.FromSeconds(Math.Max(1.0, waitSec)), cancellationToken).ConfigureAwait(false);

            // Güncel M3U8 listesini yeniden çek
            try
            {
                playlistContent = await client.GetStringAsync(effectiveUri, cancellationToken).ConfigureAwait(false);
                playlist = HlsPlaylistParser.Parse(playlistContent, effectiveUri);
            }
            catch (Exception) when (!cancellationToken.IsCancellationRequested)
            {
                // Geçici liste çekme hatalarında döngüyü hemen kırma, sonraki adımda tekrar dene
            }
        }

        if (fileOffset == chunk.Range.Start)
        {
            throw new HlsStreamException(HlsStreamFailure.NoSegments);
        }

        // Açık uçlu HLS akışını tamamlandı olarak işaretle
        chunk.CompleteStream(fileOffset - chunk.Range.Start);
    }

    /// <summary>
    /// Parçayı, son yazılan segmentin tam bittiği noktaya getirir ve o segmentin anahtarını döner.
    /// Bu nokta bilinmiyorsa (ör. eski sürümden kalan kayıt) parça sıfırlanır; ofsetten devam etmek
    /// baştaki segmentlerin dosyaya ikinci kez yazılmasına yol açar.
    /// </summary>
    private static string? RestorePosition(Chunk chunk)
    {
        var marker = chunk.ResumeMarker;
        var separator = marker?.IndexOf('|') ?? -1;
        if (separator > 0 &&
            long.TryParse(marker.AsSpan(0, separator), NumberStyles.None, CultureInfo.InvariantCulture, out var offset) &&
            offset >= chunk.Range.Start && offset <= chunk.CurrentOffset)
        {
            chunk.SetOffset(offset);
            return marker![(separator + 1)..];
        }

        chunk.Reset();
        return null;
    }

    private static void MarkAlreadyWritten(
        Chunk chunk,
        HlsPlaylist playlist,
        string lastSegmentKey,
        bool identifyByUrl,
        Func<HlsSegment, string> keyOf,
        HashSet<string> processed)
    {
        var segments = playlist.Segments;
        int lastWritten = -1;
        for (int i = segments.Count - 1; i >= 0 && lastWritten < 0; i--)
        {
            if (keyOf(segments[i]) == lastSegmentKey)
            {
                lastWritten = i;
            }
        }

        for (int i = 0; i <= lastWritten; i++)
        {
            processed.Add(keyOf(segments[i]));
        }

        // Canlı yayında pencere ilerlemiş olabilir; listedekiler yenidir. VOD'da ise liste değişmiştir, baştan al.
        if (lastWritten < 0 && playlist.HasEndList && !identifyByUrl)
        {
            chunk.Reset();
        }
    }

    private async Task<byte[]> FetchAsync(HttpClient client, string url, HlsByteRange? range, CancellationToken cancellationToken)
    {
        byte[] data = [];
        await RetryPolicy.ExecuteAsync(
            async _ =>
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, url);
                if (range != null)
                {
                    request.Headers.Range = new RangeHeaderValue(range.Offset, range.Offset + range.Length - 1);
                }

                try
                {
                    using var response = await client.SendAsync(
                        request, HttpCompletionOption.ResponseContentRead, cancellationToken).ConfigureAwait(false);
                    response.EnsureSuccessStatusCode();
                    data = await response.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);

                    // Sunucu aralığı yok sayıp kaynağın tamamını gönderdiyse istenen bölümü ayır
                    if (range != null && response.StatusCode == HttpStatusCode.OK)
                    {
                        if (data.Length < range.Offset + range.Length)
                        {
                            throw new IOException("Sunucu istenen video bölümünü eksik gönderdi.");
                        }
                        data = data.AsSpan((int)range.Offset, (int)range.Length).ToArray();
                    }
                }
                catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
                {
                    // HttpClient zaman aşımı kullanıcı iptali gibi görünür; indirme "Duraklatıldı" olmasın, yeniden denensin
                    throw new TimeoutException("Video bölümü zamanında indirilemedi.", ex);
                }
            },
            maxRetries: _maxRetries,
            cancellationToken: cancellationToken).ConfigureAwait(false);
        return data;
    }

    private async Task<byte[]> DecryptAsync(
        HttpClient client,
        byte[] data,
        HlsKey? key,
        long sequenceNumber,
        Dictionary<string, byte[]> keyCache,
        CancellationToken cancellationToken)
    {
        if (key == null || data.Length == 0)
        {
            return data;
        }

        if (key.Method != "AES-128" || key.Url == null)
        {
            throw new HlsStreamException(HlsStreamFailure.UnsupportedEncryption);
        }

        if (!keyCache.TryGetValue(key.Url, out var keyBytes))
        {
            keyBytes = await FetchAsync(client, key.Url, null, cancellationToken).ConfigureAwait(false);
            if (keyBytes.Length != 16)
            {
                throw new HlsStreamException(HlsStreamFailure.UnsupportedEncryption);
            }
            keyCache[key.Url] = keyBytes;
        }

        // IV verilmemişse segmentin sıra numarası (128 bit, big-endian) kullanılır
        var iv = key.Iv;
        if (iv == null)
        {
            iv = new byte[16];
            System.Buffers.Binary.BinaryPrimitives.WriteInt64BigEndian(iv.AsSpan(8), sequenceNumber);
        }

        using var aes = Aes.Create();
        aes.Key = keyBytes;
        return aes.DecryptCbc(data, iv, PaddingMode.PKCS7);
    }
}
