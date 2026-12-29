using Akinci.Application.DTOs;
using Akinci.Application.Ports;
using Akinci.Domain.Entities;
using Akinci.Domain.Enums;
using Akinci.Domain.Exceptions;
using Akinci.Domain.ValueObjects;

namespace Akinci.Application.UseCases.CreateDownload;

public sealed record CreateDownloadCommand(
    string Url,
    string DestinationDirectory,
    int RequestedConnections = 8,
    string? CustomFileName = null,
    DownloadCredentials? Credentials = null);

public sealed class CreateDownloadCommandHandler
{
    private readonly IHttpMetadataService _metadataService;
    private readonly IDownloadRepository _repository;
    private readonly IFileStorageService _fileStorage;

    public CreateDownloadCommandHandler(
        IHttpMetadataService metadataService,
        IDownloadRepository repository,
        IFileStorageService fileStorage)
    {
        _metadataService = metadataService ?? throw new ArgumentNullException(nameof(metadataService));
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _fileStorage = fileStorage ?? throw new ArgumentNullException(nameof(fileStorage));
    }

    public async Task<DownloadTask> HandleAsync(CreateDownloadCommand command, CancellationToken cancellationToken = default)
    {
        var downloadUrl = DownloadUrl.Create(command.Url);

        // 1. Sunucudan üstveriyi sorgula
        var metadata = await _metadataService.GetMetadataAsync(downloadUrl, command.Credentials, cancellationToken);

        // 2. Dosya adını ve hedef yolunu belirle (Aynı isimde dosya varsa çakışmayı önle)
        var fileName = !string.IsNullOrWhiteSpace(command.CustomFileName)
            ? command.CustomFileName
            : !string.IsNullOrWhiteSpace(metadata.SuggestedFileName)
                ? metadata.SuggestedFileName
                : downloadUrl.GetFileNameFromUrl();

        fileName = SafeFileName.Sanitize(fileName);

        var initialDestinationPath = Path.Combine(command.DestinationDirectory, fileName);
        var destinationPath = EnsureUniqueFilePath(initialDestinationPath);

        // 3. Yeterli disk alanı kontrolü
        if (metadata.ContentLength is > 0)
        {
            var freeSpace = _fileStorage.GetAvailableFreeSpace(command.DestinationDirectory);
            if (freeSpace.HasValue)
            {
                // Yarım indirmelerin daha yazılmamış kısmı da bu alandan gidecek
                freeSpace = Math.Max(0, freeSpace.Value - await GetPromisedSpaceAsync(command.DestinationDirectory, cancellationToken));
            }

            if (freeSpace.HasValue && freeSpace.Value < metadata.ContentLength.Value)
            {
                throw new InsufficientDiskSpaceException(metadata.ContentLength.Value, freeSpace.Value);
            }
        }

        // 4. Domain varlığını oluştur
        var task = DownloadTask.Create(
            downloadUrl,
            destinationPath,
            metadata.ContentLength,
            metadata.SupportsRangeRequests,
            command.Credentials);
        task.SetRemoteVersion(metadata.ETag, metadata.LastModified);

        // 5. Parçaları hesapla ve ata
        task.InitializeChunks(command.RequestedConnections);

        // 6. Diskte yer tahsis et (pre-allocation). Boyut bilinmese de boş dosya oluşturulur;
        // böylece aynı adlı ikinci bir indirme aynı dosyaya yazmaz.
        await _fileStorage.PreAllocateAsync(destinationPath, Math.Max(0, metadata.ContentLength ?? 0), cancellationToken);

        // 7. Durumu veritabanına kaydet
        await _repository.AddAsync(task, cancellationToken);

        return task;
    }

    private async Task<long> GetPromisedSpaceAsync(string directory, CancellationToken cancellationToken)
    {
        static string? RootOf(string path) => Path.GetPathRoot(Path.GetFullPath(path));

        var root = RootOf(directory);
        return (await _repository.GetAllAsync(cancellationToken))
            .Where(t => t.Status != DownloadStatus.Completed && t.TotalBytes is > 0)
            .Where(t => string.Equals(RootOf(t.DestinationFilePath), root, StringComparison.OrdinalIgnoreCase))
            .Where(t => _fileStorage.FileExists(t.DestinationFilePath))
            .Sum(t => Math.Max(0, t.TotalBytes!.Value - _fileStorage.GetAllocatedSize(t.DestinationFilePath)));
    }

    private string EnsureUniqueFilePath(string destinationPath)
    {
        if (!_fileStorage.FileExists(destinationPath))
        {
            return destinationPath;
        }

        var directory = Path.GetDirectoryName(destinationPath) ?? "";
        var fileNameWithoutExt = Path.GetFileNameWithoutExtension(destinationPath);
        var extension = Path.GetExtension(destinationPath);

        int counter = 1;
        string candidatePath;
        do
        {
            candidatePath = Path.Combine(directory, $"{fileNameWithoutExt} ({counter}){extension}");
            counter++;
        } while (_fileStorage.FileExists(candidatePath));

        return candidatePath;
    }
}
