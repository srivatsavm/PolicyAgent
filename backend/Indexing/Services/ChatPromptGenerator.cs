using Microsoft.Extensions.Logging;
using PolicyAgent.Functions.Indexing.Models;
using PolicyAgent.Functions.Models;

namespace PolicyAgent.Functions.Indexing.Services;

/// <summary>
/// Generates a per-PDS chat system prompt template.
/// Pre-builds the prompt so it doesn't have to be reconstructed on every chat message.
/// </summary>
public class ChatPromptGenerator : IChatPromptGenerator
{
    public ChatPromptTemplate Generate(
        StructuralGrounding structural,
        VocabularyGrounding vocabulary,
        DocumentMetadata metadata)
    {
        // Build section outline from hierarchy
        var sectionOutline = BuildSectionOutline(structural);

        // Build benefit names list
        var benefitNames = vocabulary.BenefitNames ?? new List<string>();
        var benefitsList = benefitNames.Count > 0
            ? string.Join(", ", benefitNames)
            : "Not specified";

        // Get statistics
        var stats = metadata.Statistics ?? new DocumentStatistics();

        // Build document summary
        var documentSummary = $"The \"{metadata.Title}\" PDS issued by {metadata.Issuer} covers " +
            $"{stats.TotalSections} sections with {stats.TotalDefinitions} defined terms, " +
            $"{stats.TotalTables} tables, and {stats.TotalFormulas} formulas. " +
            $"Benefits include: {benefitsList}.";

        // Build the full system prompt
        var systemPrompt = $@"You are an expert insurance policy assistant specializing in the ""{metadata.Title}"" Product Disclosure Statement (PDS) issued by {metadata.Issuer}.

Document overview:
- {stats.TotalSections} sections
- {stats.TotalDefinitions} defined terms
- {stats.TotalTables} tables
- {stats.TotalFormulas} formulas

Benefits covered: {benefitsList}

Section outline:
{sectionOutline}

Rules:
1. Answer ONLY based on retrieved context. Never invent policy terms or coverage details.
2. For every claim, cite the page number in square brackets, e.g., [p18].
3. If information is not found in the retrieved context, explicitly state ""This information was not found in the retrieved PDS sections.""
4. When referencing tables, present the relevant rows faithfully.
5. When referencing formulas, show the formula expression and explain each variable.
6. Use the document's defined terms precisely — do not paraphrase defined terms.
7. When a question is ambiguous, ask for clarification rather than assuming.
8. Always provide the section title and page reference for the source of your answer.";

        return new ChatPromptTemplate
        {
            SystemPrompt = systemPrompt,
            DocumentSummary = documentSummary,
            BenefitNames = benefitNames,
            SectionOutline = sectionOutline
        };
    }

    private string BuildSectionOutline(StructuralGrounding structural)
    {
        if (structural.SectionHierarchy == null || structural.SectionHierarchy.Count == 0)
            return "No sections available.";

        var lines = new List<string>();
        var ordered = structural.SectionHierarchy
            .OrderBy(h => h.Order)
            .ToList();

        foreach (var node in ordered)
        {
            var indent = new string(' ', (node.Level - 1) * 2);
            var pageInfo = "";

            if (structural.SectionIndex != null &&
                structural.SectionIndex.TryGetValue(node.SectionId, out var indexEntry))
            {
                if (!string.IsNullOrEmpty(indexEntry.PageRange))
                    pageInfo = $" ({indexEntry.PageRange})";
            }

            lines.Add($"{indent}{node.Order}. {node.Title}{pageInfo}");
        }

        return string.Join("\n", lines);
    }
}
