using System.Diagnostics;
using System.Text.RegularExpressions;
using PolicyAgent.Functions.Indexing.Models;
using PolicyAgent.Functions.Models;
using PolicyAgent.Functions.Services;

namespace PolicyAgent.Functions.Indexing.Services;

public class VocabularyGroundingGenerator : IVocabularyGroundingGenerator
{
    private readonly ICosmosDbService _cosmosDbService;
    private readonly ILLMService _llmService;
    private readonly bool _useLLMEnhancement;

    public VocabularyGroundingGenerator(ICosmosDbService cosmosDbService, ILLMService llmService)
    {
        _cosmosDbService = cosmosDbService;
        _llmService = llmService;
        _useLLMEnhancement = Environment.GetEnvironmentVariable("EnableLLMEnhancement")?.ToLower() == "true";
    }

    public async Task<PolicyAgent.Functions.Indexing.Models.VocabularyGrounding> GenerateAsync(string docId)
    {
        var stopwatch = Stopwatch.StartNew();

        // Get document content
        var content = await _cosmosDbService.GetContentAsync(docId);
        if (content == null)
        {
            throw new InvalidOperationException($"Document content not found for {docId}");
        }

        var grounding = new VocabularyGrounding
        {
            Meta = new VocabularyMeta
            {
                Version = "3.0",
                Generated = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ"),
                Counts = new VocabularyCounts(),
                EmbeddingPolicy = "generate_on_demand"
            }
        };

        // Extract benefit names
        grounding.BenefitNames = ExtractBenefitNames(content.Sections);

        // Build canonical terms
        grounding.CanonicalTerms = BuildCanonicalTerms(content.Sections);

        // Build definition terms
        grounding.DefinitionTerms = BuildDefinitionTerms(content.Definitions);

        // Build table catalog
        grounding.TableCatalog = BuildTableCatalog(content.Tables);

        // Build table entity index
        grounding.TableEntityIndex = BuildTableEntityIndex(content.Tables, content.Sections);

        // Build synonym map
        grounding.SynonymMap = BuildSynonymMap(grounding.CanonicalTerms, grounding.DefinitionTerms);

        // Set normalization rules
        grounding.Normalization = new NormalizationRules
        {
            Lowercase = true,
            RemovePunctuation = true,
            CollapseWhitespace = true
        };

        // Build intent hints
        grounding.IntentHints = BuildIntentHints();

        // Build embedding anchors
        grounding.EmbeddingAnchors = BuildEmbeddingAnchors(grounding.DefinitionTerms, content.Sections);

        // Calculate counts
        grounding.Meta.Counts = new VocabularyCounts
        {
            CanonicalTerms = grounding.CanonicalTerms.Count,
            Definitions = grounding.DefinitionTerms.Count,
            Synonyms = grounding.SynonymMap.Sum(kvp => kvp.Value.Count),
            EmbeddingAnchors = grounding.EmbeddingAnchors.Count
        };

        stopwatch.Stop();

        return grounding;
    }

    private List<string> ExtractBenefitNames(List<Section> sections)
    {
        var benefits = new List<string>();
        
        foreach (var section in sections)
        {
            var title = section.Title;
            if (title.Contains("benefit", StringComparison.OrdinalIgnoreCase) ||
                title.Contains("cover", StringComparison.OrdinalIgnoreCase))
            {
                benefits.Add(title);
            }
        }

        return benefits.Distinct().ToList();
    }

    private List<CanonicalTerm> BuildCanonicalTerms(List<Section> sections)
    {
        var terms = new List<CanonicalTerm>();
        var processedTerms = new HashSet<string>();

        foreach (var section in sections)
        {
            // Extract from keywords
            foreach (var keyword in section.Keywords)
            {
                var normalized = NormalizeTerm(keyword);
                if (processedTerms.Add(normalized))
                {
                    terms.Add(new CanonicalTerm
                    {
                        Term = keyword.Replace(" ", "_").ToLower(),
                        Normalized = normalized,
                        SectionIds = new List<string> { section.SectionId },
                        IntentHint = DetermineIntent(section),
                        Examples = GenerateExamples(keyword)
                    });
                }
            }

            // Extract from canonical terms
            foreach (var canonicalTerm in section.CanonicalTerms)
            {
                var normalized = NormalizeTerm(canonicalTerm);
                if (processedTerms.Add(normalized))
                {
                    terms.Add(new CanonicalTerm
                    {
                        Term = canonicalTerm.Replace(" ", "_").ToLower(),
                        Normalized = normalized,
                        SectionIds = new List<string> { section.SectionId },
                        IntentHint = DetermineIntent(section),
                        Examples = GenerateExamples(canonicalTerm)
                    });
                }
            }
        }

        return terms;
    }

    private List<PolicyAgent.Functions.Indexing.Models.DefinitionTerm> BuildDefinitionTerms(DefinitionsSection definitions)
    {
        var terms = new List<PolicyAgent.Functions.Indexing.Models.DefinitionTerm>();

        foreach (var def in definitions.Terms)
        {
            var category = DetermineCategory(def.Term, def.Definition);
            
            // Enhance with LLM categorization if enabled
            if (_useLLMEnhancement)
            {
                try
                {
                    var llmCategory = _llmService.CategorizeTerm(def.Term, def.Definition).GetAwaiter().GetResult();
                    if (!string.IsNullOrEmpty(llmCategory))
                    {
                        category = llmCategory;
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"LLM categorization failed for '{def.Term}': {ex.Message}");
                    // Fall back to rule-based categorization
                }
            }

            terms.Add(new PolicyAgent.Functions.Indexing.Models.DefinitionTerm
            {
                Term = def.Term,
                Normalized = NormalizeTerm(def.Term),
                Definition = def.Definition,
                Aliases = def.Aliases,
                Category = category,
                SectionId = def.SectionId,
                IntentHint = "definition_lookup"
            });
        }

        return terms;
    }

    private List<TableCatalog> BuildTableCatalog(List<Table> tables)
    {
        var catalog = new List<TableCatalog>();

        foreach (var table in tables)
        {
            catalog.Add(new TableCatalog
            {
                TableId = table.TableId,
                Title = table.Title,
                Headers = table.Headers,
                EntityCount = table.Rows.Count,
                IntentHint = DetermineTableIntent(table)
            });
        }

        return catalog;
    }

    private List<TableEntity> BuildTableEntityIndex(List<Table> tables, List<Section> sections)
    {
        var entities = new List<TableEntity>();

        foreach (var table in tables)
        {
            foreach (var row in table.Rows)
            {
                if (row.Any())
                {
                    var entityText = string.Join(": ", row.Take(2));
                    entities.Add(new TableEntity
                    {
                        EntityText = entityText,
                        TableId = table.TableId,
                        SectionId = table.SectionId,
                        Confidence = CalculateConfidence(entityText),
                        IntentHint = DetermineTableIntent(table)
                    });
                }
            }
        }

        return entities;
    }

    private Dictionary<string, List<string>> BuildSynonymMap(
        List<CanonicalTerm> canonicalTerms,
        List<PolicyAgent.Functions.Indexing.Models.DefinitionTerm> definitionTerms)
    {
        var synonymMap = new Dictionary<string, List<string>>();

        // Build from definition aliases
        foreach (var def in definitionTerms)
        {
            var primary = def.Normalized;
            if (def.Aliases.Any())
            {
                synonymMap[primary] = def.Aliases.Select(a => NormalizeTerm(a)).ToList();
            }
        }

        // LLM-Enhanced Synonym Generation
        if (_useLLMEnhancement)
        {
            Console.WriteLine("Using LLM-enhanced synonym generation...");
            
            // Process terms in batches for efficiency
            var batchSize = 5;
            var allTerms = canonicalTerms.Select(ct => ct.Term).Distinct().ToList();
            
            for (int i = 0; i < allTerms.Count; i += batchSize)
            {
                var batch = allTerms.Skip(i).Take(batchSize).ToList();
                var tasks = batch.Select(async term =>
                {
                    try
                    {
                        var llmSynonyms = await _llmService.GenerateSynonymsAsync(term, $"Insurance policy context: {term}");
                        
                        if (llmSynonyms?.Any() == true)
                        {
                            var normalizedTerm = NormalizeTerm(term);
                            if (!synonymMap.ContainsKey(normalizedTerm))
                            {
                                synonymMap[normalizedTerm] = new List<string>();
                            }
                            
                            foreach (var synonym in llmSynonyms)
                            {
                                var normalizedSynonym = NormalizeTerm(synonym);
                                if (!string.IsNullOrEmpty(normalizedSynonym) && 
                                    normalizedSynonym != normalizedTerm &&
                                    !synonymMap[normalizedTerm].Contains(normalizedSynonym))
                                {
                                    synonymMap[normalizedTerm].Add(normalizedSynonym);
                                }
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"LLM synonym generation failed for '{term}': {ex.Message}");
                    }
                }).ToList();

                Task.WaitAll(tasks.ToArray());
            }

            Console.WriteLine($"LLM-enhanced synonyms: {synonymMap.Sum(kvp => kvp.Value.Count)} total mappings");
        }

        // Add common insurance synonyms as fallback/supplement
        AddCommonSynonyms(synonymMap);

        return synonymMap;
    }

    private void AddCommonSynonyms(Dictionary<string, List<string>> synonymMap)
    {
        var commonSynonyms = new Dictionary<string, List<string>>
        {
            ["life cover"] = new List<string> { "life insurance", "death benefit", "life protection", "life assurance" },
            ["premium"] = new List<string> { "cost", "payment", "fee", "insurance cost", "monthly payment", "annual premium" },
            ["claim"] = new List<string> { "lodgement", "submission", "application", "claim submission" },
            ["benefit"] = new List<string> { "cover", "coverage", "protection", "payout", "sum insured" },
            ["exclusion"] = new List<string> { "not covered", "limitation", "exception", "restriction", "excluded condition" },
            ["policy"] = new List<string> { "insurance policy", "contract", "agreement", "cover" },
            ["insured"] = new List<string> { "policyholder", "life insured", "covered person", "you" },
            ["cancer"] = new List<string> { "malignant tumor", "malignancy", "carcinoma" },
            ["heart attack"] = new List<string> { "myocardial infarction", "MI", "cardiac arrest", "coronary event", "acute MI" },
            ["stroke"] = new List<string> { "cerebrovascular accident", "CVA", "brain attack" },
            ["terminal illness"] = new List<string> { "terminal disease", "life expectancy 12 months", "terminal condition" }
        };

        foreach (var (key, values) in commonSynonyms)
        {
            if (!synonymMap.ContainsKey(key))
            {
                synonymMap[key] = values;
            }
        }
    }

    private Dictionary<string, IntentHint> BuildIntentHints()
    {
        return new Dictionary<string, IntentHint>
        {
            ["definition_lookup"] = new IntentHint
            {
                Description = "User wants to understand a specific term",
                ExampleQueries = new List<string> { "What is TPD?", "Define cancer", "What does terminal illness mean?" }
            },
            ["benefit_schedule"] = new IntentHint
            {
                Description = "User wants to know about benefits and coverage",
                ExampleQueries = new List<string> { "What am I covered for?", "How much life cover?", "What benefits do I have?" }
            },
            ["exclusions"] = new IntentHint
            {
                Description = "User wants to know what's not covered",
                ExampleQueries = new List<string> { "What's not covered?", "Are there exclusions?", "What won't be paid?" }
            },
            ["claims_process"] = new IntentHint
            {
                Description = "User wants to make a claim or know the process",
                ExampleQueries = new List<string> { "How do I claim?", "Make a claim", "Claim process" }
            },
            ["premiums"] = new IntentHint
            {
                Description = "User wants to know about costs and payments",
                ExampleQueries = new List<string> { "How much does it cost?", "Premium amount", "Monthly payment" }
            },
            ["navigation"] = new IntentHint
            {
                Description = "User wants to find a specific section",
                ExampleQueries = new List<string> { "Where is the benefits section?", "Show me exclusions", "Find definitions" }
            },
            ["general"] = new IntentHint
            {
                Description = "General questions about the policy",
                ExampleQueries = new List<string> { "Tell me about this policy", "What does this cover?", "Policy overview" }
            }
        };
    }

    private List<EmbeddingAnchor> BuildEmbeddingAnchors(
        List<PolicyAgent.Functions.Indexing.Models.DefinitionTerm> definitionTerms,
        List<Section> sections)
    {
        var anchors = new List<EmbeddingAnchor>();

        // Create anchors from key definitions
        foreach (var def in definitionTerms.Take(12))
        {
            var conceptType = def.Category switch
            {
                "Medical Condition" => "medical_condition",
                "Benefit Type" => "benefit_definition",
                "Financial" => "financial",
                _ => "general"
            };

            anchors.Add(new EmbeddingAnchor
            {
                AnchorId = $"{conceptType}::{def.Normalized.Replace(" ", "_")}",
                AnchorText = $"{def.Term} - {def.Definition}",
                ConceptType = conceptType,
                SectionId = def.SectionId,
                Purpose = "Semantic search for similar concepts"
            });
        }

        return anchors;
    }

    private string DetermineIntent(Section section)
    {
        var title = (section.Title ?? "").ToLower();

        if (title.Contains("benefit") || title.Contains("cover")) return "benefit_schedule";
        if (title.Contains("exclusion") || title.Contains("not covered")) return "exclusions";
        if (title.Contains("claim")) return "claims_process";
        if (title.Contains("premium") || title.Contains("cost")) return "premiums";
        if (title.Contains("definition")) return "definition_lookup";

        return "general";
    }

    private string DetermineCategory(string term, string definition)
    {
        var defLower = definition.ToLower();
        var termLower = term.ToLower();

        if (defLower.Contains("disease") || defLower.Contains("condition") || 
            defLower.Contains("illness") || defLower.Contains("injury"))
            return "Medical Condition";

        if (termLower.Contains("benefit") || termLower.Contains("cover") || 
            termLower.Contains("insurance"))
            return "Benefit Type";

        if (termLower.Contains("premium") || termLower.Contains("cost") || 
            termLower.Contains("payment"))
            return "Financial";

        if (termLower.Contains("insured") || termLower.Contains("holder") || 
            termLower.Contains("owner"))
            return "Role";

        if (termLower.Contains("claim") || termLower.Contains("process") || 
            termLower.Contains("lodg"))
            return "Process";

        return "General";
    }

    private string DetermineTableIntent(Table table)
    {
        var title = (table.Title ?? "").ToLower();

        if (title.Contains("eligibility") || title.Contains("age")) return "eligibility";
        if (title.Contains("premium") || title.Contains("cost")) return "premiums";
        if (title.Contains("event") || title.Contains("increase")) return "benefit_schedule";
        if (title.Contains("condition") || title.Contains("trauma")) return "benefit_schedule";

        return "general";
    }

    private double CalculateConfidence(string entityText)
    {
        // Simple confidence based on content quality
        if (string.IsNullOrWhiteSpace(entityText)) return 0.0;
        if (entityText.Length < 5) return 0.7;
        if (Regex.IsMatch(entityText, @"\d")) return 0.95; // Contains numbers (likely data)
        return 0.85;
    }

    private string NormalizeTerm(string term)
    {
        return term.ToLower()
            .Replace("_", " ")
            .Trim();
    }

    private List<string> GenerateExamples(string keyword)
    {
        // Generate variations
        var examples = new List<string> { keyword };
        
        if (keyword.Contains(" "))
        {
            examples.Add(keyword.Replace(" ", "_"));
            examples.Add(keyword.Replace(" ", "-"));
        }

        return examples.Distinct().Take(3).ToList();
    }
}
