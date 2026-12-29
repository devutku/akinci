using System.Net;
using Akinci.Application.DTOs;
using Akinci.Application.Ports;
using Akinci.Application.UseCases.PauseDownload;
using Akinci.Application.UseCases.RestartDownload;
using Akinci.Application.UseCases.ResumeDownload;
using Akinci.Application.UseCases.StartDownload;
using Akinci.Domain.Entities;
using Akinci.Domain.Enums;
using Akinci.Domain.ValueObjects;
using Akinci.Infrastructure.Persistence;
using Akinci.Infrastructure.Storage;
using Akinci.UI.Localization;
using Akinci.UI.Services;
using Akinci.UI.ViewModels;
using Akinci.UI.Views;

namespace Akinci.UI.UnitTests;

/// <summary>Görünüm modelini gerçek SQLite deposu ve gerçek dosyalarla çalıştırır.</summary>
public sealed class DownloadItemViewModelTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("Akinci_ItemVm_").FullName;
    private readonly SqliteDownloadRepository _repository;
    private readonly RandomAccessFileStorageService _storage = new();
    private readonly FakeSource _source = new();
    private readonly RecordingNotifications _notifications = new();

    public DownloadItemViewModelTests() => _repository = new SqliteDownloadRepository(Path.Combine(_dir, "db", "downloads.db"));

    public void Dispose()
    {
        _storage.Dispose();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        Directory.Delete(_dir, recursive: true);
    }

    private string FilePath => Path.Combine(_dir, "film.zip");

    private DownloadItemViewModel CreateItem(DownloadTask task) => new(
        task,
        new StartDownloadCommandHandler(_repository, _source, _storage),
        new PauseDownloadCommandHandler(_repository),
        new ResumeDownloadCommandHandler(_repository, _source, _storage),
        _repository,
        new RestartDownloadCommandHandler(_source, _repository, _storage),
        _notifications,
        _storage);

    private async Task<DownloadTask> AddTaskAsync()
    {
        var task = DownloadTask.Create(DownloadUrl.Create("https://example.com/film.zip"), FilePath, 1000, true);
        task.InitializeChunks(2);
        await _repository.AddAsync(task);
        return task;
    }

    [Fact]
    public async Task FinishedDownload_ShowsCompletedNotification()
    {
        var item = CreateItem(await AddTaskAsync());

        await item.StartDownloadAsync();

        Assert.Equal(DownloadStatus.Completed, item.Status);
        Assert.Contains(Strings.DownloadCompletedTitle, _notifications.Titles);
    }

    [Fact]
    public async Task Restart_CompletedDownloadAfterReopening_DownloadsAgain()
    {
        var task = await AddTaskAsync();
        await CreateItem(task).StartDownloadAsync();

        var reopened = CreateItem((await _repository.GetByIdAsync(task.Id))!);
        _source.Fill = 0xBB;
        await reopened.RestartAsync();
        await reopened.StartDownloadAsync(); // sürmekte olan çalıştırmayı döner

        Assert.Equal(DownloadStatus.Completed, reopened.Status);
        Assert.All(await File.ReadAllBytesAsync(FilePath), b => Assert.Equal(0xBB, b));
    }

    [Fact]
    public async Task Restart_DeadLink_KeepsFileAndStatus()
    {
        var item = CreateItem(await AddTaskAsync());
        await item.StartDownloadAsync();
        _source.IsDead = true;

        await item.RestartAsync();

        Assert.Equal(1000, new FileInfo(FilePath).Length);
        Assert.Equal(DownloadStatus.Completed, item.Status);
        Assert.Contains(Strings.DownloadErrorTitle, _notifications.Titles);
    }

    [Fact]
    public async Task Pause_WaitsForRunAndIsSaved()
    {
        var item = CreateItem(await AddTaskAsync());
        _source.Block = true;
        var run = item.StartDownloadAsync();

        await item.PauseAsync();

        Assert.True(run.IsCompleted);
        Assert.Equal(DownloadStatus.Paused, item.Status);
        Assert.Equal(DownloadStatus.Paused, (await _repository.GetByIdAsync(item.Id))!.Status);
    }

    [Fact]
    public async Task Pause_SlowToStop_ShowsPausingImmediately()
    {
        var item = CreateItem(await AddTaskAsync());
        _source.UncancellableWrite = new TaskCompletionSource();
        _ = item.StartDownloadAsync();

        var pause = item.PauseAsync();

        Assert.False(pause.IsCompleted);
        Assert.Equal(Strings.StatusPausing, item.StatusText);
        Assert.False(item.CanPause);

        _source.UncancellableWrite.SetResult();
        await pause;

        Assert.Equal(DownloadStatus.Paused, item.Status);
        Assert.Equal(Strings.StatusPaused, item.StatusText);
        Assert.True(item.CanResume);
    }

    [Fact]
    public async Task DeleteFile_LeavesOtherFilesWithSamePrefix()
    {
        var item = CreateItem(await AddTaskAsync());
        await item.StartDownloadAsync();
        var note = FilePath + ".notlarim.txt";
        await File.WriteAllTextAsync(note, "x");
        item.ConfirmDeleteHandler = _ => Task.FromResult(DeleteDownloadOption.DeleteFileAndList);

        await item.DeleteAsync();

        Assert.False(File.Exists(FilePath));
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

    private sealed class FakeSource : IChunkDownloader, IHttpMetadataService
    {
        public byte Fill { get; set; } = 0xAA;
        public bool Block { get; set; }
        public bool IsDead { get; set; }
        public TaskCompletionSource? UncancellableWrite { get; set; }

        public async Task DownloadChunkAsync(DownloadUrl url, Chunk chunk, Func<long, ReadOnlyMemory<byte>, CancellationToken, Task> onDataReceived,
            DownloadCredentials? credentials = null, CancellationToken cancellationToken = default)
        {
            if (UncancellableWrite != null)
            {
                await UncancellableWrite.Task;
                cancellationToken.ThrowIfCancellationRequested();
            }
            if (Block) await Task.Delay(Timeout.Infinite, cancellationToken);
            var data = new byte[chunk.RemainingBytes];
            Array.Fill(data, Fill);
            await onDataReceived(chunk.CurrentOffset, data, cancellationToken);
        }

        public Task<FileMetadataDto> GetMetadataAsync(DownloadUrl url, DownloadCredentials? credentials = null, CancellationToken cancellationToken = default) =>
            IsDead
                ? throw new HttpRequestException("404", null, HttpStatusCode.NotFound)
                : Task.FromResult(new FileMetadataDto(1000, true, null, null, null));
    }

    private sealed class RecordingNotifications : INotificationService
    {
        public List<string> Titles { get; } = [];
        public void ShowNotification(string title, string message, NotificationType type = NotificationType.Information) => Titles.Add(title);
    }
}
