using Akinci.Application.DTOs;
using Akinci.Application.UnitTests.Fakes;
using Akinci.Application.Exceptions;
using Akinci.Application.UseCases.StartDownload;
using Akinci.Application.UseCases.UpdateDownloadUrl;
using Akinci.Domain.Entities;
using Akinci.Domain.Enums;
using Akinci.Domain.Exceptions;
using Akinci.Domain.ValueObjects;
using Xunit;

namespace Akinci.Application.UnitTests.UseCases;

public class UpdateDownloadUrlCommandHandlerTests
{
    private readonly InMemoryDownloadRepository _repository = new();
    private readonly FakeHttpMetadataService _metadataService = new();

    private DownloadTask CreateTestTask(long totalBytes = 1000)
    {
        return DownloadTask.Create(
            DownloadUrl.Create("https://example.com/expired-link.zip"),
            @"C:\Downloads\expired-link.zip",
            totalBytes: totalBytes,
            supportsRangeRequests: true);
    }

    [Fact]
    public async Task HandleAsync_ValidUrl_UpdatesUrlAndPersists()
    {
        var task = CreateTestTask();
        await _repository.AddAsync(task);

        var handler = new UpdateDownloadUrlCommandHandler(_repository);
        var command = new UpdateDownloadUrlCommand(
            task.Id,
            "https://example.com/refreshed-link.zip");

        var updated = await handler.HandleAsync(command);

        Assert.Equal("https://example.com/refreshed-link.zip", updated.Url.Value);

        var fromRepo = await _repository.GetByIdAsync(task.Id);
        Assert.NotNull(fromRepo);
        Assert.Equal("https://example.com/refreshed-link.zip", fromRepo.Url.Value);
    }

    [Fact]
    public async Task HandleAsync_TaskNotFound_ThrowsDomainException()
    {
        var handler = new UpdateDownloadUrlCommandHandler(_repository);
        var command = new UpdateDownloadUrlCommand(
            Guid.NewGuid(),
            "https://example.com/test.zip");

        await Assert.ThrowsAsync<DomainException>(() => handler.HandleAsync(command));
    }

    [Fact]
    public async Task HandleAsync_WhenTaskWasFailed_ResetsStatusToPausedAndClearsFailureReason()
    {
        var task = CreateTestTask();
        task.Fail("HTTP 403 Forbidden");
        await _repository.AddAsync(task);

        var handler = new UpdateDownloadUrlCommandHandler(_repository);
        var command = new UpdateDownloadUrlCommand(
            task.Id,
            "https://example.com/fresh-token.zip");

        var updated = await handler.HandleAsync(command);

        Assert.Equal(DownloadStatus.Paused, updated.Status);
        Assert.Null(updated.FailureReason);
    }

    [Fact]
    public async Task HandleAsync_ValidateWithServer_WhenSizeMatches_Succeeds()
    {
        var task = CreateTestTask(totalBytes: 1000);
        await _repository.AddAsync(task);

        _metadataService.MetadataToReturn = new FileMetadataDto(
            ContentLength: 1000,
            SupportsRangeRequests: true,
            SuggestedFileName: "refreshed.zip",
            ETag: null,
            ContentType: "application/zip");

        var handler = new UpdateDownloadUrlCommandHandler(_repository, _metadataService);
        var command = new UpdateDownloadUrlCommand(
            task.Id,
            "https://example.com/refreshed.zip",
            ValidateWithServer: true);

        var updated = await handler.HandleAsync(command);

        Assert.Equal("https://example.com/refreshed.zip", updated.Url.Value);
    }

    [Fact]
    public async Task HandleAsync_ValidateWithServer_WhenSizeDiffers_ThrowsDomainException()
    {
        var task = CreateTestTask(totalBytes: 1000);
        await _repository.AddAsync(task);

        _metadataService.MetadataToReturn = new FileMetadataDto(
            ContentLength: 2000, // Different size!
            SupportsRangeRequests: true,
            SuggestedFileName: "different-file.zip",
            ETag: null,
            ContentType: "application/zip");

        var handler = new UpdateDownloadUrlCommandHandler(_repository, _metadataService);
        var command = new UpdateDownloadUrlCommand(
            task.Id,
            "https://example.com/different-file.zip",
            ValidateWithServer: true);

        var ex = await Assert.ThrowsAsync<DifferentFileException>(() => handler.HandleAsync(command));
        Assert.Equal((1000, 2000), (ex.ExpectedBytes, ex.ActualBytes));
        Assert.Equal("https://example.com/expired-link.zip", task.Url.Value);
    }

    [Fact]
    public async Task HandleAsync_ValidateWithServer_WhenLinkIsAWebPage_KeepsTheOldLink()
    {
        var task = CreateTestTask();
        await _repository.AddAsync(task);
        _metadataService.MetadataToReturn = new FileMetadataDto(null, false, null, null, "text/html; charset=utf-8");

        var handler = new UpdateDownloadUrlCommandHandler(_repository, _metadataService);
        await Assert.ThrowsAsync<HtmlInsteadOfFileException>(() => handler.HandleAsync(
            new UpdateDownloadUrlCommand(task.Id, "https://example.com/login", ValidateWithServer: true)));

        Assert.Equal("https://example.com/expired-link.zip", task.Url.Value);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RefreshedLink_KeepsTheDownloadedPart_EvenIfTheNewServerUsesAnotherETag(bool validateWithServer)
    {
        var task = CreateTestTask();
        task.SetRemoteVersion("\"eski\"", DateTimeOffset.UnixEpoch);
        task.InitializeChunks(2);
        task.Chunks[0].AdvanceOffset(500);
        await _repository.AddAsync(task);
        var storage = new FakeFileStorageService { Files = { [task.DestinationFilePath] = new byte[1000] } };
        _metadataService.MetadataToReturn = new FileMetadataDto(1000, true, null, "\"yeni\"", "application/zip", DateTimeOffset.UnixEpoch.AddDays(1));

        await new UpdateDownloadUrlCommandHandler(_repository, _metadataService).HandleAsync(
            new UpdateDownloadUrlCommand(task.Id, "https://mirror.example.com/file.zip", ValidateWithServer: validateWithServer));
        await new StartDownloadCommandHandler(_repository, new FakeChunkDownloader { FillByte = 0xBB }, storage, metadataService: _metadataService)
            .HandleAsync(new StartDownloadCommand(task.Id));

        Assert.Equal(DownloadStatus.Completed, task.Status);
        Assert.Equal("\"yeni\"", task.ETag); // sonraki duraklatmada dosyanın değişip değişmediği yeni sunucuya göre anlaşılır
        Assert.Equal(0x00, storage.Files[task.DestinationFilePath][0]);
        Assert.Equal(0xBB, storage.Files[task.DestinationFilePath][999]);
    }
}
