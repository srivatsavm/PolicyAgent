using PolicyAgent.Functions.Indexing.Models;
using PolicyAgent.Functions.Models;

namespace PolicyAgent.Functions.Indexing.Services;

public interface IGroundingStorageService
{
    Task<DocumentGrounding?> GetGroundingAsync(string docId, string groundingType);
    Task<bool> SaveGroundingAsync(DocumentGrounding grounding);
    Task<bool> DeleteGroundingAsync(string docId, string groundingType);
    Task<bool> GroundingExistsAsync(string docId, string groundingType);
    Task<IndexingStatus> GetIndexingStatusAsync(string docId);
    Task UpdateIndexingStatusAsync(IndexingStatus status);
    Task<FullIndexingStatus> GetFullIndexingStatusAsync(string docId);
    Task UpdateFullIndexingStatusAsync(FullIndexingStatus status);
}

public interface IStructuralGroundingGenerator
{
    Task<StructuralGrounding> GenerateAsync(string docId);
}

public interface IVocabularyGroundingGenerator
{
    Task<VocabularyGrounding> GenerateAsync(string docId);
}

public interface ISectionDependencyGraphGenerator
{
    Task<SectionDependencyGraph> GenerateAsync(string docId);
}

public interface IVocabularyMicroGenerator
{
    VocabularyMicro Generate(VocabularyGrounding fullVocab);
}

public interface IChatPromptGenerator
{
    ChatPromptTemplate Generate(
        StructuralGrounding structural,
        VocabularyGrounding vocabulary,
        DocumentMetadata metadata);
}

public interface IKnowledgeIndexService
{
    Task<KnowledgeIndexResult> IndexAsync(string docId, SectionDependencyGraph depGraph);
}

public interface IVocabIndexService
{
    Task<VocabIndexResult> IndexAsync(string docId, VocabularyGrounding vocabulary);
}

public interface IAISearchClient
{
    Task EnsureIndexExistsAsync(string indexName, object schema);
    Task<BatchUploadResult> UploadDocumentsAsync(string indexName, List<object> documents, int batchSize = 50);
    Task DeleteDocumentsByFilterAsync(string indexName, string filter);
    Task<long> GetDocumentCountAsync(string indexName, string? filter = null);
}

public interface IEmbeddingService
{
    Task<float[]> GetEmbeddingAsync(string text);
    Task<List<float[]>> GetEmbeddingsBatchAsync(List<string> texts, int batchSize = 16);
}
