using System.Net;
using System.Security.Cryptography;
using Akinci.Domain.Entities;
using Akinci.Domain.ValueObjects;
using Akinci.Infrastructure.Http;
using Akinci.Infrastructure.Persistence;
using Xunit;

namespace Akinci.Infrastructure.IntegrationTests;

public class ConnectionLossIntegrationTests
{
    private readonly byte[] _payload = RandomNumberGenerator.GetBytes(400_000);

    private static async Task<byte[]> DownloadAsync(string url, Chunk chunk, HttpChunkDownloader downloader)
    {
        using var file = new MemoryStream();
        await downloader.DownloadChunkAsync(DownloadUrl.Create(url), chunk, (offset, data, _) =>
        {
            file.Position = offset;
            file.Write(data.Span);
            chunk.AdvanceOffset(data.Length);
            return Task.CompletedTask;
        });
        return file.ToArray();
    }

    [Fact]
    public async Task ServerWithoutRangeSupport_ConnectionDrops_StartsOverAndCompletes()
    {
        int requests = 0;
        using var server = new LocalTestServer(async context =>
        {
            context.Response.ContentLength64 = _payload.Length;
            if (Interlocked.Increment(ref requests) == 1)
            {
                await context.Response.OutputStream.WriteAsync(_payload.AsMemory(0, 150_000));
                await context.Response.OutputStream.FlushAsync();
                await Task.Delay(200);
                throw new IOException("bağlantı koptu");
            }
            await context.Response.OutputStream.WriteAsync(_payload);
        });
        var chunk = new Chunk(Guid.NewGuid(), 0, new ByteRange(0, _payload.Length - 1));

        var result = await DownloadAsync(server.Url + "a.zip", chunk, new HttpChunkDownloader());

        Assert.Equal(2, requests);
        Assert.Equal(_payload, result);
    }

    [Fact]
    public async Task ServerStopsSendingData_ReconnectsFromSameOffset()
    {
        int requests = 0;
        using var server = new LocalTestServer(async context =>
        {
            var start = int.Parse(context.Request.Headers["Range"]!["bytes=".Length..].Split('-')[0]);
            context.Response.StatusCode = (int)HttpStatusCode.PartialContent;
            context.Response.Headers.Add("Content-Range", $"bytes {start}-{_payload.Length - 1}/{_payload.Length}");
            context.Response.ContentLength64 = _payload.Length - start;
            if (Interlocked.Increment(ref requests) == 1)
            {
                await context.Response.OutputStream.WriteAsync(_payload.AsMemory(0, 150_000));
                await context.Response.OutputStream.FlushAsync();
                await Task.Delay(TimeSpan.FromSeconds(30));
            }
            await context.Response.OutputStream.WriteAsync(_payload.AsMemory(start));
        });
        var chunk = new Chunk(Guid.NewGuid(), 0, new ByteRange(0, _payload.Length - 1));

        var result = await DownloadAsync(
            server.Url + "a.zip", chunk, new HttpChunkDownloader(stallTimeout: TimeSpan.FromSeconds(1)))
            .WaitAsync(TimeSpan.FromSeconds(20));

        Assert.Equal(2, requests);
        Assert.Equal(_payload, result);
    }

    [Fact]
    public async Task ServerNeverResponds_FailsWithTimeoutInsteadOfLookingPaused()
    {
        using var server = new LocalTestServer(_ => Task.Delay(TimeSpan.FromSeconds(30)));
        var chunk = new Chunk(Guid.NewGuid(), 0, new ByteRange(0, 99));

        await Assert.ThrowsAsync<TimeoutException>(() => DownloadAsync(
            server.Url + "a.zip", chunk, new HttpChunkDownloader(maxRetries: 0, stallTimeout: TimeSpan.FromMilliseconds(300))));
    }

    [Fact]
    public async Task Repository_StartOver_ReplacesOldChunksAndKeepsRemoteVersion()
    {
        var dir = Directory.CreateTempSubdirectory("Akinci_StartOver_");
        try
        {
            var repository = new SqliteDownloadRepository(Path.Combine(dir.FullName, "downloads.db"));
            var task = DownloadTask.Create(DownloadUrl.Create("https://example.com/a"), "a", 1000, true);
            task.InitializeChunks(4);
            await repository.AddAsync(task);

            var modified = new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);
            task.StartOver(600, true, "\"v2\"", modified, 2);
            task.Chunks[0].SetResumeMarker("10|x");
            await repository.UpdateAsync(task);

            var loaded = (await repository.GetByIdAsync(task.Id))!;
            Assert.Equal(2, loaded.Chunks.Count);
            Assert.Equal(0, loaded.DownloadedBytes);
            Assert.Equal("\"v2\"", loaded.ETag);
            Assert.Equal(modified, loaded.LastModified);
            Assert.Equal("10|x", loaded.Chunks[0].ResumeMarker);
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            dir.Delete(recursive: true);
        }
    }
}
