using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using PolicyAgent.Functions.Chat.Models;

namespace PolicyAgent.Functions.Chat.Services;

/// <summary>
/// Module 3: Splits a rewritten query into focused sub-queries,
/// each targeting specific artefact types and IDs.
/// </summary>
public class QueryDecomposer : IQueryDecomposer
{
    private readonly ChatLlmClient _llm;
    private readonly ILogger<QueryDecomposer> _logger;

    public QueryDecomposer(ILogger<QueryDecomposer> logger)
    {
        _llm = new ChatLlmClient(logger);
        _logger = logger;
    }

    public async Task<DecompositionResult> DecomposeAsync(RewriteResult rewriteResult)
    {
        _logger.LogInformation("Decomposing query: NeedsDecomposition={Needs}", rewriteResult.NeedsDecomposition);

        if (!rewriteResult.NeedsDecomposition)
        {
            // Single sub-query — no decomposition needed
            return new DecompositionResult
            {
                SubQueries = new List<SubQuery>
                {
                    new SubQuery
                    {
                        SubQueryId = "SQ1",
                        Intent = rewriteResult.IntentHints.FirstOrDefault() ?? "general_inquiry",
                        Question = rewriteResult.RewrittenQuery,
                        ArtifactTypes = new List<string> { "section", "definition", "table" },
                        Targets = BuildTargetsFromEntities(rewriteResult.ResolvedEntities),
                        Notes = "Single query — no decomposition needed"
                    }
                }
            };
        }

        try
        {
            var systemPrompt = @"You are a PDS query decomposition engine. Given a rewritten insurance query with 
resolved entities and routing targets, split it into focused sub-queries.

Rules:
1. Create ONE sub-query per distinct concept/entity group
2. Create SEPARATE sub-queries for different intents (definition vs schedule vs eligibility)
3. Each sub-query must specify artifactTypes (section, table, definition, formula)
4. If entities share same section/table, combine them
5. Include a definition sub-query when defined terms are involved
6. Maximum 5 sub-queries

Output ONLY valid JSON:
{
  ""subQueries"": [
    {
      ""subQueryId"": ""SQ1"",
      ""intent"": ""benefit_schedule"",
      ""question"": ""question text"",
      ""artifactTypes"": [""section"", ""table""],
      ""notes"": ""explanation""
    }
  ]
}";

            var entityJson = JsonSerializer.Serialize(rewriteResult.ResolvedEntities.Select(e => new
            {
                raw = e.Raw,
                resolvedAs = e.ResolvedAs,
                recordType = e.RecordType,
                sectionIds = e.MappedIds?.SectionIds,
                tableIds = e.MappedIds?.TableIds,
                termIds = e.MappedIds?.TermIds
            }));

            var userPrompt = $@"Rewritten query: ""{rewriteResult.RewrittenQuery}""
Original query: ""{rewriteResult.OriginalQuery}""
Intent hints: {JsonSerializer.Serialize(rewriteResult.IntentHints)}
Resolved entities: {entityJson}

Decompose this into focused sub-queries.";

            var response = await _llm.CompleteAsync(systemPrompt, userPrompt, temperature: 0.2f, maxTokens: 1500);
            var parsed = ChatLlmClient.ParseJsonResponse<DecompositionResponse>(response);

            if (parsed?.SubQueries != null && parsed.SubQueries.Count > 0)
            {
                var result = new DecompositionResult
                {
                    SubQueries = parsed.SubQueries.Select((sq, i) => new SubQuery
                    {
                        SubQueryId = sq.SubQueryId ?? $"SQ{i + 1}",
                        Intent = sq.Intent ?? "general_inquiry",
                        Question = sq.Question ?? rewriteResult.RewrittenQuery,
                        ArtifactTypes = sq.ArtifactTypes ?? new List<string> { "section" },
                        Notes = sq.Notes ?? "",
                        Targets = sq.Targets?.Select(t => new RetrievalTarget
                        {
                            Type = t.Type ?? "section",
                            Id = t.Id ?? "",
                            RowHints = t.RowHints ?? new()
                        }).ToList() ?? new()
                    }).Take(5).ToList()
                };

                _logger.LogInformation("Decomposed into {Count} sub-queries", result.SubQueries.Count);
                return result;
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "LLM decomposition failed, using fallback");
        }

        // Fallback: single sub-query
        return new DecompositionResult
        {
            SubQueries = new List<SubQuery>
            {
                new SubQuery
                {
                    SubQueryId = "SQ1",
                    Intent = rewriteResult.IntentHints.FirstOrDefault() ?? "general_inquiry",
                    Question = rewriteResult.RewrittenQuery,
                    ArtifactTypes = new List<string> { "section", "definition", "table" },
                    Targets = BuildTargetsFromEntities(rewriteResult.ResolvedEntities),
                    Notes = "Fallback: single sub-query"
                }
            }
        };
    }

    private List<RetrievalTarget> BuildTargetsFromEntities(List<ResolvedEntity> entities)
    {
        var targets = new List<RetrievalTarget>();
        foreach (var entity in entities)
        {
            if (entity.MappedIds?.SectionIds != null)
            {
                foreach (var sid in entity.MappedIds.SectionIds)
                    targets.Add(new RetrievalTarget { Type = "section", Id = sid });
            }
            if (entity.MappedIds?.TableIds != null)
            {
                foreach (var tid in entity.MappedIds.TableIds)
                    targets.Add(new RetrievalTarget { Type = "table", Id = tid });
            }
            if (entity.MappedIds?.TermIds != null)
            {
                foreach (var tid in entity.MappedIds.TermIds)
                    targets.Add(new RetrievalTarget { Type = "definition", Id = tid });
            }
        }
        return targets;
    }

    // Internal DTOs for LLM response parsing
    private class DecompositionResponse
    {
        [JsonPropertyName("subQueries")]
        public List<SubQueryDto>? SubQueries { get; set; }
    }

    private class SubQueryDto
    {
        [JsonPropertyName("subQueryId")]
        public string? SubQueryId { get; set; }

        [JsonPropertyName("intent")]
        public string? Intent { get; set; }

        [JsonPropertyName("question")]
        public string? Question { get; set; }

        [JsonPropertyName("artifactTypes")]
        public List<string>? ArtifactTypes { get; set; }

        [JsonPropertyName("notes")]
        public string? Notes { get; set; }

        [JsonPropertyName("targets")]
        public List<TargetDto>? Targets { get; set; }
    }

    private class TargetDto
    {
        [JsonPropertyName("type")]
        public string? Type { get; set; }

        [JsonPropertyName("id")]
        public string? Id { get; set; }

        [JsonPropertyName("rowHints")]
        public List<string>? RowHints { get; set; }
    }
}
