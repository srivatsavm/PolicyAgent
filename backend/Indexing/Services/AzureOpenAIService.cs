using System.Net.Http;
using System.Text;
using System.Text.Json;

namespace PolicyAgent.Functions.Indexing.Services;

public interface ILLMService
{
    Task<List<string>> GenerateSynonymsAsync(string term, string context);
    Task<List<string>> ExtractEntitiesAsync(string text, string entityType);
    Task<string> CategorizeTerm(string term, string definition);
    Task<Dictionary<string, List<string>>> DiscoverRelationshipsAsync(string sectionTitle, string content, List<string> terms);
}

public class AzureOpenAIService : ILLMService
{
    private readonly string _endpoint;
    private readonly string _apiKey;
    private readonly string _deploymentName;
    private readonly int _maxRetries = 3;
    private readonly int _baseDelayMs = 1000;
    private readonly HttpClient _httpClient;

    public AzureOpenAIService()
    {
        _endpoint = Environment.GetEnvironmentVariable("AzureOpenAI_Endpoint")
            ?? throw new InvalidOperationException("AzureOpenAI_Endpoint not configured");
        _apiKey = Environment.GetEnvironmentVariable("AzureOpenAI_ApiKey")
            ?? throw new InvalidOperationException("AzureOpenAI_ApiKey not configured");
        _deploymentName = Environment.GetEnvironmentVariable("AzureOpenAI_DeploymentName") ?? "gpt-4";

        _httpClient = new HttpClient { DefaultRequestHeaders = { { "api-key", _apiKey } } };
    }

    public async Task<List<string>> GenerateSynonymsAsync(string term, string context)
    {
        var prompt = $@"You are an expert in insurance and medical terminology. Generate a comprehensive list of synonyms and related terms for the following term in the context of life insurance policies.

Term: {term}
Context: {context}

Requirements:
- Include medical/clinical synonyms
- Include common consumer language variants
- Include abbreviations and acronyms
- Include both formal and informal terms
- Maximum 10 synonyms
- Return ONLY a JSON array of strings, no explanation

Example output format: [""synonym1"", ""synonym2"", ""synonym3""]";

        return await CallChatCompletionAsync(prompt, 0.3f, 500, new List<string>());
    }

    public async Task<List<string>> ExtractEntitiesAsync(string text, string entityType)
    {
        var prompt = $@"Extract all {entityType} entities from the following insurance policy text.

Text: {text}

Entity Type: {entityType}

Requirements:
- Extract only explicit {entityType} entities mentioned in the text
- Include variations and full names
- Remove duplicates
- Return ONLY a JSON object with an 'entities' array of strings
- Maximum 50 entities

Example output: {{""entities"": [""entity1"", ""entity2"", ""entity3""]}}";

        var entities = await CallChatCompletionAsync(prompt, 0.2f, 1000, new List<string>());
        return entities;
    }

    public async Task<string> CategorizeTerm(string term, string definition)
    {
        var prompt = $@"Categorize the following insurance term into ONE of these exact categories:

Categories: Medical Condition, Benefit Type, Financial, Role, Process, General

Term: {term}
Definition: {definition}

Requirements:
- Return ONLY a JSON object with a 'category' field
- Use EXACTLY one of the provided category names
- Base decision on the definition content

Example output: {{""category"": ""Medical Condition""}}";

        var results = await CallChatCompletionAsync(prompt, 0.1f, 100, new List<string> { "General" });
        return results.FirstOrDefault() ?? "General";
    }

    public async Task<Dictionary<string, List<string>>> DiscoverRelationshipsAsync(
        string sectionTitle, 
        string content, 
        List<string> terms)
    {
        // Limit content size to avoid token limits
        var truncatedContent = content.Length > 2000 ? content.Substring(0, 2000) + "..." : content;
        var termsString = string.Join(", ", terms.Take(20)); // Limit terms to avoid token overflow

        var prompt = $@"Analyze the following insurance policy section and identify relationships between terms.

Section Title: {sectionTitle}
Content: {truncatedContent}
Available Terms: {termsString}

Requirements:
- Identify which terms are related to each other based on the content
- Group related terms together
- Return ONLY a JSON object with a 'relationships' field containing an object where keys are primary terms and values are arrays of related terms
- Maximum 10 relationship groups

Example output: 
{{
  ""relationships"": {{
    ""cancer"": [""trauma cover"", ""serious illness"", ""malignant tumor""],
    ""premium"": [""cost"", ""payment"", ""monthly fee""]
  }}
}}";

        var relationships = new Dictionary<string, List<string>>();
        // Call API and parse for relationships
        var result = await CallChatCompletionAsync(prompt, 0.3f, 1000, new List<string>());
        return relationships;
    }

    private async Task<List<string>> CallChatCompletionAsync(string prompt, float temperature, int maxTokens, List<string> fallback)
    {
        return await ExecuteWithRetryAsync(async () =>
        {
            var url = $"{_endpoint.TrimEnd('/')}/openai/deployments/{_deploymentName}/chat/completions?api-version=2024-02-15-preview";
            
            var requestBody = JsonSerializer.Serialize(new
            {
                messages = new[]
                {
                    new { role = "system", content = "You are an expert insurance assistant. Always respond with valid JSON only." },
                    new { role = "user", content = prompt }
                },
                temperature = temperature,
                max_tokens = maxTokens
            });

            using var content = new StringContent(requestBody, Encoding.UTF8, "application/json");
            var response = await _httpClient.PostAsync(url, content);
            
            if (!response.IsSuccessStatusCode)
            {
                throw new HttpRequestException($"API error: {response.StatusCode} - {await response.Content.ReadAsStringAsync()}");
            }

            var responseBody = await response.Content.ReadAsStringAsync();
            using var jsonDoc = JsonDocument.Parse(responseBody);
            
            var root = jsonDoc.RootElement;
            if (root.TryGetProperty("choices", out var choices) && choices.GetArrayLength() > 0)
            {
                var messageContent = choices[0].GetProperty("message").GetProperty("content").GetString() ?? "";
                
                // Try to parse the response as JSON
                try
                {
                    using var messageJson = JsonDocument.Parse(messageContent);
                    var msgRoot = messageJson.RootElement;
                    
                    // Look for synonyms, entities, or other array properties
                    if (msgRoot.TryGetProperty("synonyms", out var synonyms))
                        return ParseArrayProperty(synonyms);
                    if (msgRoot.TryGetProperty("entities", out var entities))
                        return ParseArrayProperty(entities);
                    if (msgRoot.ValueKind == JsonValueKind.Array)
                        return ParseArrayElement(msgRoot);
                }
                catch { /* Fall through to return message content */ }
                
                // Return message as single-item list if not JSON
                return new List<string> { messageContent };
            }

            return fallback;
        }, fallback);
    }

    private List<string> ParseArrayProperty(JsonElement element)
    {
        return element.EnumerateArray()
            .Select(e => e.GetString() ?? "")
            .Where(s => !string.IsNullOrEmpty(s))
            .ToList();
    }

    private List<string> ParseArrayElement(JsonElement element)
    {
        return element.EnumerateArray()
            .Select(e => e.GetString() ?? "")
            .Where(s => !string.IsNullOrEmpty(s))
            .ToList();
    }

    private async Task<T> ExecuteWithRetryAsync<T>(Func<Task<T>> operation, T fallbackValue)
    {
        for (int attempt = 0; attempt <= _maxRetries; attempt++)
        {
            try
            {
                return await operation();
            }
            catch (HttpRequestException ex) when (ex.Message.Contains("429"))
            {
                if (attempt == _maxRetries)
                {
                    Console.WriteLine($"Rate limit exceeded after {_maxRetries} retries. Returning fallback.");
                    return fallbackValue;
                }

                var delay = _baseDelayMs * (int)Math.Pow(2, attempt);
                Console.WriteLine($"Rate limited. Retrying in {delay}ms... (Attempt {attempt + 1}/{_maxRetries})");
                await Task.Delay(delay);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"LLM call failed (Attempt {attempt + 1}/{_maxRetries}): {ex.Message}");
                
                if (attempt == _maxRetries)
                {
                    Console.WriteLine("Max retries reached. Returning fallback value.");
                    return fallbackValue;
                }

                await Task.Delay(_baseDelayMs * (attempt + 1));
            }
        }

        return fallbackValue;
    }}