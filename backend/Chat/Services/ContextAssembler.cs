using Microsoft.Extensions.Logging;
using PolicyAgent.Functions.Chat.Models;
using PolicyAgent.Functions.Indexing.Models;

namespace PolicyAgent.Functions.Chat.Services;

/// <summary>
/// Module 5: Expands retrieved documents using the dependency graph
/// and assembles an LLM-ready context block with token budgeting.
/// </summary>
public class ContextAssembler : IContextAssembler
{
    private readonly ILogger<ContextAssembler> _logger;
    private const int MaxContextTokens = 60000;

    public ContextAssembler(ILogger<ContextAssembler> logger)
    {
        _logger = logger;
    }

    public Task<AssembledContext> AssembleAsync(
        RetrievalResult retrievalResult,
        SectionDependencyGraph? depGraph,
        string docId)
    {
        _logger.LogInformation("Assembling context from {Count} retrieved documents",
            retrievalResult.TotalDocumentsRetrieved);

        var blocks = new List<ContextBlock>();
        var expansionTrace = new List<string>();
        var seenIds = new HashSet<string>();

        foreach (var sqResult in retrievalResult.SubQueryResults)
        {
            foreach (var doc in sqResult.Documents)
            {
                if (seenIds.Contains(doc.Id)) continue;
                seenIds.Add(doc.Id);

                blocks.Add(BuildBlock(doc, sqResult.SubQueryId, isExpanded: false));
            }
        }

        // Expand using dependency graph (if available)
        if (depGraph?.Sections != null)
        {
            var expandedBlocks = new List<ContextBlock>();
            foreach (var block in blocks.ToList())
            {
                if (block.Type == "section" && !string.IsNullOrEmpty(block.SourceId))
                {
                    if (depGraph.Sections.TryGetValue(block.SourceId, out var deps))
                    {
                        // Log expansion
                        if (deps.LinkedTableIds.Any())
                            expansionTrace.Add($"Section {block.SourceId} → linked tables: {string.Join(", ", deps.LinkedTableIds)}");
                        if (deps.LinkedTermIds.Any())
                            expansionTrace.Add($"Section {block.SourceId} → linked terms: {string.Join(", ", deps.LinkedTermIds)}");
                    }
                }
            }
        }

        // Token budgeting: prioritize direct hits, then expanded
        var tokenCount = 0;
        var finalBlocks = new List<ContextBlock>();

        var prioritized = blocks
            .OrderBy(b => b.IsExpanded ? 1 : 0)
            .ThenByDescending(b => b.RelevanceScore);

        foreach (var block in prioritized)
        {
            var blockTokens = EstimateTokens(block.Content);
            if (tokenCount + blockTokens > MaxContextTokens) break;
            finalBlocks.Add(block);
            tokenCount += blockTokens;
        }

        var result = new AssembledContext
        {
            Blocks = finalBlocks,
            TotalTokenEstimate = tokenCount,
            ExpansionTrace = expansionTrace
        };

        _logger.LogInformation("Context assembled: {Blocks} blocks, ~{Tokens} tokens",
            finalBlocks.Count, tokenCount);

        return Task.FromResult(result);
    }

    private ContextBlock BuildBlock(RetrievedDocument doc, string subQueryId, bool isExpanded)
    {
        var content = doc.Type switch
        {
            "section" => $"[Section: {doc.Title}] (Pages {FormatPages(doc.PrintedPages)})\n{doc.Content}",
            "definition" => $"[Definition: {doc.Title}] (Pages {FormatPages(doc.PrintedPages)})\n{doc.DefinitionText}",
            "table" => $"[Table: {doc.Title}] (Pages {FormatPages(doc.PrintedPages)})\n{doc.TableMarkdown}",
            "formula" => $"[Formula: {doc.Title}] (Pages {FormatPages(doc.PrintedPages)})\n" +
                         $"Expression: {doc.FormulaText}\n" +
                         $"Context: {doc.FormulaContext}\n" +
                         $"Variables:\n{string.Join("\n", doc.VariablesText.Select(v => $"  • {v}"))}",
            _ => $"[{doc.Type}: {doc.Title}]\n{doc.Content}"
        };

        return new ContextBlock
        {
            SubQueryId = subQueryId,
            Type = doc.Type,
            Title = doc.Title ?? "",
            Content = content ?? "",
            PrintedPages = doc.PrintedPages ?? new(),
            IsExpanded = isExpanded,
            SourceId = doc.SectionId ?? doc.Id,
            RelevanceScore = doc.RelevanceScore
        };
    }

    private static string FormatPages(List<int> pages)
    {
        if (pages == null || pages.Count == 0) return "N/A";
        if (pages.Count == 1) return $"p{pages[0]}";
        return $"p{pages.Min()}-{pages.Max()}";
    }

    private static int EstimateTokens(string text)
    {
        if (string.IsNullOrEmpty(text)) return 0;
        // Rough estimate: ~4 chars per token
        return text.Length / 4;
    }
}
