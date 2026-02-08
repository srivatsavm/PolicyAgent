using Microsoft.Extensions.Logging;
using PolicyAgent.Functions.Indexing.Models;

namespace PolicyAgent.Functions.Indexing.Services;

/// <summary>
/// Generates a compact vocabulary (~3-5KB) for LLM context windows.
/// Projects the full vocabulary grounding into a minimal representation.
/// </summary>
public class VocabularyMicroGenerator : IVocabularyMicroGenerator
{
    public VocabularyMicro Generate(VocabularyGrounding fullVocab)
    {
        return new VocabularyMicro
        {
            BenefitNames = fullVocab.BenefitNames?.ToList() ?? new List<string>(),

            CanonicalTerms = (fullVocab.CanonicalTerms ?? new List<CanonicalTerm>())
                .Select(t => new MicroCanonicalTerm
                {
                    Term = t.Term,
                    SectionIds = t.SectionIds?.ToList() ?? new List<string>()
                })
                .ToList(),

            DefinitionTerms = (fullVocab.DefinitionTerms ?? new List<Indexing.Models.DefinitionTerm>())
                .Select(t => new MicroDefinitionTerm
                {
                    Term = t.Term,
                    Aliases = t.Aliases?.ToList() ?? new List<string>()
                })
                .ToList(),

            TableCatalog = (fullVocab.TableCatalog ?? new List<TableCatalog>())
                .Select(t => new MicroTableCatalog
                {
                    TableId = t.TableId,
                    Title = t.Title,
                    Headers = t.Headers?.ToList() ?? new List<string>()
                })
                .ToList(),

            TopEntities = (fullVocab.TableEntityIndex ?? new List<TableEntity>())
                .Select(e => e.EntityText)
                .Where(e => !string.IsNullOrEmpty(e))
                .Distinct()
                .Take(50)
                .ToList(),

            TopSynonyms = (fullVocab.SynonymMap ?? new Dictionary<string, List<string>>())
                .Take(60)
                .ToDictionary(
                    kv => kv.Key,
                    kv => kv.Value?.Take(2).ToList() ?? new List<string>()
                ),

            EmbeddingAnchors = (fullVocab.EmbeddingAnchors ?? new List<EmbeddingAnchor>())
                .Select(a => new MicroAnchor
                {
                    Id = a.AnchorId,
                    Text = a.AnchorText
                })
                .ToList()
        };
    }
}
