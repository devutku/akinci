using Akinci.Application.Exceptions;
using Akinci.Application.Ports;
using Akinci.Domain.Entities;
using Akinci.Domain.Enums;
using Akinci.Domain.Exceptions;

namespace Akinci.Application.UseCases.RestartDownload;

/// <param name="MaxConnections">Devralmalar parça sayısını şişirdiği için yeni indirmenin en çok kaç bağlantıyla başlayacağı.</param>
public sealed record RestartDownloadCommand(Guid TaskId, int MaxConnections = 32);

/// <summary>
/// Bir indirmeyi, tamamlanmış olsa bile, en baştan indirilecek hâle getirir.
/// Mevcut dosya ancak sunucu yanıt verdikten sonra silinir; bağlantı artık çalışmıyorsa dosya korunur.
/// </summary>
public sealed class RestartDownloadCommandHandler
{
    private readonly IHttpMetadataService _metadataService;
    private readonly IDownloadRepository _repository;
    private readonly IFileStorageService _fileStorage;

    public RestartDownloadCommandHandler(
        IHttpMetadataService metadataService,
        IDownloadRepository repository,
        IFileStorageService fileStorage)
    {
        _metadataService = metadataService ?? throw new ArgumentNullException(nameof(metadataService));
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _fileStorage = fileStorage ?? throw new ArgumentNullException(nameof(fileStorage));
    }

    public async Task<DownloadTask> HandleAsync(RestartDownloadCommand command, CancellationToken cancellationToken = default)
    {
        var task = await _repository.GetByIdAsync(command.TaskId, cancellationToken)
                   ?? throw new DomainException($"İndirme görevi bulunamadı (ID: {command.TaskId}).");

        if (task.Status == DownloadStatus.Downloading)
        {
            throw new InvalidStateTransitionException(task.Status, DownloadStatus.Pending);
        }

        var metadata = await _metadataService.GetMetadataAsync(task.Url, task.Credentials, cancellationToken);
        if (metadata.IsWebPageInsteadOf(task.DestinationFilePath))
        {
            throw new HtmlInsteadOfFileException();
        }

        task.StartOver(
            metadata.ContentLength,
            metadata.SupportsRangeRequests,
            metadata.ETag,
            metadata.LastModified,
            Math.Clamp(task.Chunks.Count, 1, Math.Max(1, command.MaxConnections)));

        _fileStorage.DeleteFile(task.DestinationFilePath);
        await _fileStorage.PreAllocateAsync(task.DestinationFilePath, Math.Max(0, metadata.ContentLength ?? 0), cancellationToken);
        await _repository.UpdateAsync(task, cancellationToken);

        return task;
    }
}
