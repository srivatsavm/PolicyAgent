using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using PolicyAgent.Functions.Chat.Models;

namespace PolicyAgent.Functions.Chat.Services;

/// <summary>
/// Module 7: Checks answer completeness and triggers ReAct loop if gaps exist.
/// </summary>
public class EvidenceValidator : IEvidenceValidator
{
    private readonly ChatLlmClient _llm;
    private readonly ILogger<EvidenceValidator> _logger;
    private const int MaxIterations = 3;

    public EvidenceValidator(ILogger<EvidenceValidator> logger)
    {
        _llm = new ChatLlmClient(logger);
        _logger = logger;
    }

    public async Task<ValidationResult> ValidateAsync(
        string originalQuestion,
        SynthesisResult synthesisResult,
        DecompositionResult decomposition)
    {
        _logger.LogInformation("Validating evidence completeness for answer ({Length} chars)", synthesisResult.FullAnswer.Length);

        try
        {
            var systemPrompt = @"You are a quality checker for insurance policy answers.
Compare the user's question against the generated answer and determine completeness.

Output ONLY valid JSON:
{
  ""isComplete"": true,
  ""addressedAspects"": [""aspect1"", ""aspect2""],
  ""missingAspects"": [],
  ""suggestedAdditionalQueries"": []
}

If aspects are missing, include them in missingAspects and suggest additional queries.";

            var sqSummary = string.Join(", ", decomposition.SubQueries.Select(sq => sq.Question));

            var userPrompt = $@"Original question: ""{originalQuestion}""

Generated answer (first 2000 chars):
{synthesisResult.FullAnswer[..Math.Min(2000, synthesisResult.FullAnswer.Length)]}

Sub-queries answered: {sqSummary}

Evidence gaps detected: {(synthesisResult.EvidenceGaps.Count > 0 ? string.Join(", ", synthesisResult.EvidenceGaps) : "none")}

Check: Is every part of the original question addressed?";

            var response = await _llm.CompleteAsync(systemPrompt, userPrompt, temperature: 0.1f, maxTokens: 800);
            var parsed = ChatLlmClient.ParseJsonResponse<ValidationResponse>(response);

            if (parsed != null)
            {
                var result = new ValidationResult
                {
                    IsComplete = parsed.IsComplete,
                    AddressedAspects = parsed.AddressedAspects ?? new(),
                    MissingAspects = parsed.MissingAspects ?? new(),
                    ShouldIterate = !parsed.IsComplete && (parsed.MissingAspects?.Count > 0),
                    AdditionalQueries = parsed.SuggestedAdditionalQueries?.Select((q, i) => new SubQuery
                    {
                        SubQueryId = $"SQ-ADD-{i + 1}",
                        Intent = "gap_fill",
                        Question = q,
                        ArtifactTypes = new List<string> { "section", "definition", "table" },
                        Notes = "Additional query from validation gap"
                    }).ToList() ?? new()
                };

                _logger.LogInformation("Validation: complete={Complete}, addressed={Addressed}, missing={Missing}",
                    result.IsComplete, result.AddressedAspects.Count, result.MissingAspects.Count);

                return result;
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Validation LLM call failed, defaulting to complete");
        }

        // Default: assume complete
        return new ValidationResult
        {
            IsComplete = true,
            AddressedAspects = new List<string> { "all" },
            MissingAspects = new(),
            ShouldIterate = false
        };
    }

    private class ValidationResponse
    {
        [JsonPropertyName("isComplete")]
        public bool IsComplete { get; set; }

        [JsonPropertyName("addressedAspects")]
        public List<string>? AddressedAspects { get; set; }

        [JsonPropertyName("missingAspects")]
        public List<string>? MissingAspects { get; set; }

        [JsonPropertyName("suggestedAdditionalQueries")]
        public List<string>? SuggestedAdditionalQueries { get; set; }
    }
}
