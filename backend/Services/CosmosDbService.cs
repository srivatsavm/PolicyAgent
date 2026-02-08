using Microsoft.Azure.Cosmos;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using PolicyAgent.Functions.Models;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace PolicyAgent.Functions.Services;

public class CosmosDbService : ICosmosDbService
{
    private readonly ILogger<CosmosDbService> _logger;
    private readonly string? _connectionString;
    private readonly string? _databaseName;
    private readonly string? _metadataContainerName;
    private readonly string? _contentContainerName;
    private readonly string? _groundingContainerName;
    
    private CosmosClient? _cosmosClient;
    private Container? _metadataContainer;
    private Container? _contentContainer;
    private Container? _groundingContainer;
    private bool _initialized = false;

    public CosmosDbService(IConfiguration configuration, ILogger<CosmosDbService> logger)
    {
        _logger = logger;
        _connectionString = configuration["CosmosDbConnectionString"];
        _databaseName = configuration["CosmosDbDatabaseName"];
        _metadataContainerName = configuration["CosmosDbMetadataContainer"];
        _contentContainerName = configuration["CosmosDbContentContainer"];
        _groundingContainerName = configuration["CosmosDbGroundingContainer"];
    }

    public async Task InitializeAsync()
    {
        if (_initialized) return;

        _logger.LogInformation("Initializing Cosmos DB...");

        if (string.IsNullOrEmpty(_connectionString))
        {
            throw new InvalidOperationException("CosmosDbConnectionString is not configured");
        }

        _cosmosClient = new CosmosClient(_connectionString);

        // Create database if it doesn't exist
        _logger.LogInformation("Creating database '{DatabaseName}' if it doesn't exist...", _databaseName);
        var databaseResponse = await _cosmosClient.CreateDatabaseIfNotExistsAsync(_databaseName);
        var database = databaseResponse.Database;
        _logger.LogInformation("Database '{DatabaseName}' ready (StatusCode: {StatusCode})", _databaseName, databaseResponse.StatusCode);

        // Create containers if they don't exist
        _logger.LogInformation("Creating container '{ContainerName}' if it doesn't exist...", _metadataContainerName);
        var metadataContainerResponse = await database.CreateContainerIfNotExistsAsync(
            new ContainerProperties(_metadataContainerName, "/status"));
        _metadataContainer = metadataContainerResponse.Container;
        _logger.LogInformation("Container '{ContainerName}' ready (StatusCode: {StatusCode})", _metadataContainerName, metadataContainerResponse.StatusCode);

        _logger.LogInformation("Creating container '{ContainerName}' if it doesn't exist...", _contentContainerName);
        var contentContainerResponse = await database.CreateContainerIfNotExistsAsync(
            new ContainerProperties(_contentContainerName, "/docId"));
        _contentContainer = contentContainerResponse.Container;
        _logger.LogInformation("Container '{ContainerName}' ready (StatusCode: {StatusCode})", _contentContainerName, contentContainerResponse.StatusCode);

        if (!string.IsNullOrEmpty(_groundingContainerName))
        {
            _logger.LogInformation("Creating container '{ContainerName}' if it doesn't exist...", _groundingContainerName);
            var groundingContainerResponse = await database.CreateContainerIfNotExistsAsync(
                new ContainerProperties(_groundingContainerName, "/docId"));
            _groundingContainer = groundingContainerResponse.Container;
            _logger.LogInformation("Container '{ContainerName}' ready (StatusCode: {StatusCode})", _groundingContainerName, groundingContainerResponse.StatusCode);
        }

        _initialized = true;
        _logger.LogInformation("Cosmos DB initialization complete!");
    }

    private async Task EnsureInitializedAsync()
    {
        if (!_initialized)
        {
            await InitializeAsync();
        }
    }

    private Container MetadataContainer => _metadataContainer ?? throw new InvalidOperationException("CosmosDbService not initialized. Call InitializeAsync first.");
    private Container ContentContainer => _contentContainer ?? throw new InvalidOperationException("CosmosDbService not initialized. Call InitializeAsync first.");

    public async Task<DocumentMetadata> CreateMetadataAsync(DocumentMetadata metadata)
    {
        await EnsureInitializedAsync();
        var response = await MetadataContainer.CreateItemAsync(metadata, new PartitionKey(metadata.Status));
        return response.Resource;
    }

    public async Task<DocumentMetadata?> GetMetadataAsync(string documentId)
    {
        await EnsureInitializedAsync();
        try
        {
            // Query by id - may return multiple due to partition key being /status
            var query = new QueryDefinition("SELECT * FROM c WHERE c.id = @id")
                .WithParameter("@id", documentId);

            var iterator = MetadataContainer.GetItemQueryIterator<DocumentMetadata>(query);
            var allResults = new List<DocumentMetadata>();
            
            while (iterator.HasMoreResults)
            {
                var response = await iterator.ReadNextAsync();
                allResults.AddRange(response);
            }
            
            // Return the one with highest priority status: processed > failed > processing > uploaded
            return allResults
                .OrderByDescending(m => m.Status == "processed")
                .ThenByDescending(m => m.ProcessedDate ?? DateTime.MinValue)
                .ThenByDescending(m => m.Status == "failed")
                .FirstOrDefault();
        }
        catch (CosmosException ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    public async Task<List<DocumentMetadata>> GetAllMetadataAsync(string? status = null)
    {
        await EnsureInitializedAsync();
        var query = status != null
            ? new QueryDefinition("SELECT * FROM c WHERE c.status = @status ORDER BY c.uploadedDate DESC")
                .WithParameter("@status", status)
            : new QueryDefinition("SELECT * FROM c ORDER BY c.uploadedDate DESC");

        var iterator = MetadataContainer.GetItemQueryIterator<DocumentMetadata>(query);
        var results = new List<DocumentMetadata>();

        while (iterator.HasMoreResults)
        {
            var response = await iterator.ReadNextAsync();
            results.AddRange(response);
        }

        return results;
    }

    public async Task<DocumentMetadata> UpdateMetadataAsync(DocumentMetadata metadata)
    {
        await EnsureInitializedAsync();
        var response = await MetadataContainer.UpsertItemAsync(metadata, new PartitionKey(metadata.Status));
        return response.Resource;
    }

    public async Task<bool> DeleteMetadataAsync(string documentId)
    {
        await EnsureInitializedAsync();
        try
        {
            var metadata = await GetMetadataAsync(documentId);
            if (metadata == null) return false;

            await MetadataContainer.DeleteItemAsync<DocumentMetadata>(documentId, new PartitionKey(metadata.Status));
            return true;
        }
        catch (CosmosException ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return false;
        }
    }

    public async Task<DocumentContent> CreateContentAsync(DocumentContent content)
    {
        await EnsureInitializedAsync();
        var response = await ContentContainer.CreateItemAsync(content, new PartitionKey(content.DocId));
        return response.Resource;
    }

    public async Task<DocumentContent?> GetContentAsync(string docId)
    {
        await EnsureInitializedAsync();
        try
        {
            var response = await ContentContainer.ReadItemAsync<DocumentContent>(docId, new PartitionKey(docId));
            return response.Resource;
        }
        catch (CosmosException ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    public async Task<DocumentContent> UpdateContentAsync(DocumentContent content)
    {
        await EnsureInitializedAsync();
        var response = await ContentContainer.UpsertItemAsync(content, new PartitionKey(content.DocId));
        return response.Resource;
    }

    public async Task<bool> DeleteContentAsync(string docId)
    {
        await EnsureInitializedAsync();
        try
        {
            await ContentContainer.DeleteItemAsync<DocumentContent>(docId, new PartitionKey(docId));
            return true;
        }
        catch (CosmosException ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return false;
        }
    }

    public async Task<Section?> GetSectionAsync(string docId, string sectionId)
    {
        await EnsureInitializedAsync();
        var content = await GetContentAsync(docId);
        return content?.Sections.FirstOrDefault(s => s.SectionId == sectionId);
    }

    public async Task UpdateSectionAsync(string docId, Section section)
    {
        await EnsureInitializedAsync();
        var content = await GetContentAsync(docId);
        if (content == null) return;

        var index = content.Sections.FindIndex(s => s.SectionId == section.SectionId);
        if (index >= 0)
        {
            content.Sections[index] = section;
            await UpdateContentAsync(content);
        }
    }

    public async Task<Table?> GetTableAsync(string docId, string tableId)
    {
        await EnsureInitializedAsync();
        var content = await GetContentAsync(docId);
        return content?.Tables.FirstOrDefault(t => t.TableId == tableId);
    }

    public async Task UpdateTableAsync(string docId, Table table)
    {
        await EnsureInitializedAsync();
        var content = await GetContentAsync(docId);
        if (content == null) return;

        var index = content.Tables.FindIndex(t => t.TableId == table.TableId);
        if (index >= 0)
        {
            content.Tables[index] = table;
            await UpdateContentAsync(content);
        }
    }

    public async Task<Formula?> GetFormulaAsync(string docId, string formulaId)
    {
        await EnsureInitializedAsync();
        var content = await GetContentAsync(docId);
        return content?.Formulas.FirstOrDefault(f => f.FormulaId == formulaId);
    }

    public async Task UpdateFormulaAsync(string docId, Formula formula)
    {
        await EnsureInitializedAsync();
        var content = await GetContentAsync(docId);
        if (content == null) return;

        var index = content.Formulas.FindIndex(f => f.FormulaId == formula.FormulaId);
        if (index >= 0)
        {
            content.Formulas[index] = formula;
            await UpdateContentAsync(content);
        }
    }

    public async Task UpdateDefinitionsAsync(string docId, DefinitionsSection definitions)
    {
        await EnsureInitializedAsync();
        var content = await GetContentAsync(docId);
        if (content == null) return;

        content.Definitions = definitions;
        await UpdateContentAsync(content);
    }
}
