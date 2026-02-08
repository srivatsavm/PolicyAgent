using System.Text.Json;
using Microsoft.Extensions.Logging;
using PolicyAgent.Functions.Chat.Models;
using PolicyAgent.Functions.Indexing.Models;

namespace PolicyAgent.Functions.Chat.Services;

/// <summary>
/// Module 2: Maps user language → PDS canonical language using VocabularyMicro
/// and LLM-based resolution. Three-tier: exact match → fuzzy → LLM.
/// </summary>
public class QueryRewriter : IQueryRewriter
{
    private readonly ChatLlmClient _llm;
    private readonly ILogger<QueryRewriter> _logger;

    public QueryRewriter(ILogger<QueryRewriter> logger)
    {
        _llm = new ChatLlmClient(logger);
        _logger = logger;
    }

    public async Task<RewriteResult> RewriteAsync(
        SpanExtractionResult spans,
        VocabularyMicro? vocabMicro,
        string docId)
    {
        _logger.LogInformation("Rewriting query with {SpanCount} spans for doc {DocId}", spans.Spans.Count, docId);

        var resolvedEntities = new List<ResolvedEntity>();

        foreach (var span in spans.Spans)
        {
            var resolved = TryResolveLocally(span, vocabMicro);
            if (resolved != null)
            {
                resolvedEntities.Add(resolved);
                continue;
            }

            // Unresolved spans will be handled by LLM
        }

        // Use LLM to rewrite the query using resolved entities
        var rewrittenQuery = await RewriteWithLlmAsync(spans.OriginalQuery, resolvedEntities, vocabMicro);
        var intentHints = DetermineIntentHints(resolvedEntities, spans.OriginalQuery);
        var needsDecomposition = DetermineDecomposition(resolvedEntities, intentHints, spans.OriginalQuery);

        var result = new RewriteResult
        {
            OriginalQuery = spans.OriginalQuery,
            RewrittenQuery = rewrittenQuery,
            ResolvedEntities = resolvedEntities,
            IntentHints = intentHints,
            NeedsDecomposition = needsDecomposition,
            Confidence = resolvedEntities.Count > 0 ? resolvedEntities.Average(e => e.Confidence) : 0.5
        };

        _logger.LogInformation("Rewrite complete: {Original} → {Rewritten}, entities={Count}, decompose={Decompose}",
            result.OriginalQuery, result.RewrittenQuery, resolvedEntities.Count, needsDecomposition);

        return result;
    }

    private ResolvedEntity? TryResolveLocally(CandidateSpan span, VocabularyMicro? vocab)
    {
        if (vocab == null) return null;
        var normalized = span.Normalized;

        // Tier 1a: Check synonym map
        if (vocab.TopSynonyms != null)
        {
            foreach (var (key, targets) in vocab.TopSynonyms)
            {
                if (key.Equals(normalized, StringComparison.OrdinalIgnoreCase) ||
                    targets.Any(t => t.Equals(normalized, StringComparison.OrdinalIgnoreCase)))
                {
                    return new ResolvedEntity
                    {
                        Raw = span.Text,
                        ResolvedAs = key,
                        RecordType = "synonym",
                        Confidence = 0.90,
                        Evidence = new List<string> { $"Synonym match: {normalized} → {key}" }
                    };
                }
            }
        }

        // Tier 1b: Check canonical terms
        var termMatch = vocab.CanonicalTerms?.FirstOrDefault(t =>
            t.Term.Equals(normalized, StringComparison.OrdinalIgnoreCase));
        if (termMatch != null)
        {
            return new ResolvedEntity
            {
                Raw = span.Text,
                ResolvedAs = termMatch.Term,
                RecordType = "canonical_concept",
                MappedIds = new ResolvedIds { SectionIds = termMatch.SectionIds ?? new() },
                Confidence = 0.90,
                Evidence = new List<string> { $"Canonical term: {termMatch.Term}" }
            };
        }

        // Tier 1c: Check definition terms
        var defMatch = vocab.DefinitionTerms?.FirstOrDefault(d =>
            d.Term.Equals(normalized, StringComparison.OrdinalIgnoreCase) ||
            (d.Aliases?.Any(a => a.Equals(normalized, StringComparison.OrdinalIgnoreCase)) == true));
        if (defMatch != null)
        {
            return new ResolvedEntity
            {
                Raw = span.Text,
                ResolvedAs = defMatch.Term,
                RecordType = "definition_term",
                Confidence = 0.90,
                Evidence = new List<string> { $"Definition term: {defMatch.Term}" }
            };
        }

        // Tier 1d: Check benefit names
        if (vocab.BenefitNames != null)
        {
            var benefitMatch = vocab.BenefitNames.FirstOrDefault(b =>
                b.Equals(normalized, StringComparison.OrdinalIgnoreCase) ||
                b.Replace(" ", "").Equals(normalized.Replace(" ", ""), StringComparison.OrdinalIgnoreCase));
            if (benefitMatch != null)
            {
                return new ResolvedEntity
                {
                    Raw = span.Text,
                    ResolvedAs = benefitMatch,
                    RecordType = "benefit_name",
                    Confidence = 0.85,
                    Evidence = new List<string> { $"Benefit name: {benefitMatch}" }
                };
            }
        }

        return null;
    }

    private async Task<string> RewriteWithLlmAsync(string originalQuery, List<ResolvedEntity> resolved, VocabularyMicro? vocab)
    {
        var resolvedSummary = resolved.Count > 0
            ? string.Join("\n", resolved.Select(e => $"  - '{e.Raw}' → '{e.ResolvedAs}' ({e.RecordType})"))
            : "  (none resolved)";

        var vocabContext = "";
        if (vocab != null)
        {
            var benefits = vocab.BenefitNames != null ? string.Join(", ", vocab.BenefitNames.Take(10)) : "";
            var terms = vocab.CanonicalTerms != null ? string.Join(", ", vocab.CanonicalTerms.Take(10).Select(t => t.Term)) : "";
            vocabContext = $"\nAvailable benefit names: {benefits}\nAvailable terms: {terms}";
        }

        var systemPrompt = @"You are a PDS query rewriter. Rewrite the user's question using the resolved policy terms.
Output ONLY the rewritten query as a single line of text, no JSON, no explanation.";

        var userPrompt = $@"Original question: ""{originalQuery}""
Resolved terms:
{resolvedSummary}
{vocabContext}

Rewrite the question using formal policy terminology. Keep it concise.";

        var result = await _llm.CompleteAsync(systemPrompt, userPrompt, temperature: 0.2f, maxTokens: 200);
        return string.IsNullOrWhiteSpace(result) ? originalQuery : result.Trim().Trim('"');
    }

    private List<string> DetermineIntentHints(List<ResolvedEntity> entities, string query)
    {
        var hints = new List<string>();
        var lowerQuery = query.ToLowerInvariant();

        if (lowerQuery.Contains("how much") || lowerQuery.Contains("benefit") || lowerQuery.Contains("pay"))
            hints.Add("benefit_schedule");
        if (lowerQuery.Contains("what is") || lowerQuery.Contains("define") || lowerQuery.Contains("meaning"))
            hints.Add("definition_lookup");
        if (lowerQuery.Contains("covered") || lowerQuery.Contains("eligible") || lowerQuery.Contains("qualify"))
            hints.Add("eligibility");
        if (lowerQuery.Contains("wait") || lowerQuery.Contains("period"))
            hints.Add("waiting_period");
        if (lowerQuery.Contains("premium") || lowerQuery.Contains("cost") || lowerQuery.Contains("price"))
            hints.Add("premium");
        if (lowerQuery.Contains("exclusion") || lowerQuery.Contains("won't pay") || lowerQuery.Contains("not covered"))
            hints.Add("exclusions");

        if (hints.Count == 0)
            hints.Add("general_inquiry");

        return hints.Distinct().ToList();
    }

    private bool DetermineDecomposition(List<ResolvedEntity> entities, List<string> intents, string query)
    {
        return entities.Count > 1 ||
               intents.Distinct().Count() > 1 ||
               query.Contains(" and ", StringComparison.OrdinalIgnoreCase) ||
               query.Contains(" also ", StringComparison.OrdinalIgnoreCase);
    }
}
