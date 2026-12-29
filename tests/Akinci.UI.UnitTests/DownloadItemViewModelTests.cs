using System.Net;
using Akinci.Application.DTOs;
using Akinci.Application.Ports;
using Akinci.Application.UseCases.PauseDownload;
using Akinci.Application.UseCases.RecoverInterruptedDownloads;
using Akinci.Application.UseCases.RestartDownload;
using Akinci.Application.UseCases.ResumeDownload;
using Akinci.Application.UseCases.StartDownload;
using Akinci.Application.UseCases.UpdateDownloadUrl;
using Akinci.Domain.Entities;
using Akinci.Domain.Enums;
using Akinci.Domain.ValueObjects;
using Akinci.Infrastructure.Persistence;
using Akinci.Infrastructure.Storage;
using Akinci.UI.Localization;
using Akinci.UI.Services;
using Akinci.UI.ViewModels;
using Akinci.UI.Views;
using AppNotificationType = Akinci.Application.Ports.NotificationType;

namespace Akinci.UI.UnitTests;

/// <summary>
/// Satırdaki düğmeler, motor hemen duramasa bile çalışmalı. Diskin takılması gerçek hayatta büyük dosyada olur:
/// Windows ileri bir ofsete ilk yazmada aradaki boşluğu sıfırlar ve bu iş iptal edilemez.
/// </summary>
[Collection(AvaloniaCollection.Name)]
public sealed class DownloadItemViewModelTests : IDisposable
{
    private const int Size = 400_000;

    private readonly string _directory = Directory.CreateTempSubdirectory("Akinci_UI_").FullName;
    private readonly StuckableStorage _storage = new();
    private readonly SlowDownloader _downloader = new();
    private readonly RecordingNotifications _notifications = new();
    private readonly SqliteDownloadRepository _repository;

    public DownloadItemViewModelTests() => _repository = new SqliteDownloadRepository(Path.Combine(_directory, "test.db"));

    [Fact]
    public async Task Resume_WorksWhenPressedBeforeTheEngineHasStopped()
    {
        var item = await StartStuckAsync();

        var pause = item.PauseAsync();
        Assert.True(item.ContinueCommand.CanExecute(null));
        item.ContinueCommand.Execute(null);
        _storage.Release();
        await pause;
        await Task.Delay(300);

        Assert.Equal(DownloadStatus.Downloading, item.Status);
        Assert.Equal(DownloadStatus.Downloading, (await _repository.GetByIdAsync(item.Id))!.Status);
        Assert.Equal(1, _downloader.Running);

        _downloader.Delay = TimeSpan.Zero;
        await Until(() => item.IsCompleted);
        Assert.Equal(Size, new FileInfo(item.DestinationFilePath).Length);
    }

    [Fact]
    public async Task ContinueButton_IsEnabledAfterASecondPause()
    {
        var item = await StartStuckAsync();
        _storage.Release();
        await item.PauseAsync();
        item.ContinueCommand.Execute(null);
        await Until(() => _downloader.Running == 1);
        _storage.Block();
        await Until(() => _storage.IsStuck);

        _ = item.PauseAsync();

        Assert.True(item.CanResume);
        Assert.True(item.ContinueCommand.CanExecute(null));
        _storage.Release();
    }

    [Fact]
    public async Task Continue_WorksWhenAkinciWasClosedDuringTheDownload()
    {
        var task = (await CreateAsync()).Task;
        task.Start();
        await _repository.UpdateAsync(task);

        await new RecoverInterruptedDownloadsCommandHandler(_repository).HandleAsync();
        var reopened = CreateItem((await _repository.GetByIdAsync(task.Id))!);
        Assert.Equal(DownloadStatus.Paused, reopened.Status);
        _downloader.Delay = TimeSpan.Zero;
        reopened.ContinueCommand.Execute(null);

        await Until(() => reopened.IsCompleted);
    }

    [Fact]
    public async Task Pause_ShowsItselfAtOnceAndIsSavedWhenTheEngineStops()
    {
        var item = await StartStuckAsync();

        var pause = item.PauseAsync();
        Assert.False(pause.IsCompleted);
        Assert.Equal(Strings.StatusPaused, item.StatusText);
        Assert.False(item.CanPause);

        _storage.Release();
        await pause;
        Assert.True(item.CanResume);
        Assert.Equal(DownloadStatus.Paused, (await _repository.GetByIdAsync(item.Id))!.Status);
    }

    [Fact]
    public async Task FinishedDownload_ShowsNotification()
    {
        var item = await CreateFinishedAsync();

        Assert.Contains(_notifications.Shown, n => n.Title == Strings.DownloadFinished(item.FileName));
    }

    [Fact]
    public async Task Restart_DownloadsAFinishedFileAgainAfterReopening()
    {
        var item = await CreateFinishedAsync();
        var reopened = CreateItem((await _repository.GetByIdAsync(item.Id))!);
        _downloader.Fill = 0xBB;

        await reopened.RestartAsync();
        await Until(() => reopened.IsCompleted);

        Assert.All(await File.ReadAllBytesAsync(item.DestinationFilePath), b => Assert.Equal(0xBB, b));
    }

    [Fact]
    public async Task Restart_WithADeadLinkKeepsTheFileAndTheRow()
    {
        var item = await CreateFinishedAsync();
        _downloader.IsDead = true;

        await item.RestartAsync();

        Assert.True(item.IsCompleted);
        Assert.Equal(Size, new FileInfo(item.DestinationFilePath).Length);
        Assert.Contains(_notifications.Shown, n => n.Title == Strings.RestartFailed(item.FileName));
    }

    [Fact]
    public async Task Restart_WorksWhileTheFileIsDownloading()
    {
        var item = await StartStuckAsync();
        _downloader.Fill = 0xBB;

        var restart = item.RestartAsync();
        _storage.Release();
        await restart;
        _downloader.Delay = TimeSpan.Zero;
        await Until(() => item.IsCompleted);

        Assert.Equal(0, _downloader.Running);
        Assert.All(await File.ReadAllBytesAsync(item.DestinationFilePath), b => Assert.Equal(0xBB, b));
    }

    [Theory]
    [InlineData("https://example.com/giris", "text/html", Size)]
    [InlineData("https://example.com/baska.iso", null, Size + 1L)]
    public async Task RefreshLink_RejectsALinkThatIsNotTheSameFile(string newLink, string? contentType, long size)
    {
        var item = await StartStuckAsync();
        _storage.Release();
        await Until(() => _downloader.Blocks >= 3);
        await item.PauseAsync();
        long downloaded = item.Task.DownloadedBytes;
        _downloader.Metadata = new FileMetadataDto(size, true, null, null, contentType);
        item.RequestRefreshUrlHandler = _ => Task.FromResult<string?>(newLink);

        await item.RefreshUrlAsync();

        Assert.True(item.IsPaused);
        Assert.Equal("https://example.com/buyuk.iso", item.Url);
        Assert.Equal(downloaded, (await _repository.GetByIdAsync(item.Id))!.DownloadedBytes);
        Assert.Contains(_notifications.Shown, n => n.Title == Strings.LinkRefreshFailed);
    }

    [Fact]
    public async Task RefreshLink_ContinuesFromWhereItStopped()
    {
        var item = await StartStuckAsync();
        _storage.Release();
        await Until(() => _downloader.Blocks >= 3);
        await item.PauseAsync();
        _downloader.Metadata = new FileMetadataDto(Size, true, null, "\"yeni\"", null);
        _downloader.Fill = 0xBB;
        _downloader.Delay = TimeSpan.Zero;
        item.RequestRefreshUrlHandler = _ => Task.FromResult<string?>("https://example.org/buyuk.iso");

        await item.RefreshUrlAsync();
        await Until(() => item.IsCompleted);

        var bytes = await File.ReadAllBytesAsync(item.DestinationFilePath);
        Assert.Equal(SlowDownloader.FirstFill, bytes[0]); // ilk inen kısım duruyor
        Assert.Equal(0xBB, bytes[^1]);
    }

    [Fact]
    public async Task DeleteFile_LeavesOtherFilesWithTheSamePrefix()
    {
        var item = await CreateFinishedAsync();
        var note = item.DestinationFilePath + ".notlarim.txt";
        await File.WriteAllTextAsync(note, "x");
        item.ConfirmDeleteHandler = _ => Task.FromResult(DeleteDownloadOption.DeleteFileAndList);

        await item.DeleteAsync();

        Assert.False(File.Exists(item.DestinationFilePath));
        Assert.True(File.Exists(note));
    }

    [Theory]
    [InlineData("chrome-extension://coeeghhijegibfhhodhnjhjffaipckok", true)]
    [InlineData("chrome-extension://aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", false)]
    [InlineData("chrome-extension://coeeghhijegibfhhodhnjhjffaipckok.evil.com", false)]
    [InlineData("https://example.com", false)]
    [InlineData(null, false)]
    public void LocalPort_AcceptsOnlyAkinciExtension(string? origin, bool expected) =>
        Assert.Equal(expected, IpcServerService.IsAkinciExtensionOrigin(origin));

    [Fact]
    public async Task ResumeAll_KeepsItsPlaceInTheQueueWhenPressedDuringAPause()
    {
        var item = await StartStuckAsync();

        var pause = item.PauseAsync();
        item.MarkAsPending();
        _storage.Release();
        await pause;
        await Task.Delay(100);

        Assert.Equal(DownloadStatus.Pending, item.Status);
    }

    [Fact]
    public async Task Delete_LeavesANewDownloadWithTheSameNameAlone()
    {
        var item = await StartStuckAsync();
        item.ConfirmDeleteHandler = _ => Task.FromResult(DeleteDownloadOption.DeleteFileAndList);
        bool removed = false;
        item.Deleted += (_, _) => removed = true;

        var delete = item.DeleteAsync();
        await Until(() => removed);
        var again = await CreateAsync();
        await File.WriteAllTextAsync(again.DestinationFilePath, "yeni");
        _storage.Release();
        await delete;

        Assert.True(File.Exists(again.DestinationFilePath));
        Assert.NotNull(await _repository.GetByIdAsync(again.Id));
    }

    [Fact]
    public async Task RemoveFromList_CanBeUndoneWithTheProgressKept()
    {
        var item = await StartStuckAsync();
        _storage.Release();
        await Until(() => _downloader.Blocks >= 3);
        item.ConfirmDeleteHandler = _ => Task.FromResult(DeleteDownloadOption.RemoveFromListOnly);

        await item.DeleteAsync();
        Assert.Null(await _repository.GetByIdAsync(item.Id));
        await item.RestoreAsync();

        Assert.True(item.IsPaused);
        Assert.True((await _repository.GetByIdAsync(item.Id))!.DownloadedBytes > 0);
        Assert.True(File.Exists(item.DestinationFilePath));

        _downloader.Delay = TimeSpan.Zero;
        await item.ResumeAsync();
        Assert.True(item.IsCompleted);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Delete_RemovesRowRecordAndFileWithoutWaitingForTheEngine(bool pausedAndResumedFirst)
    {
        var item = await StartStuckAsync();
        if (pausedAndResumedFirst)
        {
            _ = item.PauseAsync();
            _ = item.ResumeAsync();
        }

        bool removed = false;
        item.Deleted += (_, _) => removed = true;
        item.ConfirmDeleteHandler = _ => Task.FromResult(DeleteDownloadOption.DeleteFileAndList);

        var delete = item.DeleteAsync();
        await Until(() => removed);
        await Until(() => _repository.GetByIdAsync(item.Id).Result == null);

        _storage.Release();
        await delete;
        await Task.Delay(200);

        Assert.False(File.Exists(item.DestinationFilePath));
        Assert.Equal(0, _downloader.Running);
        Assert.Null(await _repository.GetByIdAsync(item.Id));
        Assert.DoesNotContain(_notifications.Shown, n => n.Type == AppNotificationType.Error);
    }

    [Fact]
    public async Task MissingFile_StopsTheDownloadAndSaysWhy()
    {
        var item = await StartStuckAsync();
        _storage.Release();
        await Until(() => new FileInfo(item.DestinationFilePath).Length > 0);

        File.Delete(item.DestinationFilePath); // kullanıcı dosyayı Gezgin'den sildi

        await Until(() => item.IsFailed);
        Assert.Equal("Dosya diskten silinmiş", item.StatusText);
        Assert.Equal("Baştan indir", item.ContinueLabel);
        Assert.Equal(0, _downloader.Running);

        _downloader.Delay = TimeSpan.Zero;
        item.ContinueCommand.Execute(null);
        await Until(() => item.IsCompleted);
        Assert.All(File.ReadAllBytes(item.DestinationFilePath), b => Assert.Equal(SlowDownloader.FirstFill, b));
    }

    public void Dispose()
    {
        _storage.Release();
        _storage.Dispose();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { Directory.Delete(_directory, recursive: true); } catch (IOException) { }
    }

    private async Task<DownloadItemViewModel> StartStuckAsync()
    {
        var item = await CreateAsync();
        _storage.Block();
        _ = item.StartDownloadAsync();
        await Until(() => _storage.IsStuck);
        return item;
    }

    private async Task<DownloadItemViewModel> CreateFinishedAsync()
    {
        var item = await CreateAsync();
        _downloader.Delay = TimeSpan.Zero;
        await item.StartDownloadAsync();
        Assert.True(item.IsCompleted);
        return item;
    }

    private async Task<DownloadItemViewModel> CreateAsync()
    {
        var task = DownloadTask.Create(DownloadUrl.Create("https://example.com/buyuk.iso"), Path.Combine(_directory, "buyuk.iso"), Size, true);
        task.InitializeChunks(1);
        await _storage.PreAllocateAsync(task.DestinationFilePath, Size);
        await _repository.AddAsync(task);
        return CreateItem(task);
    }

    private DownloadItemViewModel CreateItem(DownloadTask task) => new(
        task,
        new StartDownloadCommandHandler(_repository, _downloader, _storage, metadataService: _downloader),
        new PauseDownloadCommandHandler(_repository),
        new ResumeDownloadCommandHandler(_repository, _downloader, _storage, metadataService: _downloader),
        _repository,
        new RestartDownloadCommandHandler(_downloader, _repository, _storage),
        _notifications,
        new UpdateDownloadUrlCommandHandler(_repository, _downloader));

    private static async Task Until(Func<bool> condition, [System.Runtime.CompilerServices.CallerArgumentExpression(nameof(condition))] string what = "")
    {
        for (int i = 0; i < 100; i++)
        {
            if (condition()) return;
            await Task.Delay(30);
        }

        Assert.Fail($"3 saniyede olmadı: {what}");
    }

    /// <summary>Gerçek diske yazar; istenince iptal edilemeyen bir yazmada takılır.</summary>
    private sealed class StuckableStorage : IFileStorageService, IDisposable
    {
        private readonly RandomAccessFileStorageService _disk = new();
        private TaskCompletionSource? _gate;

        public bool IsStuck { get; private set; }
        public void Block() => _gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        public void Release() { _gate?.TrySetResult(); _gate = null; IsStuck = false; }

        public async Task WriteAtAsync(string filePath, long fileOffset, ReadOnlyMemory<byte> data, CancellationToken cancellationToken = default)
        {
            if (_gate is { } gate)
            {
                IsStuck = true;
                await gate.Task;
            }

            await _disk.WriteAtAsync(filePath, fileOffset, data, cancellationToken);
        }

        public Task PreAllocateAsync(string filePath, long totalBytes, CancellationToken cancellationToken = default) => _disk.PreAllocateAsync(filePath, totalBytes, cancellationToken);
        public bool FileExists(string filePath) => _disk.FileExists(filePath);
        public long GetFileSize(string filePath) => _disk.GetFileSize(filePath);
        public void DeleteFile(string filePath) => _disk.DeleteFile(filePath);
        public void CloseHandle(string filePath) => _disk.CloseHandle(filePath);
        public long? GetAvailableFreeSpace(string directoryPath) => null;
        public void Dispose() => _disk.Dispose();
    }

    private sealed class SlowDownloader : IChunkDownloader, IHttpMetadataService
    {
        public const byte FirstFill = 0xAB;
        private int _running;

        public byte Fill { get; set; } = FirstFill;
        public bool IsDead { get; set; }
        public FileMetadataDto Metadata { get; set; } = new(Size, true, null, null, null);

        public int Running => _running;
        public int Blocks { get; private set; }
        public TimeSpan Delay { get; set; } = TimeSpan.FromMilliseconds(40);

        public async Task DownloadChunkAsync(DownloadUrl url, Chunk chunk, Func<long, ReadOnlyMemory<byte>, CancellationToken, Task> onDataReceived,
            DownloadCredentials? credentials = null, CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref _running);
            try
            {
                while (!chunk.IsCompleted)
                {
                    var data = new byte[Math.Min(2_000, chunk.RemainingBytes)];
                    Array.Fill(data, Fill);
                    await onDataReceived(chunk.CurrentOffset, data, cancellationToken);
                    Blocks++;
                    if (Delay > TimeSpan.Zero) await Task.Delay(Delay, cancellationToken);
                }
            }
            finally
            {
                Interlocked.Decrement(ref _running);
            }
        }

        public Task<FileMetadataDto> GetMetadataAsync(DownloadUrl url, DownloadCredentials? credentials = null, CancellationToken cancellationToken = default) =>
            IsDead ? throw new HttpRequestException("404", null, HttpStatusCode.NotFound) : Task.FromResult(Metadata);
    }

    private sealed class RecordingNotifications : INotificationService
    {
        public List<(string Title, AppNotificationType Type)> Shown { get; } = [];

        public void ShowNotification(string title, string message, AppNotificationType type = AppNotificationType.Information)
        {
            lock (Shown) Shown.Add((title, type));
        }
    }
}
