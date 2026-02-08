using System.Diagnostics;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using PolicyAgent.Functions.Chat.Models;

namespace PolicyAgent.Functions.Chat.Services;

/// <summary>
/// Module 4: Executes sub-queries against the policy-knowledge-v1 AI Search index
/// using hybrid (BM25 + semantic) search.
/// </summary>
public class RetrievalExecutor : IRetrievalExecutor
{
    private readonly HttpClient _httpClient;
    private readonly string _searchEndpoint;
    private readonly string _searchKey;
    private readonly ILogger<RetrievalExecutor> _logger;
    private const string KnowledgeIndex = "policy-knowledge-v1";

    public RetrievalExecutor(ILogger<RetrievalExecutor> logger)
    {
        _searchEndpoint = Environment.GetEnvironmentVariable("AISearch_Endpoint")
            ?? throw new InvalidOperationException("AISearch_Endpoint not configured");
        _searchKey = Environment.GetEnvironmentVariable("AISearch_Key")
            ?? throw new InvalidOperationException("AISearch_Key not configured");
        _httpClient = new HttpClient();
        _httpClient.DefaultRequestHeaders.Add("api-key", _searchKey);
        _logger = logger;
    }

    public async Task<RetrievalResult> ExecuteAsync(DecompositionResult decomposition, string docId)
    {
        _logger.LogInformation("Executing retrieval for {Count} sub-queries against doc {DocId}",
            decomposition.SubQueries.Count, docId);

        var subQueryResults = new List<SubQueryResult>();

        foreach (var sq in decomposition.SubQueries)
        {
            var sw = Stopwatch.StartNew();
            try
            {
                var docs = await SearchAsync(sq, docId);
                sw.Stop();

                subQueryResults.Add(new SubQueryResult
                {
                    SubQueryId = sq.SubQueryId,
                    Documents = docs,
                    SearchLatencyMs = sw.ElapsedMilliseconds
                });

                _logger.LogInformation("SQ {SqId}: retrieved {Count} docs in {Ms}ms",
                    sq.SubQueryId, docs.Count, sw.ElapsedMilliseconds);
            }
            catch (Exception ex)
            {
                sw.Stop();
                _logger.LogWarning(ex, "Retrieval failed for sub-query {SqId}", sq.SubQueryId);
                subQueryResults.Add(new SubQueryResult
                {
                    SubQueryId = sq.SubQueryId,
                    Documents = new(),
                    SearchLatencyMs = sw.ElapsedMilliseconds
                });
            }
        }

        return new RetrievalResult
        {
            SubQueryResults = subQueryResults,
            TotalDocumentsRetrieved = subQueryResults.Sum(r => r.Documents.Count)
        };
    }

    private async Task<List<RetrievedDocument>> SearchAsync(SubQuery sq, string docId)
    {
        var topK = GetTopK(sq.ArtifactTypes);

        // Build filter
        var filters = new List<string> { $"docId eq '{docId}'" };
        if (sq.ArtifactTypes.Count > 0 && sq.ArtifactTypes.Count < 5)
        {
            var typeFilter = string.Join(" or ", sq.ArtifactTypes.Select(t => $"type eq '{t}'"));
            filters.Add($"({typeFilter})");
        }

        var filterStr = string.Join(" and ", filters);

        // Build search request body
        var searchBody = new
        {
            search = sq.Question,
            filter = filterStr,
            queryType = "semantic",
            semanticConfiguration = "pds-semantic-config",
            top = topK,
            select = "id,docId,type,title,sectionId,sectionPath,content,definitionText,tableMarkdown,formulaText,formulaContext,variablesText,pdfPages,printedPages,linkedTableIds,linkedFormulaIds,linkedTermIds",
            captions = "extractive"
        };

        var url = $"{_searchEndpoint}/indexes/{KnowledgeIndex}/docs/search?api-version=2024-07-01";
        var json = JsonSerializer.Serialize(searchBody);
        using var content = new StringContent(json, Encoding.UTF8, "application/json");
        var response = await _httpClient.PostAsync(url, content);

        if (!response.IsSuccessStatusCode)
        {
            var error = await response.Content.ReadAsStringAsync();
            _logger.LogWarning("AI Search error for SQ {SqId}: {Status} - {Error}", sq.SubQueryId, response.StatusCode, error);
            return new List<RetrievedDocument>();
        }

        var responseBody = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(responseBody);

        var documents = new List<RetrievedDocument>();
        if (doc.RootElement.TryGetProperty("value", out var results))
        {
            foreach (var result in results.EnumerateArray())
            {
                documents.Add(ParseSearchResult(result));
            }
        }

        return documents;
    }

    private RetrievedDocument ParseSearchResult(JsonElement result)
    {
        return new RetrievedDocument
        {
            Id = result.GetPropertySafe("id"),
            DocId = result.GetPropertySafe("docId"),
            Type = result.GetPropertySafe("type"),
            Title = result.GetPropertySafe("title"),
            SectionId = result.GetPropertySafe("sectionId"),
            SectionPath = result.GetPropertySafe("sectionPath"),
            RelevanceScore = result.TryGetProperty("@search.score", out var score) ? score.GetDouble() : 0,
            Content = result.GetPropertySafe("content"),
            DefinitionText = result.GetPropertySafe("definitionText"),
            TableMarkdown = result.GetPropertySafe("tableMarkdown"),
            FormulaText = result.GetPropertySafe("formulaText"),
            FormulaContext = result.GetPropertySafe("formulaContext"),
            VariablesText = result.GetStringArraySafe("variablesText"),
            PdfPages = result.GetIntArraySafe("pdfPages"),
            PrintedPages = result.GetIntArraySafe("printedPages"),
            LinkedTableIds = result.GetStringArraySafe("linkedTableIds"),
            LinkedFormulaIds = result.GetStringArraySafe("linkedFormulaIds"),
            LinkedTermIds = result.GetStringArraySafe("linkedTermIds")
        };
    }

    private int GetTopK(List<string> artifactTypes)
    {
        if (artifactTypes.Count == 0) return 8;

        var total = 0;
        foreach (var type in artifactTypes)
        {
            total += type switch
            {
                "section" => 5,
                "definition" => 3,
                "table" => 3,
                "formula" => 2,
                "toc" => 2,
                _ => 3
            };
        }
        return Math.Min(total, 15);
    }
}

/// <summary>
/// Extension methods for safe JSON property access.
/// </summary>
internal static class JsonElementExtensions
{
    public static string GetPropertySafe(this JsonElement el, string name)
    {
        return el.TryGetProperty(name, out var prop) && prop.ValueKind == JsonValueKind.String
            ? prop.GetString() ?? ""
            : "";
    }

    public static List<string> GetStringArraySafe(this JsonElement el, string name)
    {
        if (!el.TryGetProperty(name, out var prop) || prop.ValueKind != JsonValueKind.Array)
            return new List<string>();
        return prop.EnumerateArray()
            .Where(e => e.ValueKind == JsonValueKind.String)
            .Select(e => e.GetString() ?? "")
            .ToList();
    }

    public static List<int> GetIntArraySafe(this JsonElement el, string name)
    {
        if (!el.TryGetProperty(name, out var prop) || prop.ValueKind != JsonValueKind.Array)
            return new List<int>();
        return prop.EnumerateArray()
            .Where(e => e.ValueKind == JsonValueKind.Number)
            .Select(e => e.GetInt32())
            .ToList();
    }
}
