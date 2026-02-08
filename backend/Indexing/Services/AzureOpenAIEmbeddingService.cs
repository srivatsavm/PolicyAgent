using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace PolicyAgent.Functions.Indexing.Services;

/// <summary>
/// Azure OpenAI embedding service for generating text-embedding-3-large vectors.
/// </summary>
public class AzureOpenAIEmbeddingService : IEmbeddingService
{
    private readonly HttpClient _httpClient;
    private readonly string _endpoint;
    private readonly string _apiKey;
    private readonly string _deploymentName;
    private readonly ILogger<AzureOpenAIEmbeddingService> _logger;
    private const int MaxRetries = 3;
    private static readonly int[] RetryDelaysMs = { 1000, 2000, 4000 };

    public AzureOpenAIEmbeddingService(ILogger<AzureOpenAIEmbeddingService> logger)
    {
        _endpoint = Environment.GetEnvironmentVariable("AzureOpenAI_Endpoint")
            ?? throw new InvalidOperationException("AzureOpenAI_Endpoint not configured");
        _apiKey = Environment.GetEnvironmentVariable("AzureOpenAI_ApiKey")
            ?? throw new InvalidOperationException("AzureOpenAI_ApiKey not configured");
        _deploymentName = Environment.GetEnvironmentVariable("AzureOpenAI_EmbeddingDeploymentName")
            ?? "text-embedding-3-large";
        _logger = logger;

        _httpClient = new HttpClient();
        _httpClient.DefaultRequestHeaders.Add("api-key", _apiKey);
        _httpClient.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
    }

    public async Task<float[]> GetEmbeddingAsync(string text)
    {
        var result = await GetEmbeddingsBatchAsync(new List<string> { text }, 1);
        return result[0];
    }

    public async Task<List<float[]>> GetEmbeddingsBatchAsync(List<string> texts, int batchSize = 16)
    {
        var allEmbeddings = new List<float[]>();

        for (int i = 0; i < texts.Count; i += batchSize)
        {
            var batch = texts.Skip(i).Take(batchSize).ToList();
            var batchEmbeddings = await CallEmbeddingApiWithRetry(batch);
            allEmbeddings.AddRange(batchEmbeddings);

            if (i + batchSize < texts.Count)
            {
                // Small delay between batches to avoid throttling
                await Task.Delay(100);
            }
        }

        return allEmbeddings;
    }

    private async Task<List<float[]>> CallEmbeddingApiWithRetry(List<string> texts)
    {
        // Truncate texts that are too long (max ~8000 tokens ≈ 32000 chars for safety)
        var truncatedTexts = texts.Select(t =>
            t.Length > 30000 ? t.Substring(0, 30000) : t
        ).ToList();

        var url = $"{_endpoint.TrimEnd('/')}/openai/deployments/{_deploymentName}/embeddings?api-version=2024-06-01";

        for (int retry = 0; retry <= MaxRetries; retry++)
        {
            try
            {
                var payload = new
                {
                    input = truncatedTexts,
                    model = _deploymentName
                };

                var json = JsonSerializer.Serialize(payload);
                var content = new StringContent(json, Encoding.UTF8, "application/json");
                var response = await _httpClient.PostAsync(url, content);

                if (response.IsSuccessStatusCode)
                {
                    var responseBody = await response.Content.ReadAsStringAsync();
                    using var doc = JsonDocument.Parse(responseBody);

                    var embeddings = new List<float[]>();
                    var dataArray = doc.RootElement.GetProperty("data");

                    foreach (var item in dataArray.EnumerateArray())
                    {
                        var embedding = item.GetProperty("embedding");
                        var vector = new float[embedding.GetArrayLength()];
                        int idx = 0;
                        foreach (var val in embedding.EnumerateArray())
                        {
                            vector[idx++] = val.GetSingle();
                        }
                        embeddings.Add(vector);
                    }

                    return embeddings;
                }

                var statusCode = (int)response.StatusCode;
                if ((statusCode == 429 || statusCode >= 500) && retry < MaxRetries)
                {
                    var delay = RetryDelaysMs[Math.Min(retry, RetryDelaysMs.Length - 1)];
                    var errorBody = await response.Content.ReadAsStringAsync();
                    _logger.LogWarning("Embedding API returned {StatusCode}, retrying in {Delay}ms. Error: {Error}",
                        statusCode, delay, errorBody);
                    await Task.Delay(delay);
                    continue;
                }

                var errorText = await response.Content.ReadAsStringAsync();
                _logger.LogError("Embedding API failed: {StatusCode} - {Error}", statusCode, errorText);
                throw new InvalidOperationException($"Embedding API error: {statusCode} - {errorText}");
            }
            catch (HttpRequestException ex) when (retry < MaxRetries)
            {
                var delay = RetryDelaysMs[Math.Min(retry, RetryDelaysMs.Length - 1)];
                _logger.LogWarning(ex, "Embedding API request failed, retrying in {Delay}ms...", delay);
                await Task.Delay(delay);
            }
        }

        // If all retries fail, return zero vectors as fallback
        _logger.LogError("All embedding retries exhausted for batch of {Count} texts, returning zero vectors", texts.Count);
        return texts.Select(_ => new float[3072]).ToList();
    }
}
