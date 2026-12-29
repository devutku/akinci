using Akinci.Application.Ports;
using Akinci.Domain.Entities;
using Akinci.Domain.Enums;
using Akinci.Domain.ValueObjects;
using Akinci.UI.Services;
using Akinci.UI.ViewModels;
using Microsoft.Extensions.DependencyInjection;

namespace Akinci.UI.UnitTests;

/// <summary>Uygulamanın gerçek servis kaydıyla kurulur; yalnızca ağ sahtedir ve veriler geçici klasördedir.</summary>
[Collection(AvaloniaCollection.Name)]
public sealed class MainWindowViewModelTests(AvaloniaFixture avalonia) : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("Akinci_Main_").FullName;

    [Fact]
    public Task Services_AreAllRegistered() => avalonia.Run(async () =>
    {
        await using var services = Build(new ServiceProviderOptions { ValidateOnBuild = true });

        Assert.NotNull(services.GetRequiredService<MainWindowViewModel>());
        using var scheduler = services.GetRequiredService<DownloadSchedulerService>();
    });

    [Fact]
    public Task Shutdown_PausesTheRunningDownloadAndKeepsTheQueue() => avalonia.Run(async () =>
    {
        await using (var services = Build())
        {
            services.GetRequiredService<SettingsService>().Current.MaxConcurrentDownloads = 1;
            var repository = services.GetRequiredService<IDownloadRepository>();
            foreach (var name in new[] { "bir.bin", "iki.bin" }) await repository.AddAsync(NewTask(name));

            var main = services.GetRequiredService<MainWindowViewModel>();
            await main.InitializeAsync();
            await Until(() => main.Active.Count == 1 && main.Waiting.Count == 1);

            await main.PauseForShutdownAsync();
            await Task.Delay(100); // boşalan yere sıradaki başlamasın

            var saved = await repository.GetAllAsync();
            Assert.Single(saved, t => t.Status == DownloadStatus.Paused);
            Assert.Single(saved, t => t.Status == DownloadStatus.Pending);
        }
    });

    [Fact]
    public Task Startup_ShowsAnInterruptedDownloadAsPaused() => avalonia.Run(async () =>
    {
        await using var services = Build();
        var task = NewTask("yarim.bin");
        task.Start();
        await services.GetRequiredService<IDownloadRepository>().AddAsync(task);

        var main = services.GetRequiredService<MainWindowViewModel>();
        await main.InitializeAsync();
        await Until(() => main.HasDownloads);

        Assert.True(main.Waiting.Single().IsPaused);
    });

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { Directory.Delete(_directory, recursive: true); } catch (IOException) { }
    }

    private ServiceProvider Build(ServiceProviderOptions? options = null)
    {
        var services = new ServiceCollection();
        App.ConfigureServices(services, _directory);
        services.AddSingleton<IChunkDownloader, EndlessDownloader>();
        services.AddTransient(_ => NoMetadata);
        return services.BuildServiceProvider(options ?? new ServiceProviderOptions());
    }

    private static readonly IHttpMetadataService NoMetadata = new OfflineMetadata();

    private DownloadTask NewTask(string name)
    {
        var task = DownloadTask.Create(DownloadUrl.Create($"https://example.com/{name}"), Path.Combine(_directory, name), 1000, true);
        task.InitializeChunks(1);
        return task;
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

    private sealed class EndlessDownloader : IChunkDownloader
    {
        public Task DownloadChunkAsync(DownloadUrl url, Chunk chunk, Func<long, ReadOnlyMemory<byte>, CancellationToken, Task> onDataReceived,
            DownloadCredentials? credentials = null, CancellationToken cancellationToken = default) =>
            Task.Delay(Timeout.Infinite, cancellationToken);
    }

    private sealed class OfflineMetadata : IHttpMetadataService
    {
        public Task<Akinci.Application.DTOs.FileMetadataDto> GetMetadataAsync(DownloadUrl url, DownloadCredentials? credentials = null, CancellationToken cancellationToken = default) =>
            throw new HttpRequestException("test ağa çıkmaz");
    }
}
