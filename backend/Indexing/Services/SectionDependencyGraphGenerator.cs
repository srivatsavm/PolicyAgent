using Microsoft.Extensions.Logging;
using PolicyAgent.Functions.Indexing.Models;
using PolicyAgent.Functions.Services;

namespace PolicyAgent.Functions.Indexing.Services;

/// <summary>
/// Generates the section dependency graph from DocumentContent.
/// Maps each section to linked tables, formulas, definitions, and cross-references.
/// </summary>
public class SectionDependencyGraphGenerator : ISectionDependencyGraphGenerator
{
    private readonly ICosmosDbService _cosmosService;
    private readonly ILogger<SectionDependencyGraphGenerator> _logger;

    public SectionDependencyGraphGenerator(
        ICosmosDbService cosmosService,
        ILogger<SectionDependencyGraphGenerator> logger)
    {
        _cosmosService = cosmosService;
        _logger = logger;
    }

    public async Task<SectionDependencyGraph> GenerateAsync(string docId)
    {
        _logger.LogInformation("Generating section dependency graph for {DocId}", docId);

        var content = await _cosmosService.GetContentAsync(docId)
            ?? throw new InvalidOperationException($"DocumentContent not found for {docId}");

        var graph = new SectionDependencyGraph { DocId = docId };

        // Initialize all sections
        foreach (var section in content.Sections)
        {
            graph.Sections[section.SectionId] = new SectionDependencies
            {
                SectionId = section.SectionId,
                Title = section.Title,
                ParentSectionId = section.ParentSectionId,
                ChildSectionIds = section.ChildSectionIds?.ToList() ?? new List<string>()
            };
        }

        // 1. Tables → Sections
        if (content.Tables != null)
        {
            foreach (var table in content.Tables)
            {
                if (string.IsNullOrEmpty(table.SectionId)) continue;

                if (graph.Sections.TryGetValue(table.SectionId, out var secDep))
                {
                    if (!secDep.LinkedTableIds.Contains(table.TableId))
                        secDep.LinkedTableIds.Add(table.TableId);
                }

                // Build reverse map
                if (!graph.TableToSections.ContainsKey(table.TableId))
                    graph.TableToSections[table.TableId] = new List<string>();
                if (!graph.TableToSections[table.TableId].Contains(table.SectionId))
                    graph.TableToSections[table.TableId].Add(table.SectionId);
            }
        }

        // 2. Formulas → Sections
        if (content.Formulas != null)
        {
            foreach (var formula in content.Formulas)
            {
                if (string.IsNullOrEmpty(formula.SectionId)) continue;

                if (graph.Sections.TryGetValue(formula.SectionId, out var secDep))
                {
                    if (!secDep.LinkedFormulaIds.Contains(formula.FormulaId))
                        secDep.LinkedFormulaIds.Add(formula.FormulaId);
                }

                // Build reverse map
                if (!graph.FormulaToSections.ContainsKey(formula.FormulaId))
                    graph.FormulaToSections[formula.FormulaId] = new List<string>();
                if (!graph.FormulaToSections[formula.FormulaId].Contains(formula.SectionId))
                    graph.FormulaToSections[formula.FormulaId].Add(formula.SectionId);
            }
        }

        // 3. Definitions → Sections (via section references)
        foreach (var section in content.Sections)
        {
            if (section.References == null) continue;

            foreach (var reference in section.References)
            {
                if (graph.Sections.TryGetValue(section.SectionId, out var secDep))
                {
                    if (reference.ReferenceType == "definition-term" && !string.IsNullOrEmpty(reference.DefinitionTerm))
                    {
                        var termId = $"term::{Slugify(reference.DefinitionTerm)}";
                        if (!secDep.LinkedTermIds.Contains(termId))
                            secDep.LinkedTermIds.Add(termId);

                        // Build reverse map
                        if (!graph.DefinitionToSections.ContainsKey(termId))
                            graph.DefinitionToSections[termId] = new List<string>();
                        if (!graph.DefinitionToSections[termId].Contains(section.SectionId))
                            graph.DefinitionToSections[termId].Add(section.SectionId);
                    }
                    else if (reference.ReferenceType == "section" && !string.IsNullOrEmpty(reference.SectionRefId))
                    {
                        if (!secDep.CrossReferencedSectionIds.Contains(reference.SectionRefId))
                            secDep.CrossReferencedSectionIds.Add(reference.SectionRefId);
                    }
                }
            }
        }

        // 4. Also link definitions from the definitions section
        if (content.Definitions?.Terms != null)
        {
            var defSectionId = content.Definitions.DefinitionsSectionId;
            foreach (var term in content.Definitions.Terms)
            {
                var termId = $"term::{Slugify(term.Term)}";
                var sectionId = !string.IsNullOrEmpty(term.SectionId) ? term.SectionId : defSectionId;

                if (!string.IsNullOrEmpty(sectionId) && graph.Sections.TryGetValue(sectionId, out var secDep))
                {
                    if (!secDep.LinkedTermIds.Contains(termId))
                        secDep.LinkedTermIds.Add(termId);
                }

                if (!graph.DefinitionToSections.ContainsKey(termId))
                    graph.DefinitionToSections[termId] = new List<string>();
                if (!string.IsNullOrEmpty(sectionId) && !graph.DefinitionToSections[termId].Contains(sectionId))
                    graph.DefinitionToSections[termId].Add(sectionId);
            }
        }

        _logger.LogInformation("Dependency graph generated: {SectionCount} sections, {TableLinks} table links, {FormulaLinks} formula links, {TermLinks} term links",
            graph.Sections.Count,
            graph.TableToSections.Count,
            graph.FormulaToSections.Count,
            graph.DefinitionToSections.Count);

        return graph;
    }

    private static string Slugify(string text)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;
        return text.ToLowerInvariant()
            .Replace(" ", "-")
            .Replace("'", "")
            .Replace("\"", "")
            .Replace(",", "")
            .Replace(".", "")
            .Replace("(", "")
            .Replace(")", "");
    }
}
