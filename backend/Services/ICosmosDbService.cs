using PolicyAgent.Functions.Models;

namespace PolicyAgent.Functions.Services;

public interface ICosmosDbService
{
    Task InitializeAsync();
    
    Task<DocumentMetadata> CreateMetadataAsync(DocumentMetadata metadata);
    Task<DocumentMetadata?> GetMetadataAsync(string documentId);
    Task<List<DocumentMetadata>> GetAllMetadataAsync(string? status = null);
    Task<DocumentMetadata> UpdateMetadataAsync(DocumentMetadata metadata);
    Task<bool> DeleteMetadataAsync(string documentId);
    
    Task<DocumentContent> CreateContentAsync(DocumentContent content);
    Task<DocumentContent?> GetContentAsync(string docId);
    Task<DocumentContent> UpdateContentAsync(DocumentContent content);
    Task<bool> DeleteContentAsync(string docId);
    
    Task<Section?> GetSectionAsync(string docId, string sectionId);
    Task UpdateSectionAsync(string docId, Section section);
    
    Task<Table?> GetTableAsync(string docId, string tableId);
    Task UpdateTableAsync(string docId, Table table);
    
    Task<Formula?> GetFormulaAsync(string docId, string formulaId);
    Task UpdateFormulaAsync(string docId, Formula formula);

    Task UpdateDefinitionsAsync(string docId, DefinitionsSection definitions);
}
