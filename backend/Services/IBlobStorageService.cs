namespace PolicyAgent.Functions.Services;

public interface IBlobStorageService
{
    Task<string> UploadDocumentAsync(Stream fileStream, string fileName);
    Task<Stream> DownloadDocumentAsync(string blobName);
    Task<bool> DeleteDocumentAsync(string blobName);
    Task<string> GetBlobUrlAsync(string blobName);
}
