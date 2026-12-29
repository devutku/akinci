using Akinci.Application.DTOs;
using Akinci.Application.UnitTests.Fakes;
using Akinci.Application.UseCases.CreateDownload;
using Akinci.Domain.Enums;
using Akinci.Domain.Exceptions;
using Xunit;

namespace Akinci.Application.UnitTests.UseCases;

public class CreateDownloadCommandHandlerTests
{
    private static readonly string DownloadDir = Path.Combine(Path.GetTempPath(), "Downloads");

    private readonly InMemoryDownloadRepository _repository = new();
    private readonly FakeHttpMetadataService _metadataService = new();
    private readonly FakeFileStorageService _fileStorage = new();

    [Fact]
    public async Task HandleAsync_ValidCommand_CreatesTaskWithChunksAndPreAllocates()
    {
        _metadataService.MetadataToReturn = new FileMetadataDto(
            ContentLength: 1000,
            SupportsRangeRequests: true,
            SuggestedFileName: "archive.zip",
            ETag: "\"abc\"",
            ContentType: "application/zip");

        var handler = new CreateDownloadCommandHandler(_metadataService, _repository, _fileStorage);
        var command = new CreateDownloadCommand(
            Url: "https://example.com/archive.zip",
            DestinationDirectory: DownloadDir,
            RequestedConnections: 4);

        var task = await handler.HandleAsync(command);

        Assert.NotNull(task);
        Assert.Equal(DownloadStatus.Pending, task.Status);
        Assert.Equal(Path.Combine(DownloadDir, "archive.zip"), task.DestinationFilePath);
        Assert.Equal(1000, task.TotalBytes);
        Assert.Equal(4, task.Chunks.Count);

        // Pre-allocation check
        Assert.Contains(task.DestinationFilePath, _fileStorage.PreAllocatedFiles);

        // Repository check
        var savedTask = await _repository.GetByIdAsync(task.Id);
        Assert.NotNull(savedTask);
    }

    [Fact]
    public async Task HandleAsync_WithCustomFileName_OverridesServerSuggestedName()
    {
        _metadataService.MetadataToReturn = new FileMetadataDto(
            ContentLength: 500,
            SupportsRangeRequests: true,
            SuggestedFileName: "server-suggested.bin",
            ETag: null,
            ContentType: null);

        var handler = new CreateDownloadCommandHandler(_metadataService, _repository, _fileStorage);
        var command = new CreateDownloadCommand(
            Url: "https://example.com/file",
            DestinationDirectory: DownloadDir,
            RequestedConnections: 2,
            CustomFileName: "custom_name.iso");

        var task = await handler.HandleAsync(command);

        Assert.Equal(Path.Combine(DownloadDir, "custom_name.iso"), task.DestinationFilePath);
    }

    [Fact]
    public async Task HandleAsync_WhenRangeNotSupported_CreatesSingleChunk()
    {
        _metadataService.MetadataToReturn = new FileMetadataDto(
            ContentLength: 2048,
            SupportsRangeRequests: false,
            SuggestedFileName: "stream.mp4",
            ETag: null,
            ContentType: "video/mp4");

        var handler = new CreateDownloadCommandHandler(_metadataService, _repository, _fileStorage);
        var command = new CreateDownloadCommand(
            Url: "https://example.com/stream.mp4",
            DestinationDirectory: DownloadDir,
            RequestedConnections: 8);

        var task = await handler.HandleAsync(command);

        Assert.Single(task.Chunks);
        Assert.Equal(0, task.Chunks[0].Range.Start);
        Assert.Equal(2047, task.Chunks[0].Range.End);
    }

    [Fact]
    public async Task HandleAsync_WhenFileAlreadyExists_GeneratesUniqueNumberedFileName()
    {
        _fileStorage.Files[Path.Combine(DownloadDir, "document.pdf")] = new byte[100];

        _metadataService.MetadataToReturn = new FileMetadataDto(
            ContentLength: 500,
            SupportsRangeRequests: true,
            SuggestedFileName: "document.pdf",
            ETag: null,
            ContentType: "application/pdf");

        var handler = new CreateDownloadCommandHandler(_metadataService, _repository, _fileStorage);
        var command = new CreateDownloadCommand(
            Url: "https://example.com/document.pdf",
            DestinationDirectory: DownloadDir,
            RequestedConnections: 2);

        var task = await handler.HandleAsync(command);

        Assert.Equal(Path.Combine(DownloadDir, "document (1).pdf"), task.DestinationFilePath);
    }

    [Theory]
    [InlineData(100, false)] // İlk dosyanın 900 baytı daha yazılacak: 2000 - 900 = 1100
    [InlineData(1000, true)]
    public async Task HandleAsync_CountsTheUnwrittenPartOfUnfinishedDownloads(long writtenOfFirst, bool fits)
    {
        _fileStorage.AvailableFreeSpace = 2000;
        _fileStorage.AllocatedSize = writtenOfFirst;
        var handler = new CreateDownloadCommandHandler(_metadataService, _repository, _fileStorage);
        CreateDownloadCommand Command(string name) => new($"https://example.com/{name}", @"C:\Downloads", RequestedConnections: 2, CustomFileName: name);

        _metadataService.MetadataToReturn = _metadataService.MetadataToReturn with { ContentLength = 1000 };
        await handler.HandleAsync(Command("ilk.bin"));
        _metadataService.MetadataToReturn = _metadataService.MetadataToReturn with { ContentLength = 1500 };

        if (fits) await handler.HandleAsync(Command("ikinci.bin"));
        else await Assert.ThrowsAsync<InsufficientDiskSpaceException>(() => handler.HandleAsync(Command("ikinci.bin")));
    }

    [Fact]
    public async Task HandleAsync_WhenDiskSpaceInsufficient_ThrowsDomainException()
    {
        _fileStorage.AvailableFreeSpace = 500; // Sadece 500 bayt boş alan var

        _metadataService.MetadataToReturn = new FileMetadataDto(
            ContentLength: 2000, // 2000 bayt gerekli
            SupportsRangeRequests: true,
            SuggestedFileName: "large-file.bin",
            ETag: null,
            ContentType: "application/octet-stream");

        var handler = new CreateDownloadCommandHandler(_metadataService, _repository, _fileStorage);
        var command = new CreateDownloadCommand(
            Url: "https://example.com/large-file.bin",
            DestinationDirectory: DownloadDir,
            RequestedConnections: 2);

        var ex = await Assert.ThrowsAsync<Akinci.Domain.Exceptions.InsufficientDiskSpaceException>(() => handler.HandleAsync(command));
        Assert.Contains("yetersiz disk alanı", ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(2000, ex.RequiredBytes);
        Assert.Equal(500, ex.AvailableBytes);
    }

    [Theory]
    [InlineData("../../escaped.exe", "escaped.exe")]
    [InlineData(@"..\..\Startup\evil.exe", "evil.exe")]
    [InlineData("/etc/cron.d/job", "job")]
    [InlineData(@"C:\Windows\evil.dll", "evil.dll")]
    [InlineData("..", "download.bin")]
    public async Task HandleAsync_ServerSuppliedPath_StaysInsideDownloadDirectory(string serverName, string expected)
    {
        _metadataService.MetadataToReturn = new FileMetadataDto(100, true, serverName, null, null);
        var handler = new CreateDownloadCommandHandler(_metadataService, _repository, _fileStorage);

        var task = await handler.HandleAsync(new CreateDownloadCommand("https://example.com/x", DownloadDir));

        Assert.Equal(Path.Combine(DownloadDir, expected), task.DestinationFilePath);
    }

    [Fact]
    public async Task HandleAsync_UnknownSize_ReservesNameSoSecondDownloadGetsItsOwnFile()
    {
        _metadataService.MetadataToReturn = new FileMetadataDto(null, false, "index.ts", null, null);
        var handler = new CreateDownloadCommandHandler(_metadataService, _repository, _fileStorage);

        var first = await handler.HandleAsync(new CreateDownloadCommand("https://example.com/a", DownloadDir));
        var second = await handler.HandleAsync(new CreateDownloadCommand("https://example.com/b", DownloadDir));

        Assert.NotEqual(first.DestinationFilePath, second.DestinationFilePath);
    }
}
