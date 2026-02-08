using System.Text.Json;
using Microsoft.Extensions.Logging;
using PolicyAgent.Functions.Chat.Models;

namespace PolicyAgent.Functions.Chat.Services;

/// <summary>
/// Module 1: Extracts candidate noun phrases and key terms from the raw user query.
/// Uses LLM for accurate span extraction with a fast model.
/// </summary>
public class CandidateSpanExtractor : ICandidateSpanExtractor
{
    private readonly ChatLlmClient _llm;
    private readonly ILogger<CandidateSpanExtractor> _logger;

    public CandidateSpanExtractor(ILogger<CandidateSpanExtractor> logger)
    {
        _llm = new ChatLlmClient(logger);
        _logger = logger;
    }

    public async Task<SpanExtractionResult> ExtractAsync(string userQuery)
    {
        _logger.LogInformation("Extracting candidate spans from query: {Query}", userQuery);

        try
        {
            var systemPrompt = @"You are a span extractor for insurance policy document questions.
Extract key terms, noun phrases, condition names, financial terms, and actions from the user's question.
Return ONLY a JSON object with this exact schema:
{
  ""spans"": [""term1"", ""term2"", ...],
  ""types"": { ""term1"": ""Condition"", ""term2"": ""Action"", ... }
}
Types: NounPhrase, Number, Condition, Action, Question";

            var response = await _llm.CompleteAsync(systemPrompt, userQuery, temperature: 0.1f, maxTokens: 500);
            var parsed = ChatLlmClient.ParseJsonResponse<SpanResponse>(response);

            if (parsed?.Spans != null && parsed.Spans.Count > 0)
            {
                var result = new SpanExtractionResult
                {
                    OriginalQuery = userQuery,
                    NormalizedQuery = userQuery.ToLowerInvariant().Trim(),
                    Spans = parsed.Spans.Select((s, i) => new CandidateSpan
                    {
                        Text = s,
                        Normalized = s.ToLowerInvariant().Trim(),
                        Type = parsed.Types?.TryGetValue(s, out var t) == true ? ParseSpanType(t) : SpanType.NounPhrase,
                        StartIndex = userQuery.IndexOf(s, StringComparison.OrdinalIgnoreCase),
                        EndIndex = userQuery.IndexOf(s, StringComparison.OrdinalIgnoreCase) + s.Length
                    }).ToList()
                };

                _logger.LogInformation("Extracted {Count} spans: {Spans}", result.Spans.Count, string.Join(", ", result.Spans.Select(s => s.Text)));
                return result;
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "LLM span extraction failed, using fallback");
        }

        // Fallback: simple word-based extraction
        return FallbackExtract(userQuery);
    }

    private SpanExtractionResult FallbackExtract(string query)
    {
        var stopWords = new HashSet<string> { "is", "am", "are", "the", "a", "an", "i", "my", "me", "for", "and", "or", "if", "of", "in", "on", "to", "do", "does", "what", "how", "much", "would", "be", "will", "can", "there", "any" };
        var words = query.Split(new[] { ' ', ',', '?', '!', '.' }, StringSplitOptions.RemoveEmptyEntries)
            .Where(w => !stopWords.Contains(w.ToLowerInvariant()) && w.Length > 2)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        return new SpanExtractionResult
        {
            OriginalQuery = query,
            NormalizedQuery = query.ToLowerInvariant().Trim(),
            Spans = words.Select((w, i) => new CandidateSpan
            {
                Text = w,
                Normalized = w.ToLowerInvariant(),
                Type = SpanType.NounPhrase,
                StartIndex = query.IndexOf(w, StringComparison.OrdinalIgnoreCase),
                EndIndex = query.IndexOf(w, StringComparison.OrdinalIgnoreCase) + w.Length
            }).ToList()
        };
    }

    private static SpanType ParseSpanType(string type) => type?.ToLowerInvariant() switch
    {
        "condition" => SpanType.Condition,
        "action" => SpanType.Action,
        "number" => SpanType.Number,
        "question" => SpanType.Question,
        _ => SpanType.NounPhrase
    };

    private class SpanResponse
    {
        public List<string> Spans { get; set; } = new();
        public Dictionary<string, string>? Types { get; set; }
    }
}
