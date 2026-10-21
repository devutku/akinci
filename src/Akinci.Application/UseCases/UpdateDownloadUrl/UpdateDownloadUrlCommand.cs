using Akinci.Application.Ports;
using Akinci.Domain.Entities;
using Akinci.Domain.Exceptions;
using Akinci.Domain.ValueObjects;

namespace Akinci.Application.UseCases.UpdateDownloadUrl;

public sealed record UpdateDownloadUrlCommand(
    Guid TaskId,
    string NewUrl,
    DownloadCredentials? Credentials = null,
    bool ValidateWithServer = false);

public sealed class UpdateDownloadUrlCommandHandler
{
    private readonly IDownloadRepository _repository;
    private readonly IHttpMetadataService? _metadataService;

    public UpdateDownloadUrlCommandHandler(
        IDownloadRepository repository,
        IHttpMetadataService? metadataService = null)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _metadataService = metadataService;
    }

    public async Task<DownloadTask> HandleAsync(UpdateDownloadUrlCommand command, CancellationToken cancellationToken = default)
    {
        var task = await _repository.GetByIdAsync(command.TaskId, cancellationToken)
            ?? throw new DomainException($"İndirme görevi bulunamadı (ID: {command.TaskId}).");

        var newUrl = DownloadUrl.Create(command.NewUrl);

        if (command.ValidateWithServer && _metadataService != null)
        {
            var metadata = await _metadataService.GetMetadataAsync(newUrl, command.Credentials, cancellationToken);
            if (task.TotalBytes.HasValue && metadata.ContentLength.HasValue && task.TotalBytes.Value != metadata.ContentLength.Value)
            {
                throw new DomainException(
                    $"Yeni bağlantıdaki dosya boyutu ({metadata.ContentLength.Value} bayt), mevcut dosya boyutu ({task.TotalBytes.Value} bayt) ile eşleşmiyor.");
            }
        }

        task.UpdateUrl(newUrl, command.Credentials);
        await _repository.UpdateAsync(task, cancellationToken);

        return task;
    }
}
