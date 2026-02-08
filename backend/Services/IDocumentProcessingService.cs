using PolicyAgent.Functions.Models;

namespace PolicyAgent.Functions.Services;

public interface IDocumentProcessingService
{
    Task<ProcessingStatus> ProcessDocumentAsync(string documentId, string blobName);
    Task<DocumentContent> ParseDocumentAsync(Stream documentStream, string docId);
}
