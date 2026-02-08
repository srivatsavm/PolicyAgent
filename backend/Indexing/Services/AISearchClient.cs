using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using PolicyAgent.Functions.Indexing.Models;

namespace PolicyAgent.Functions.Indexing.Services;

/// <summary>
/// Azure AI Search client for index management and document upload.
/// Uses the REST API directly for maximum control over index creation.
/// </summary>
public class AISearchClient : IAISearchClient
{
    private readonly HttpClient _httpClient;
    private readonly string _endpoint;
    private readonly string _apiKey;
    private readonly ILogger<AISearchClient> _logger;
    private const string ApiVersion = "2024-07-01";
    private const int MaxRetries = 3;
    private static readonly int[] RetryDelaysMs = { 500, 1000, 2000 };

    public AISearchClient(ILogger<AISearchClient> logger)
    {
        _endpoint = Environment.GetEnvironmentVariable("AISearch_Endpoint")
            ?? throw new InvalidOperationException("AISearch_Endpoint not configured");
        _apiKey = Environment.GetEnvironmentVariable("AISearch_Key")
            ?? throw new InvalidOperationException("AISearch_Key not configured");
        _logger = logger;

        _httpClient = new HttpClient();
        _httpClient.DefaultRequestHeaders.Add("api-key", _apiKey);
        _httpClient.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
    }

    public async Task EnsureIndexExistsAsync(string indexName, object schema)
    {
        _logger.LogInformation("Ensuring AI Search index '{IndexName}' exists...", indexName);

        // Check if index already exists
        var checkUrl = $"{_endpoint}/indexes/{indexName}?api-version={ApiVersion}";
        var checkResponse = await _httpClient.GetAsync(checkUrl);

        if (checkResponse.StatusCode == HttpStatusCode.OK)
        {
            _logger.LogInformation("Index '{IndexName}' already exists", indexName);
            return;
        }

        // Create the index
        var createUrl = $"{_endpoint}/indexes?api-version={ApiVersion}";
        var json = JsonSerializer.Serialize(schema, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
        });

        _logger.LogInformation("Creating AI Search index '{IndexName}'...", indexName);
        var content = new StringContent(json, Encoding.UTF8, "application/json");
        var createResponse = await _httpClient.PostAsync(createUrl, content);

        if (!createResponse.IsSuccessStatusCode)
        {
            var errorBody = await createResponse.Content.ReadAsStringAsync();
            _logger.LogError("Failed to create index '{IndexName}': {StatusCode} - {Error}",
                indexName, createResponse.StatusCode, errorBody);
            throw new InvalidOperationException($"Failed to create AI Search index '{indexName}': {createResponse.StatusCode} - {errorBody}");
        }

        _logger.LogInformation("Successfully created AI Search index '{IndexName}'", indexName);
    }

    public async Task<BatchUploadResult> UploadDocumentsAsync(string indexName, List<object> documents, int batchSize = 50)
    {
        var result = new BatchUploadResult();

        if (documents.Count == 0)
        {
            _logger.LogInformation("No documents to upload to '{IndexName}'", indexName);
            return result;
        }

        var url = $"{_endpoint}/indexes/{indexName}/docs/index?api-version={ApiVersion}";

        // Process in batches
        for (int i = 0; i < documents.Count; i += batchSize)
        {
            var batch = documents.Skip(i).Take(batchSize).ToList();
            var batchNumber = (i / batchSize) + 1;
            var totalBatches = (int)Math.Ceiling((double)documents.Count / batchSize);

            _logger.LogInformation("Uploading batch {Batch}/{Total} ({Count} docs) to '{IndexName}'",
                batchNumber, totalBatches, batch.Count, indexName);

            var payload = new
            {
                value = batch.Select(doc => new Dictionary<string, object>(
                    JsonSerializer.Deserialize<Dictionary<string, object>>(
                        JsonSerializer.Serialize(doc, new JsonSerializerOptions
                        {
                            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                            DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
                        }))!
                )
                {
                    ["@search.action"] = "mergeOrUpload"
                }).ToList()
            };

            var json = JsonSerializer.Serialize(payload, new JsonSerializerOptions
            {
                DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
            });

            // Retry logic
            var success = false;
            for (int retry = 0; retry <= MaxRetries && !success; retry++)
            {
                try
                {
                    var content = new StringContent(json, Encoding.UTF8, "application/json");
                    var response = await _httpClient.PostAsync(url, content);

                    if (response.IsSuccessStatusCode)
                    {
                        result.Succeeded += batch.Count;
                        success = true;
                    }
                    else if ((int)response.StatusCode == 429 || (int)response.StatusCode == 503)
                    {
                        if (retry < MaxRetries)
                        {
                            var delay = RetryDelaysMs[Math.Min(retry, RetryDelaysMs.Length - 1)];
                            _logger.LogWarning("Rate limited on batch {Batch}, retrying in {Delay}ms...", batchNumber, delay);
                            await Task.Delay(delay);
                        }
                        else
                        {
                            result.Failed += batch.Count;
                            var errorBody = await response.Content.ReadAsStringAsync();
                            _logger.LogError("Batch {Batch} failed after {MaxRetries} retries: {Error}",
                                batchNumber, MaxRetries, errorBody);
                        }
                    }
                    else
                    {
                        var errorBody = await response.Content.ReadAsStringAsync();
                        _logger.LogError("Batch {Batch} failed: {StatusCode} - {Error}",
                            batchNumber, response.StatusCode, errorBody);
                        result.Failed += batch.Count;
                        success = true; // Don't retry non-retriable errors
                    }
                }
                catch (Exception ex)
                {
                    if (retry < MaxRetries)
                    {
                        var delay = RetryDelaysMs[Math.Min(retry, RetryDelaysMs.Length - 1)];
                        _logger.LogWarning(ex, "Batch {Batch} error, retrying in {Delay}ms...", batchNumber, delay);
                        await Task.Delay(delay);
                    }
                    else
                    {
                        _logger.LogError(ex, "Batch {Batch} failed after {MaxRetries} retries", batchNumber, MaxRetries);
                        result.Failed += batch.Count;
                    }
                }
            }
        }

        _logger.LogInformation("Upload complete: {Succeeded} succeeded, {Failed} failed for '{IndexName}'",
            result.Succeeded, result.Failed, indexName);
        return result;
    }

    public async Task DeleteDocumentsByFilterAsync(string indexName, string filter)
    {
        _logger.LogInformation("Deleting documents from '{IndexName}' with filter: {Filter}", indexName, filter);

        // First, search for all document IDs matching the filter
        var searchUrl = $"{_endpoint}/indexes/{indexName}/docs/search?api-version={ApiVersion}";
        var allIds = new List<string>();
        string? continuationToken = null;

        do
        {
            var searchPayload = new Dictionary<string, object>
            {
                ["search"] = "*",
                ["filter"] = filter,
                ["select"] = "id",
                ["top"] = 1000
            };

            var searchJson = JsonSerializer.Serialize(searchPayload);
            var searchContent = new StringContent(searchJson, Encoding.UTF8, "application/json");
            var searchResponse = await _httpClient.PostAsync(searchUrl, searchContent);

            if (!searchResponse.IsSuccessStatusCode)
            {
                var errorBody = await searchResponse.Content.ReadAsStringAsync();

                // If index doesn't exist yet, nothing to delete
                if (searchResponse.StatusCode == HttpStatusCode.NotFound)
                {
                    _logger.LogInformation("Index '{IndexName}' not found, nothing to delete", indexName);
                    return;
                }

                _logger.LogWarning("Search for deletion returned {StatusCode}: {Error}",
                    searchResponse.StatusCode, errorBody);
                return;
            }

            var responseBody = await searchResponse.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(responseBody);

            if (doc.RootElement.TryGetProperty("value", out var results))
            {
                foreach (var result in results.EnumerateArray())
                {
                    if (result.TryGetProperty("id", out var idProp))
                    {
                        allIds.Add(idProp.GetString()!);
                    }
                }
            }

            continuationToken = doc.RootElement.TryGetProperty("@odata.nextLink", out var nextLink)
                ? nextLink.GetString()
                : null;

        } while (continuationToken != null);

        if (allIds.Count == 0)
        {
            _logger.LogInformation("No documents found matching filter for '{IndexName}'", indexName);
            return;
        }

        _logger.LogInformation("Found {Count} documents to delete from '{IndexName}'", allIds.Count, indexName);

        // Delete in batches
        var deleteUrl = $"{_endpoint}/indexes/{indexName}/docs/index?api-version={ApiVersion}";
        var batchSize = 1000;

        for (int i = 0; i < allIds.Count; i += batchSize)
        {
            var batch = allIds.Skip(i).Take(batchSize).ToList();
            var deletePayload = new
            {
                value = batch.Select(id => new Dictionary<string, string>
                {
                    ["@search.action"] = "delete",
                    ["id"] = id
                }).ToList()
            };

            var deleteJson = JsonSerializer.Serialize(deletePayload);
            var deleteContent = new StringContent(deleteJson, Encoding.UTF8, "application/json");
            var deleteResponse = await _httpClient.PostAsync(deleteUrl, deleteContent);

            if (!deleteResponse.IsSuccessStatusCode)
            {
                var errorBody = await deleteResponse.Content.ReadAsStringAsync();
                _logger.LogWarning("Delete batch failed: {StatusCode} - {Error}",
                    deleteResponse.StatusCode, errorBody);
            }
        }

        _logger.LogInformation("Deleted {Count} documents from '{IndexName}'", allIds.Count, indexName);
    }

    public async Task<long> GetDocumentCountAsync(string indexName, string? filter = null)
    {
        var url = $"{_endpoint}/indexes/{indexName}/docs/$count?api-version={ApiVersion}";
        if (!string.IsNullOrEmpty(filter))
        {
            url = $"{_endpoint}/indexes/{indexName}/docs/search?api-version={ApiVersion}";
            var payload = new { search = "*", filter, top = 0, count = true };
            var json = JsonSerializer.Serialize(payload);
            var content = new StringContent(json, Encoding.UTF8, "application/json");
            var resp = await _httpClient.PostAsync(url, content);

            if (!resp.IsSuccessStatusCode) return 0;

            var body = await resp.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(body);
            return doc.RootElement.TryGetProperty("@odata.count", out var count) ? count.GetInt64() : 0;
        }

        try
        {
            var response = await _httpClient.GetAsync(url);
            if (!response.IsSuccessStatusCode) return 0;
            var countStr = await response.Content.ReadAsStringAsync();
            return long.TryParse(countStr.Trim(), out var c) ? c : 0;
        }
        catch
        {
            return 0;
        }
    }
}
