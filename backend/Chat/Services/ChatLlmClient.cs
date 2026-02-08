using System.Net.Http;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace PolicyAgent.Functions.Chat.Services;

/// <summary>
/// Lightweight Azure OpenAI client for chat modules.
/// Provides JSON-structured and streaming completions.
/// </summary>
public class ChatLlmClient
{
    private readonly HttpClient _httpClient;
    private readonly string _endpoint;
    private readonly string _deploymentName;
    private readonly string _apiVersion;
    private readonly ILogger _logger;
    private readonly int _maxRetries = 3;
    private readonly int _baseDelayMs = 1000;

    public ChatLlmClient(ILogger logger)
    {
        _endpoint = Environment.GetEnvironmentVariable("AzureOpenAI_Endpoint")
            ?? throw new InvalidOperationException("AzureOpenAI_Endpoint not configured");
        var apiKey = Environment.GetEnvironmentVariable("AzureOpenAI_ApiKey")
            ?? throw new InvalidOperationException("AzureOpenAI_ApiKey not configured");
        _deploymentName = Environment.GetEnvironmentVariable("AzureOpenAI_DeploymentName") ?? "gpt-4.1";
        _apiVersion = "2024-02-15-preview";

        _httpClient = new HttpClient();
        _httpClient.DefaultRequestHeaders.Add("api-key", apiKey);
        _logger = logger;
    }

    /// <summary>
    /// Call chat completion and return the response content as a string.
    /// </summary>
    public async Task<string> CompleteAsync(
        string systemPrompt,
        string userPrompt,
        float temperature = 0.3f,
        int maxTokens = 2000)
    {
        return await ExecuteWithRetryAsync(async () =>
        {
            var url = $"{_endpoint.TrimEnd('/')}/openai/deployments/{_deploymentName}/chat/completions?api-version={_apiVersion}";

            var body = new
            {
                messages = new[]
                {
                    new { role = "system", content = systemPrompt },
                    new { role = "user", content = userPrompt }
                },
                temperature,
                max_tokens = maxTokens
            };

            var json = JsonSerializer.Serialize(body);
            using var content = new StringContent(json, Encoding.UTF8, "application/json");
            var response = await _httpClient.PostAsync(url, content);

            if (!response.IsSuccessStatusCode)
            {
                var errorBody = await response.Content.ReadAsStringAsync();
                throw new HttpRequestException($"OpenAI API error {response.StatusCode}: {errorBody}");
            }

            var responseBody = await response.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(responseBody);
            var choices = doc.RootElement.GetProperty("choices");
            if (choices.GetArrayLength() > 0)
            {
                return choices[0].GetProperty("message").GetProperty("content").GetString() ?? "";
            }
            return "";
        }, "");
    }

    /// <summary>
    /// Call chat completion with messages array and return the response content.
    /// </summary>
    public async Task<string> CompleteWithMessagesAsync(
        List<(string role, string content)> messages,
        float temperature = 0.3f,
        int maxTokens = 4000)
    {
        return await ExecuteWithRetryAsync(async () =>
        {
            var url = $"{_endpoint.TrimEnd('/')}/openai/deployments/{_deploymentName}/chat/completions?api-version={_apiVersion}";

            var msgArray = messages.Select(m => new { role = m.role, content = m.content }).ToArray();
            var body = new { messages = msgArray, temperature, max_tokens = maxTokens };
            var json = JsonSerializer.Serialize(body);

            using var content = new StringContent(json, Encoding.UTF8, "application/json");
            var response = await _httpClient.PostAsync(url, content);

            if (!response.IsSuccessStatusCode)
            {
                var errorBody = await response.Content.ReadAsStringAsync();
                throw new HttpRequestException($"OpenAI API error {response.StatusCode}: {errorBody}");
            }

            var responseBody = await response.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(responseBody);
            var choices = doc.RootElement.GetProperty("choices");
            return choices.GetArrayLength() > 0
                ? choices[0].GetProperty("message").GetProperty("content").GetString() ?? ""
                : "";
        }, "");
    }

    /// <summary>
    /// Stream chat completions, calling onDelta for each content chunk.
    /// </summary>
    public async Task StreamAsync(
        List<(string role, string content)> messages,
        Func<string, Task> onDelta,
        float temperature = 0.3f,
        int maxTokens = 4000)
    {
        var url = $"{_endpoint.TrimEnd('/')}/openai/deployments/{_deploymentName}/chat/completions?api-version={_apiVersion}";

        var msgArray = messages.Select(m => new { role = m.role, content = m.content }).ToArray();
        var body = new { messages = msgArray, temperature, max_tokens = maxTokens, stream = true };
        var json = JsonSerializer.Serialize(body);

        using var content = new StringContent(json, Encoding.UTF8, "application/json");
        var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = content };
        var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);

        if (!response.IsSuccessStatusCode)
        {
            var errorBody = await response.Content.ReadAsStringAsync();
            throw new HttpRequestException($"OpenAI Streaming error {response.StatusCode}: {errorBody}");
        }

        using var stream = await response.Content.ReadAsStreamAsync();
        using var reader = new StreamReader(stream);

        while (!reader.EndOfStream)
        {
            var line = await reader.ReadLineAsync();
            if (string.IsNullOrEmpty(line)) continue;
            if (!line.StartsWith("data: ")) continue;

            var data = line.Substring(6);
            if (data == "[DONE]") break;

            try
            {
                using var doc = JsonDocument.Parse(data);
                var choices = doc.RootElement.GetProperty("choices");
                if (choices.GetArrayLength() > 0)
                {
                    var delta = choices[0].GetProperty("delta");
                    if (delta.TryGetProperty("content", out var contentEl))
                    {
                        var text = contentEl.GetString();
                        if (!string.IsNullOrEmpty(text))
                        {
                            await onDelta(text);
                        }
                    }
                }
            }
            catch (JsonException)
            {
                // Skip malformed SSE chunks
            }
        }
    }

    /// <summary>
    /// Parse a JSON response from the LLM, handling markdown code fences.
    /// </summary>
    public static T? ParseJsonResponse<T>(string response) where T : class
    {
        try
        {
            // Strip markdown code fences if present
            var cleaned = response.Trim();
            if (cleaned.StartsWith("```json"))
                cleaned = cleaned.Substring(7);
            else if (cleaned.StartsWith("```"))
                cleaned = cleaned.Substring(3);
            if (cleaned.EndsWith("```"))
                cleaned = cleaned.Substring(0, cleaned.Length - 3);
            cleaned = cleaned.Trim();

            return JsonSerializer.Deserialize<T>(cleaned, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });
        }
        catch
        {
            return null;
        }
    }

    private async Task<T> ExecuteWithRetryAsync<T>(Func<Task<T>> operation, T fallback)
    {
        for (int attempt = 0; attempt <= _maxRetries; attempt++)
        {
            try
            {
                return await operation();
            }
            catch (HttpRequestException ex) when (ex.Message.Contains("429"))
            {
                if (attempt == _maxRetries) return fallback;
                var delay = _baseDelayMs * (int)Math.Pow(2, attempt);
                _logger.LogWarning("Rate limited, retrying in {Delay}ms (attempt {Attempt}/{Max})", delay, attempt + 1, _maxRetries);
                await Task.Delay(delay);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "LLM call failed (attempt {Attempt}/{Max})", attempt + 1, _maxRetries);
                if (attempt == _maxRetries) return fallback;
                await Task.Delay(_baseDelayMs * (attempt + 1));
            }
        }
        return fallback;
    }
}
