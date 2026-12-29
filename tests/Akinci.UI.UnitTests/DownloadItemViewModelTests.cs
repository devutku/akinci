using Akinci.Application.Ports;
using Akinci.Application.UseCases.PauseDownload;
using Akinci.Application.UseCases.ResumeDownload;
using Akinci.Application.UseCases.StartDownload;
using Akinci.Domain.Entities;
using Akinci.Domain.Enums;
using Akinci.Domain.ValueObjects;
using Akinci.Infrastructure.Persistence;
using Akinci.Infrastructure.Storage;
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
    public async Task StartNow_WorksWhenAkinciWasClosedDuringTheDownload()
    {
        var item = await CreateAsync(wasDownloading: true);
        Assert.Equal(DownloadStatus.Pending, item.Status);
        _downloader.Delay = TimeSpan.Zero;

        item.ContinueCommand.Execute(null);

        await Until(() => item.IsCompleted);
    }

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
        Assert.All(File.ReadAllBytes(item.DestinationFilePath), b => Assert.Equal(SlowDownloader.Fill, b));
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

    private async Task<DownloadItemViewModel> CreateAsync(bool wasDownloading = false)
    {
        var task = DownloadTask.Create(DownloadUrl.Create("https://example.com/buyuk.iso"), Path.Combine(_directory, "buyuk.iso"), Size, true);
        task.InitializeChunks(1);
        if (wasDownloading) task.Start();
        await _storage.PreAllocateAsync(task.DestinationFilePath, Size);
        await _repository.AddAsync(task);

        return new DownloadItemViewModel(
            task,
            new StartDownloadCommandHandler(_repository, _downloader, _storage),
            new PauseDownloadCommandHandler(_repository),
            new ResumeDownloadCommandHandler(_repository, _downloader, _storage),
            _repository,
            _notifications,
            _storage);
    }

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

    private sealed class SlowDownloader : IChunkDownloader
    {
        public const byte Fill = 0xAB;
        private int _running;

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
