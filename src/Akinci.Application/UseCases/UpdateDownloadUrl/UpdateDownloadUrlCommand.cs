using Akinci.Application.DTOs;
using Akinci.Application.Exceptions;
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

        FileMetadataDto? metadata = null;
        if (command.ValidateWithServer && _metadataService != null)
        {
            metadata = await _metadataService.GetMetadataAsync(newUrl, command.Credentials ?? task.Credentials, cancellationToken);
            if (metadata.IsWebPageInsteadOf(task.DestinationFilePath))
            {
                throw new HtmlInsteadOfFileException();
            }

            if (task.TotalBytes is > 0 && metadata.ContentLength is > 0 && task.TotalBytes.Value != metadata.ContentLength.Value)
            {
                throw new DifferentFileException(task.TotalBytes.Value, metadata.ContentLength.Value);
            }
        }

        task.UpdateUrl(newUrl, command.Credentials);
        if (metadata != null)
        {
            task.SetRemoteVersion(metadata.ETag, metadata.LastModified);
        }

        await _repository.UpdateAsync(task, cancellationToken);

        return task;
    }
}
