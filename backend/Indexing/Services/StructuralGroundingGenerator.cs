using System.Diagnostics;
using System.Text.RegularExpressions;
using PolicyAgent.Functions.Indexing.Models;
using PolicyAgent.Functions.Models;
using PolicyAgent.Functions.Services;

namespace PolicyAgent.Functions.Indexing.Services;

public class StructuralGroundingGenerator : IStructuralGroundingGenerator
{
    private readonly ICosmosDbService _cosmosDbService;

    public StructuralGroundingGenerator(ICosmosDbService cosmosDbService)
    {
        _cosmosDbService = cosmosDbService;
    }

    public async Task<StructuralGrounding> GenerateAsync(string docId)
    {
        var stopwatch = Stopwatch.StartNew();

        // Get document content
        var content = await _cosmosDbService.GetContentAsync(docId);
        if (content == null)
        {
            throw new InvalidOperationException($"Document content not found for {docId}");
        }

        var metadata = await _cosmosDbService.GetMetadataAsync(docId);
        
        var grounding = new StructuralGrounding
        {
            Meta = new StructuralMeta
            {
                Version = "2.0",
                Generated = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ"),
                SourceFile = metadata?.Title ?? docId,
                SourceSha256 = GenerateHash(docId),
                ProcessingTime = "", // Will be set at the end
                Counts = new StructuralCounts()
            }
        };

        // Build section hierarchy
        grounding.SectionHierarchy = BuildHierarchy(content.Sections, content.Toc);
        
        // Build navigation map
        grounding.NavigationMap = BuildNavigationMap(content.Sections, content.Toc);
        
        // Build section index
        grounding.SectionIndex = BuildSectionIndex(content.Sections, content.Tables);
        
        // Build cross-references
        grounding.CrossReferences = BuildCrossReferences(content.Sections, content.Definitions);
        
        // Build table-section map
        grounding.TableSectionMap = BuildTableSectionMap(content.Tables);

        // Calculate counts
        grounding.Meta.Counts = CalculateCounts(grounding);
        
        stopwatch.Stop();
        grounding.Meta.ProcessingTime = $"{stopwatch.Elapsed.TotalSeconds:F1}s";

        return grounding;
    }

    private List<HierarchyNode> BuildHierarchy(List<Section> sections, List<TocItem> toc)
    {
        var nodes = new List<HierarchyNode>();
        var sectionDict = sections.ToDictionary(s => s.SectionId);

        foreach (var section in sections.OrderBy(s => s.SectionId))
        {
            var node = new HierarchyNode
            {
                SectionId = section.SectionId,
                Title = section.Title,
                Level = section.Level,
                ParentId = section.ParentSectionId,
                Children = section.ChildSectionIds,
                Order = nodes.Count
            };
            nodes.Add(node);
        }

        return nodes;
    }

    private NavigationMap BuildNavigationMap(List<Section> sections, List<TocItem> toc)
    {
        var navMap = new NavigationMap();

        // Intent-based navigation
        var byIntent = new Dictionary<string, List<string>>();
        
        foreach (var section in sections)
        {
            var intent = DetermineIntent(section);
            if (!byIntent.ContainsKey(intent))
            {
                byIntent[intent] = new List<string>();
            }
            byIntent[intent].Add(section.SectionId);
        }
        navMap.ByIntent = byIntent;

        // Keyword-based navigation
        var byKeyword = new Dictionary<string, List<string>>();
        foreach (var section in sections)
        {
            foreach (var keyword in section.Keywords)
            {
                var normalizedKeyword = keyword.ToLower();
                if (!byKeyword.ContainsKey(normalizedKeyword))
                {
                    byKeyword[normalizedKeyword] = new List<string>();
                }
                if (!byKeyword[normalizedKeyword].Contains(section.SectionId))
                {
                    byKeyword[normalizedKeyword].Add(section.SectionId);
                }
            }
        }
        navMap.ByKeyword = byKeyword;

        // Quick access
        navMap.QuickAccess = new List<QuickAccessItem>
        {
            new() { Label = "Benefits", SectionId = FindSectionByKeyword(sections, "benefit"), Icon = "🎁" },
            new() { Label = "Exclusions", SectionId = FindSectionByKeyword(sections, "exclusion"), Icon = "🚫" },
            new() { Label = "Claims", SectionId = FindSectionByKeyword(sections, "claim"), Icon = "📋" },
            new() { Label = "Premiums", SectionId = FindSectionByKeyword(sections, "premium"), Icon = "💰" },
            new() { Label = "Definitions", SectionId = FindSectionByKeyword(sections, "definition"), Icon = "📖" }
        }.Where(q => !string.IsNullOrEmpty(q.SectionId)).ToList();

        return navMap;
    }

    private Dictionary<string, SectionIndexEntry> BuildSectionIndex(List<Section> sections, List<Table> tables)
    {
        var index = new Dictionary<string, SectionIndexEntry>();

        foreach (var section in sections)
        {
            var entry = new SectionIndexEntry
            {
                Title = section.Title,
                PageRange = $"{section.PageRange.Start}-{section.PageRange.End}",
                Keywords = section.Keywords,
                RelatedSections = FindRelatedSections(section, sections),
                TableIds = tables.Where(t => t.SectionId == section.SectionId).Select(t => t.TableId).ToList()
            };
            index[section.SectionId] = entry;
        }

        return index;
    }

    private List<CrossReference> BuildCrossReferences(List<Section> sections, DefinitionsSection definitions)
    {
        var crossRefs = new List<CrossReference>();

        // Parent-child references
        foreach (var section in sections.Where(s => s.ParentSectionId != null))
        {
            crossRefs.Add(new CrossReference
            {
                FromSection = section.ParentSectionId!,
                ToSection = section.SectionId,
                Type = "parent_child",
                Context = $"{section.Title} is a sub-section",
                ReferencedTerms = new List<string>()
            });
        }

        // Definition references
        foreach (var section in sections)
        {
            var defTerms = definitions.Terms
                .Where(t => section.Content.Contains(t.Term, StringComparison.OrdinalIgnoreCase))
                .Select(t => t.Term)
                .ToList();

            if (defTerms.Any())
            {
                crossRefs.Add(new CrossReference
                {
                    FromSection = section.SectionId,
                    ToSection = definitions.DefinitionsSectionId,
                    Type = "definition_reference",
                    Context = "Section references defined terms",
                    ReferencedTerms = defTerms
                });
            }
        }

        // Exclusion references
        var exclusionSection = sections.FirstOrDefault(s => 
            (s.Title ?? "").Contains("exclusion", StringComparison.OrdinalIgnoreCase) || 
            (s.Title ?? "").Contains("not covered", StringComparison.OrdinalIgnoreCase));

        if (exclusionSection != null)
        {
            var benefitSections = sections.Where(s => 
                (s.Title ?? "").Contains("benefit", StringComparison.OrdinalIgnoreCase) ||
                (s.Title ?? "").Contains("cover", StringComparison.OrdinalIgnoreCase)).ToList();

            foreach (var benefitSection in benefitSections)
            {
                crossRefs.Add(new CrossReference
                {
                    FromSection = exclusionSection.SectionId,
                    ToSection = benefitSection.SectionId,
                    Type = "exclusion_reference",
                    Context = "Exclusions apply to this benefit",
                    ReferencedTerms = new List<string>()
                });
            }
        }

        return crossRefs;
    }

    private Dictionary<string, TableSectionMapping> BuildTableSectionMap(List<Table> tables)
    {
        var map = new Dictionary<string, TableSectionMapping>();

        foreach (var table in tables)
        {
            map[table.TableId] = new TableSectionMapping
            {
                Title = table.Title,
                SectionId = table.SectionId,
                Purpose = DetermineTablePurpose(table)
            };
        }

        return map;
    }

    private StructuralCounts CalculateCounts(StructuralGrounding grounding)
    {
        return new StructuralCounts
        {
            TotalSections = grounding.SectionHierarchy.Count,
            Level1 = grounding.SectionHierarchy.Count(n => n.Level == 1),
            Level2 = grounding.SectionHierarchy.Count(n => n.Level == 2),
            Level3 = grounding.SectionHierarchy.Count(n => n.Level == 3),
            CrossReferences = grounding.CrossReferences.Count,
            Tables = grounding.TableSectionMap.Count
        };
    }

    private string DetermineIntent(Section section)
    {
        var title = (section.Title ?? "").ToLower();
        var content = (section.Content ?? "").ToLower();

        if (title.Contains("benefit") || title.Contains("cover")) return "benefit_schedule";
        if (title.Contains("exclusion") || title.Contains("not covered")) return "exclusions";
        if (title.Contains("claim") || title.Contains("lodging")) return "claims_process";
        if (title.Contains("premium") || title.Contains("cost") || title.Contains("payment")) return "premiums";
        if (title.Contains("definition")) return "definitions";

        return "general";
    }

    private string FindSectionByKeyword(List<Section> sections, string keyword)
    {
        return sections.FirstOrDefault(s => 
            (s.Title ?? "").Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
            (s.Keywords ?? new List<string>()).Any(k => k.Contains(keyword, StringComparison.OrdinalIgnoreCase))
        )?.SectionId ?? string.Empty;
    }

    private List<string> FindRelatedSections(Section section, List<Section> allSections)
    {
        var related = new List<string>();

        // Add parent
        if (!string.IsNullOrEmpty(section.ParentSectionId))
        {
            related.Add(section.ParentSectionId);
        }

        // Add children
        related.AddRange(section.ChildSectionIds);

        // Add sections with shared keywords
        var sectionKeywords = section.Keywords ?? new List<string>();
        var sharedKeywordSections = allSections
            .Where(s => s.SectionId != section.SectionId && 
                       (s.Keywords ?? new List<string>()).Intersect(sectionKeywords).Any())
            .Select(s => s.SectionId)
            .Take(3);
        related.AddRange(sharedKeywordSections);

        return related.Distinct().ToList();
    }

    private string DetermineTablePurpose(Table table)
    {
        var title = (table.Title ?? "").ToLower();
        
        if (title.Contains("eligibility") || title.Contains("age")) return "Shows eligibility criteria and limits";
        if (title.Contains("premium") || title.Contains("cost")) return "Premium calculation reference";
        if (title.Contains("event") || title.Contains("increase")) return "Lists applicable life events";
        if (title.Contains("condition") || title.Contains("trauma")) return "Complete list of covered conditions";
        
        return "Reference table";
    }

    private string GenerateHash(string input)
    {
        using var sha256 = System.Security.Cryptography.SHA256.Create();
        var hashBytes = sha256.ComputeHash(System.Text.Encoding.UTF8.GetBytes(input));
        return BitConverter.ToString(hashBytes).Replace("-", "").ToLower();
    }
}
