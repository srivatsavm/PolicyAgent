using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Azure.Cosmos;
using PolicyAgent.Functions.Indexing.Models;

namespace PolicyAgent.Functions.Indexing.Services;

public class GroundingStorageService : IGroundingStorageService
{
    private readonly Container _groundingContainer;
    private readonly Container _metadataContainer;
    private readonly CosmosClient _cosmosClient;

    public GroundingStorageService()
    {
        var connectionString = Environment.GetEnvironmentVariable("CosmosDbConnectionString")
            ?? throw new InvalidOperationException("CosmosDbConnectionString not configured");
        var databaseName = Environment.GetEnvironmentVariable("CosmosDbDatabaseName") ?? "PolicyAgentDB";
        
        // Use System.Text.Json so [JsonPropertyName] attributes are honored,
        // including inside the polymorphic 'object Data' property.
        _cosmosClient = new CosmosClient(connectionString, new CosmosClientOptions
        {
            Serializer = new SystemTextJsonCosmosSerializer(new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
            })
        });
        var database = _cosmosClient.GetDatabase(databaseName);
        
        _groundingContainer = database.GetContainer("DocumentGrounding");
        _metadataContainer = database.GetContainer("DocumentMetadata");
    }

    public async Task<DocumentGrounding?> GetGroundingAsync(string docId, string groundingType)
    {
        try
        {
            var id = $"grounding::{docId}::{groundingType}";
            var response = await _groundingContainer.ReadItemAsync<DocumentGrounding>(
                id, 
                new PartitionKey(docId)
            );
            return response.Resource;
        }
        catch (CosmosException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    public async Task<bool> SaveGroundingAsync(DocumentGrounding grounding)
    {
        try
        {
            grounding.Id = $"grounding::{grounding.DocId}::{grounding.GroundingType}";
            await _groundingContainer.UpsertItemAsync(
                grounding,
                new PartitionKey(grounding.DocId)
            );
            return true;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error saving grounding: {ex.Message}");
            return false;
        }
    }

    public async Task<bool> DeleteGroundingAsync(string docId, string groundingType)
    {
        try
        {
            var id = $"grounding::{docId}::{groundingType}";
            await _groundingContainer.DeleteItemAsync<DocumentGrounding>(
                id,
                new PartitionKey(docId)
            );
            return true;
        }
        catch (CosmosException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            return true; // Already deleted
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error deleting grounding: {ex.Message}");
            return false;
        }
    }

    public async Task<bool> GroundingExistsAsync(string docId, string groundingType)
    {
        var grounding = await GetGroundingAsync(docId, groundingType);
        return grounding != null;
    }

    public async Task<IndexingStatus> GetIndexingStatusAsync(string docId)
    {
        try
        {
            var id = $"indexing-status::{docId}";
            var response = await _groundingContainer.ReadItemAsync<IndexingStatus>(
                id,
                new PartitionKey(docId)
            );
            return response.Resource;
        }
        catch (CosmosException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            // Return default not_indexed status
            return new IndexingStatus
            {
                DocId = docId,
                Status = "not_indexed",
                CurrentStep = "",
                Progress = new IndexingProgress()
            };
        }
    }

    public async Task UpdateIndexingStatusAsync(IndexingStatus status)
    {
        try
        {
            var statusDoc = new
            {
                id = $"indexing-status::{status.DocId}",
                docId = status.DocId,
                type = "IndexingStatus",
                status = status.Status,
                startedDate = status.StartedDate,
                completedDate = status.CompletedDate,
                currentStep = status.CurrentStep,
                progress = status.Progress,
                errorMessage = status.ErrorMessage
            };

            await _groundingContainer.UpsertItemAsync(
                statusDoc,
                new PartitionKey(status.DocId)
            );
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error updating indexing status: {ex.Message}");
            throw;
        }
    }

    public async Task<FullIndexingStatus> GetFullIndexingStatusAsync(string docId)
    {
        try
        {
            var id = $"full-indexing-status::{docId}";
            var response = await _groundingContainer.ReadItemAsync<FullIndexingStatus>(
                id,
                new PartitionKey(docId)
            );
            return response.Resource;
        }
        catch (CosmosException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            return new FullIndexingStatus
            {
                DocId = docId,
                Status = "not_indexed",
                Phase = "none",
                CurrentStep = "",
                OverallProgress = 0,
                Progress = new FullIndexingProgress()
            };
        }
    }

    public async Task UpdateFullIndexingStatusAsync(FullIndexingStatus status)
    {
        try
        {
            var statusDoc = new
            {
                id = $"full-indexing-status::{status.DocId}",
                docId = status.DocId,
                type = "FullIndexingStatus",
                status = status.Status,
                phase = status.Phase,
                startedDate = status.StartedDate,
                completedDate = status.CompletedDate,
                currentStep = status.CurrentStep,
                overallProgress = status.OverallProgress,
                progress = status.Progress,
                errorMessage = status.ErrorMessage
            };

            await _groundingContainer.UpsertItemAsync(
                statusDoc,
                new PartitionKey(status.DocId)
            );
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error updating full indexing status: {ex.Message}");
            throw;
        }
    }
}
