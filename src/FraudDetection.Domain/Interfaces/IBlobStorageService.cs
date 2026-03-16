namespace FraudDetection.Domain.Interfaces;

public interface IBlobStorageService
{
    Task<string> UploadAsync(string containerName, string blobName, byte[] content, string contentType, CancellationToken cancellationToken = default);
    Task<byte[]> DownloadAsync(string containerName, string blobName, CancellationToken cancellationToken = default);
}
