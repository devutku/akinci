using System.Security.Cryptography;
using System.Text;
using Akinci.Application.Exceptions;
using Akinci.Domain.Entities;
using Akinci.Domain.ValueObjects;
using Akinci.Infrastructure.Hls;
using Xunit;

namespace Akinci.Infrastructure.IntegrationTests;

public class HlsReliabilityIntegrationTests : IDisposable
{
    private static readonly byte[] Key = Encoding.ASCII.GetBytes("0123456789abcdef");
    private readonly Dictionary<string, byte[]> _files = new();
    private readonly LocalTestServer _server;
    private readonly MemoryStream _output = new();

    public HlsReliabilityIntegrationTests()
    {
        _server = new LocalTestServer(async context =>
        {
            if (!_files.TryGetValue(context.Request.Url!.AbsolutePath.TrimStart('/'), out var body))
            {
                context.Response.StatusCode = 404;
                return;
            }
            await context.Response.OutputStream.WriteAsync(body);
        });
        for (int i = 0; i < 4; i++)
        {
            _files[$"s{i}.ts"] = Encoding.ASCII.GetBytes($"<segment{i}>");
        }
    }

    public void Dispose() => _server.Dispose();

    private static Chunk NewChunk() => new(Guid.NewGuid(), 0, new ByteRange(0, long.MaxValue - 1));

    private async Task<string> DownloadAsync(string playlist, Chunk chunk, int cancelAfterWrites = int.MaxValue)
    {
        _files["index.m3u8"] = Encoding.UTF8.GetBytes(playlist);
        using var cts = new CancellationTokenSource();
        int writes = 0;
        try
        {
            await new HlsChunkDownloader().DownloadChunkAsync(DownloadUrl.Create(_server.Url + "index.m3u8"), chunk, (offset, data, _) =>
            {
                _output.Position = offset;
                _output.Write(data.Span);
                chunk.AdvanceOffset(data.Length);
                if (++writes == cancelAfterWrites) cts.Cancel();
                return Task.CompletedTask;
            }, cancellationToken: cts.Token);
        }
        catch (OperationCanceledException) when (cts.IsCancellationRequested)
        {
        }
        return Encoding.ASCII.GetString(_output.ToArray());
    }

    private static string Vod(string header, Func<int, string> segment) =>
        "#EXTM3U\n#EXT-X-TARGETDURATION:2\n" + header + string.Concat(Enumerable.Range(0, 4).Select(segment)) + "#EXT-X-ENDLIST\n";

    private const string All = "<segment0><segment1><segment2><segment3>";

    [Fact]
    public async Task PauseAndResume_DoesNotRepeatSegments()
    {
        var playlist = Vod("", i => $"#EXTINF:2,\ns{i}.ts\n");
        var chunk = NewChunk();
        Assert.Equal("<segment0><segment1>", await DownloadAsync(playlist, chunk, cancelAfterWrites: 2));
        Assert.False(chunk.IsCompleted);

        // Uygulama kapanıp açılmış gibi: parça kaydedilen değerlerden yeniden kurulur
        var restored = new Chunk(chunk.Id, chunk.DownloadTaskId, 0, chunk.Range, chunk.CurrentOffset, chunk.ResumeMarker);
        Assert.Equal(All, await DownloadAsync(playlist, restored));
        Assert.True(restored.IsCompleted);
    }

    [Fact]
    public async Task Resume_WithoutMarker_StartsOver()
    {
        var chunk = new Chunk(Guid.NewGuid(), Guid.NewGuid(), 0, new ByteRange(0, long.MaxValue - 1), 20);

        Assert.Equal(All, await DownloadAsync(Vod("", i => $"#EXTINF:2,\ns{i}.ts\n"), chunk));
    }

    [Fact]
    public async Task TagsBetweenExtinfAndUrl_DoNotDropSegments() =>
        Assert.Equal(All, await DownloadAsync(
            Vod("", i => $"#EXTINF:2,\n#EXT-X-PROGRAM-DATE-TIME:2026-01-01T00:00:0{i}Z\ns{i}.ts\n"), NewChunk()));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Aes128Segments_AreDecrypted(bool explicitIv)
    {
        _files["k.key"] = Key;
        for (int i = 0; i < 4; i++)
        {
            var iv = new byte[16];
            iv[15] = explicitIv ? (byte)0x2A : (byte)(7 + i); // IV yoksa medya sıra numarası
            using var aes = Aes.Create();
            aes.Key = Key;
            _files[$"e{i}.ts"] = aes.EncryptCbc(_files[$"s{i}.ts"], iv);
        }
        var ivAttribute = explicitIv ? ",IV=0x0000000000000000000000000000002A" : "";

        Assert.Equal(All, await DownloadAsync(
            Vod($"#EXT-X-MEDIA-SEQUENCE:7\n#EXT-X-KEY:METHOD=AES-128,URI=\"k.key\"{ivAttribute}\n", i => $"#EXTINF:2,\ne{i}.ts\n"),
            NewChunk()));
    }

    [Fact]
    public async Task UnsupportedEncryption_FailsInsteadOfSavingGarbage()
    {
        var ex = await Assert.ThrowsAsync<HlsStreamException>(() => DownloadAsync(
            Vod("#EXT-X-KEY:METHOD=SAMPLE-AES,URI=\"skd://drm\"\n", i => $"#EXTINF:2,\ns{i}.ts\n"), NewChunk()));

        Assert.Equal(HlsStreamFailure.UnsupportedEncryption, ex.Failure);
    }

    [Fact]
    public async Task InitSectionAndByteRanges_AreAssembled()
    {
        _files["init.mp4"] = Encoding.ASCII.GetBytes("<init>");
        _files["all.m4s"] = Encoding.ASCII.GetBytes(All);

        Assert.Equal("<init>" + All, await DownloadAsync(
            Vod("#EXT-X-MAP:URI=\"init.mp4\"\n", i => $"#EXTINF:2,\n#EXT-X-BYTERANGE:10{(i == 0 ? "@0" : "")}\nall.m4s\n"), NewChunk()));
    }

    [Fact]
    public async Task EmptyPlaylist_Fails() =>
        await Assert.ThrowsAsync<HlsStreamException>(() => DownloadAsync("#EXTM3U\n#EXT-X-ENDLIST\n", NewChunk()));
}
