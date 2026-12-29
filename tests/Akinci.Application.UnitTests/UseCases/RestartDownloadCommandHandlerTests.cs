using Akinci.Application.DTOs;
using Akinci.Application.Exceptions;
using Akinci.Application.Ports;
using Akinci.Application.UnitTests.Fakes;
using Akinci.Application.UseCases.RestartDownload;
using Akinci.Application.UseCases.StartDownload;
using Akinci.Domain.Entities;
using Akinci.Domain.Enums;
using Akinci.Domain.ValueObjects;
using Xunit;

namespace Akinci.Application.UnitTests.UseCases;

public class RestartDownloadCommandHandlerTests
{
    private const string FilePath = "film.mp4";
    private readonly InMemoryDownloadRepository _repository = new();
    private readonly FakeFileStorageService _storage = new();
    private readonly FakeHttpMetadataService _metadata = new();
    private readonly FakeChunkDownloader _downloader = new();

    private async Task<DownloadTask> AddTaskAsync(long size)
    {
        var task = DownloadTask.Create(DownloadUrl.Create("https://example.com/film.mp4"), FilePath, size, true);
        task.SetRemoteVersion("\"v1\"", null);
        task.InitializeChunks(4);
        _storage.Files[FilePath] = new byte[size];
        await _repository.AddAsync(task);
        return task;
    }

    [Fact]
    public async Task Restart_CompletedDownload_DownloadsFileAgain()
    {
        var task = await AddTaskAsync(1000);
        var start = new StartDownloadCommandHandler(_repository, _downloader, _storage);
        await start.HandleAsync(new StartDownloadCommand(task.Id));
        Assert.Equal(DownloadStatus.Completed, task.Status);

        _metadata.MetadataToReturn = new FileMetadataDto(1500, true, null, "\"v2\"", null);
        _downloader.FillByte = 0xBB;
        await new RestartDownloadCommandHandler(_metadata, _repository, _storage).HandleAsync(new RestartDownloadCommand(task.Id));
        Assert.Equal(DownloadStatus.Pending, task.Status);

        await start.HandleAsync(new StartDownloadCommand(task.Id));

        Assert.Equal(DownloadStatus.Completed, task.Status);
        Assert.Equal(1500, _storage.Files[FilePath].Length);
        Assert.All(_storage.Files[FilePath], b => Assert.Equal(0xBB, b));
    }

    [Fact]
    public async Task Restart_WhenServerUnavailable_KeepsExistingFile()
    {
        var task = await AddTaskAsync(1000);
        var handler = new RestartDownloadCommandHandler(new UnavailableMetadataService(), _repository, _storage);

        await Assert.ThrowsAsync<HttpRequestException>(() => handler.HandleAsync(new RestartDownloadCommand(task.Id)));

        Assert.True(_storage.FileExists(FilePath));
    }

    [Theory]
    [InlineData("\"v2\"", 0xBB)] // dosya değişmiş: baştan
    [InlineData("\"v1\"", 0x00)] // aynı dosya: inmiş kısma dokunulmaz
    public async Task Resume_StartsOverOnlyWhenRemoteFileChanged(string currentETag, int expectedFirstByte)
    {
        var task = await AddTaskAsync(1000);
        task.Chunks[0].AdvanceOffset(task.Chunks[0].Range.TotalBytes);
        _metadata.MetadataToReturn = new FileMetadataDto(1000, true, null, currentETag, null);
        _downloader.FillByte = 0xBB;

        await new StartDownloadCommandHandler(_repository, _downloader, _storage, metadataService: _metadata)
            .HandleAsync(new StartDownloadCommand(task.Id));

        Assert.Equal(DownloadStatus.Completed, task.Status);
        Assert.Equal((byte)expectedFirstByte, _storage.Files[FilePath][0]);
        Assert.Equal(0xBB, _storage.Files[FilePath][999]);
    }

    /// <summary>Süresi dolan bağlantı 200 ile bir giriş sayfası döndürür; ne inen kısım ne de bitmiş dosya bunun için silinir.</summary>
    [Fact]
    public async Task ExpiredLinkReturningAWebPage_LosesNothing()
    {
        var task = await AddTaskAsync(1000);
        task.Chunks[0].AdvanceOffset(task.Chunks[0].Range.TotalBytes);
        _metadata.MetadataToReturn = new FileMetadataDto(300, false, null, null, "text/html");
        _downloader.SimulateFailure = true;

        await Assert.ThrowsAsync<HttpRequestException>(() => new StartDownloadCommandHandler(_repository, _downloader, _storage, metadataService: _metadata)
            .HandleAsync(new StartDownloadCommand(task.Id)));
        await Assert.ThrowsAsync<HtmlInsteadOfFileException>(() => new RestartDownloadCommandHandler(_metadata, _repository, _storage)
            .HandleAsync(new RestartDownloadCommand(task.Id)));

        Assert.Equal(1000, task.TotalBytes);
        Assert.Equal(250, task.DownloadedBytes);
        Assert.True(_storage.FileExists(FilePath));
    }

    [Fact]
    public async Task Restart_OpensAtMostTheGivenNumberOfConnections()
    {
        var task = await AddTaskAsync(1000);
        _metadata.MetadataToReturn = new FileMetadataDto(1000, true, null, null, null);

        await new RestartDownloadCommandHandler(_metadata, _repository, _storage)
            .HandleAsync(new RestartDownloadCommand(task.Id, MaxConnections: 2));

        Assert.Equal(2, task.Chunks.Count);
    }

    [Fact]
    public void IsRemoteFileChanged_MirrorWithDifferentETagButSameDate_IsNotAChange()
    {
        var date = DateTimeOffset.UnixEpoch;
        var task = DownloadTask.Create(DownloadUrl.Create("https://example.com/a"), "a", 10, true);
        task.SetRemoteVersion("\"a\"", date);

        Assert.False(task.IsRemoteFileChanged(10, "\"b\"", date));
        Assert.True(task.IsRemoteFileChanged(10, "\"b\"", date.AddDays(1)));
        Assert.True(task.IsRemoteFileChanged(11, "\"a\"", date));
    }

    private sealed class UnavailableMetadataService : IHttpMetadataService
    {
        public Task<FileMetadataDto> GetMetadataAsync(DownloadUrl url, DownloadCredentials? credentials = null, CancellationToken cancellationToken = default) =>
            throw new HttpRequestException("404");
    }
}
