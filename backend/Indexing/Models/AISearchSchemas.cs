namespace PolicyAgent.Functions.Indexing.Models;

/// <summary>
/// Static AI Search index schema definitions for programmatic index creation.
/// </summary>
public static class AISearchSchemas
{
    /// <summary>
    /// Schema for the policy-knowledge-v1 index.
    /// </summary>
    public static object GetKnowledgeIndexSchema(string openAIEndpoint, string embeddingDeployment)
    {
        return new
        {
            name = "policy-knowledge-v1",
            fields = new object[]
            {
                new { name = "id", type = "Edm.String", key = true, filterable = true },
                new { name = "docId", type = "Edm.String", filterable = true, facetable = true },
                new { name = "type", type = "Edm.String", filterable = true, facetable = true },
                new { name = "title", type = "Edm.String", searchable = true },
                new { name = "sectionId", type = "Edm.String", filterable = true },
                new { name = "parentSectionId", type = "Edm.String", filterable = true },
                new { name = "sectionPath", type = "Edm.String", searchable = true },
                new { name = "level", type = "Edm.Int32", filterable = true },
                new { name = "order", type = "Edm.Int32", filterable = true, sortable = true },
                new { name = "allText", type = "Edm.String", searchable = true },
                new { name = "content", type = "Edm.String", searchable = true },
                new { name = "keywords", type = "Collection(Edm.String)", searchable = true, filterable = true, facetable = true },
                new { name = "canonicalTerms", type = "Collection(Edm.String)", searchable = true, filterable = true, facetable = true },
                new { name = "guideHints", type = "Collection(Edm.String)", searchable = true },
                new { name = "tableId", type = "Edm.String", filterable = true },
                new { name = "tableHeaders", type = "Collection(Edm.String)", searchable = true },
                new { name = "tableRowsFlat", type = "Collection(Edm.String)", searchable = true },
                new { name = "tableMarkdown", type = "Edm.String", searchable = true },
                new { name = "tableRowCount", type = "Edm.Int32", filterable = true },
                new { name = "formulaId", type = "Edm.String", filterable = true },
                new { name = "formulaText", type = "Edm.String", searchable = true },
                new { name = "formulaContext", type = "Edm.String", searchable = true },
                new { name = "variablesText", type = "Collection(Edm.String)", searchable = true },
                new { name = "termId", type = "Edm.String", filterable = true },
                new { name = "term", type = "Edm.String", searchable = true, filterable = true },
                new { name = "aliases", type = "Collection(Edm.String)", searchable = true },
                new { name = "definitionText", type = "Edm.String", searchable = true },
                new { name = "linkedTableIds", type = "Collection(Edm.String)", filterable = true },
                new { name = "linkedFormulaIds", type = "Collection(Edm.String)", filterable = true },
                new { name = "linkedTermIds", type = "Collection(Edm.String)", filterable = true },
                new { name = "pdfPages", type = "Collection(Edm.Int32)", filterable = true },
                new { name = "printedPages", type = "Collection(Edm.Int32)", filterable = true },
                new { name = "pageRangeStart", type = "Edm.Int32", filterable = true, sortable = true },
                new { name = "pageRangeEnd", type = "Edm.Int32", filterable = true, sortable = true },
                new { name = "allTextVector", type = "Collection(Edm.Single)", searchable = true, dimensions = 3072, vectorSearchProfile = "vector-profile" },
                new { name = "sourceFile", type = "Edm.String", filterable = true },
                new { name = "sourceHash", type = "Edm.String" },
                new { name = "indexedAt", type = "Edm.DateTimeOffset", filterable = true, sortable = true }
            },
            vectorSearch = new
            {
                algorithms = new[]
                {
                    new
                    {
                        name = "hnsw-config",
                        kind = "hnsw",
                        hnswParameters = new { m = 4, efConstruction = 400, efSearch = 500, metric = "cosine" }
                    }
                },
                profiles = new[]
                {
                    new { name = "vector-profile", algorithm = "hnsw-config" }
                }
            },
            semantic = new
            {
                configurations = new[]
                {
                    new
                    {
                        name = "pds-semantic-config",
                        prioritizedFields = new
                        {
                            titleField = new { fieldName = "title" },
                            prioritizedContentFields = new[]
                            {
                                new { fieldName = "allText" },
                                new { fieldName = "content" },
                                new { fieldName = "definitionText" },
                                new { fieldName = "tableMarkdown" }
                            },
                            prioritizedKeywordsFields = new[]
                            {
                                new { fieldName = "keywords" },
                                new { fieldName = "canonicalTerms" }
                            }
                        }
                    }
                }
            }
        };
    }

    /// <summary>
    /// Schema for the policy-vocab-v1 index.
    /// </summary>
    public static object GetVocabIndexSchema(string openAIEndpoint, string embeddingDeployment)
    {
        return new
        {
            name = "policy-vocab-v1",
            fields = new object[]
            {
                new { name = "id", type = "Edm.String", key = true, filterable = true },
                new { name = "docId", type = "Edm.String", filterable = true, facetable = true },
                new { name = "recordType", type = "Edm.String", filterable = true, facetable = true },
                new { name = "canonicalTerm", type = "Edm.String", searchable = true, filterable = true },
                new { name = "normalizedLabel", type = "Edm.String", searchable = true },
                new { name = "surfaceForms", type = "Collection(Edm.String)", searchable = true },
                new { name = "allText", type = "Edm.String", searchable = true },
                new { name = "sectionIds", type = "Collection(Edm.String)", filterable = true },
                new { name = "tableIds", type = "Collection(Edm.String)", filterable = true },
                new { name = "termIds", type = "Collection(Edm.String)", filterable = true },
                new { name = "intentHint", type = "Edm.String", filterable = true, facetable = true },
                new { name = "allTextVector", type = "Collection(Edm.Single)", searchable = true, dimensions = 3072, vectorSearchProfile = "vector-profile" }
            },
            vectorSearch = new
            {
                algorithms = new[]
                {
                    new
                    {
                        name = "hnsw-config",
                        kind = "hnsw",
                        hnswParameters = new { m = 4, efConstruction = 400, efSearch = 500, metric = "cosine" }
                    }
                },
                profiles = new[]
                {
                    new { name = "vector-profile", algorithm = "hnsw-config" }
                }
            },
            semantic = new
            {
                configurations = new[]
                {
                    new
                    {
                        name = "vocab-semantic-config",
                        prioritizedFields = new
                        {
                            titleField = new { fieldName = "normalizedLabel" },
                            prioritizedContentFields = new[]
                            {
                                new { fieldName = "allText" }
                            },
                            prioritizedKeywordsFields = new[]
                            {
                                new { fieldName = "surfaceForms" }
                            }
                        }
                    }
                }
            }
        };
    }
}
