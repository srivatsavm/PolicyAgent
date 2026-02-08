using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using PolicyAgent.Functions.Indexing.Models;
using PolicyAgent.Functions.Models;
using PolicyAgent.Functions.Services;

namespace PolicyAgent.Functions.Indexing.Services;

/// <summary>
/// Knowledge ETL: transforms PDS DocumentContent into granular search documents
/// (one per section/definition/table/formula/toc) and uploads to the policy-knowledge-v1 AI Search index.
/// </summary>
public class KnowledgeIndexService : IKnowledgeIndexService
{
    private readonly ICosmosDbService _cosmosService;
    private readonly IAISearchClient _aiSearchClient;
    private readonly IEmbeddingService _embeddingService;
    private readonly ILogger<KnowledgeIndexService> _logger;
    private const string IndexName = "policy-knowledge-v1";

    public KnowledgeIndexService(
        ICosmosDbService cosmosService,
        IAISearchClient aiSearchClient,
        IEmbeddingService embeddingService,
        ILogger<KnowledgeIndexService> logger)
    {
        _cosmosService = cosmosService;
        _aiSearchClient = aiSearchClient;
        _embeddingService = embeddingService;
        _logger = logger;
    }

    public async Task<KnowledgeIndexResult> IndexAsync(string docId, SectionDependencyGraph depGraph)
    {
        var sw = Stopwatch.StartNew();
        var result = new KnowledgeIndexResult();

        _logger.LogInformation("Starting knowledge ETL for {DocId}", docId);

        // 1. Read source data
        var content = await _cosmosService.GetContentAsync(docId)
            ?? throw new InvalidOperationException($"DocumentContent not found for {docId}");

        // 2. Build lookup maps
        var sectionById = content.Sections?.ToDictionary(s => s.SectionId) ?? new Dictionary<string, Section>();

        // 3. Transform each artefact type
        var searchDocs = new List<KnowledgeSearchDocument>();

        // A) Sections
        if (content.Sections != null)
        {
            foreach (var section in content.Sections)
            {
                var doc = TransformSection(section, content.DocId, depGraph, sectionById);
                searchDocs.Add(doc);
            }
            result.CountsByType["section"] = content.Sections.Count;
        }

        // B) Definitions
        if (content.Definitions?.Terms != null)
        {
            foreach (var term in content.Definitions.Terms)
            {
                var doc = TransformDefinition(term, content.DocId, content.Definitions.DefinitionsSectionId, sectionById);
                searchDocs.Add(doc);
            }
            result.CountsByType["definition"] = content.Definitions.Terms.Count;
        }

        // C) Tables
        if (content.Tables != null)
        {
            foreach (var table in content.Tables)
            {
                var doc = TransformTable(table, content.DocId, sectionById);
                searchDocs.Add(doc);
            }
            result.CountsByType["table"] = content.Tables.Count;
        }

        // D) Formulas
        if (content.Formulas != null)
        {
            foreach (var formula in content.Formulas)
            {
                var doc = TransformFormula(formula, content.DocId, sectionById);
                searchDocs.Add(doc);
            }
            result.CountsByType["formula"] = content.Formulas.Count;
        }

        // E) TOC entries
        if (content.Toc != null)
        {
            var flatToc = FlattenToc(content.Toc);
            foreach (var tocItem in flatToc)
            {
                var doc = TransformToc(tocItem, content.DocId, sectionById);
                searchDocs.Add(doc);
            }
            result.CountsByType["toc"] = flatToc.Count;
        }

        result.TotalDocuments = searchDocs.Count;
        _logger.LogInformation("Transformed {Count} search documents for {DocId}: {Types}",
            searchDocs.Count, docId,
            string.Join(", ", result.CountsByType.Select(kv => $"{kv.Key}={kv.Value}")));

        // 4. Generate embeddings
        _logger.LogInformation("Generating embeddings for {Count} documents...", searchDocs.Count);
        try
        {
            var allTexts = searchDocs.Select(d => d.AllText).ToList();
            var vectors = await _embeddingService.GetEmbeddingsBatchAsync(allTexts);

            for (int i = 0; i < searchDocs.Count; i++)
            {
                searchDocs[i].AllTextVector = vectors[i];
            }
            _logger.LogInformation("Embeddings generated successfully");
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to generate embeddings, uploading text-only documents");
        }

        // 5. Ensure index exists
        var openAIEndpoint = Environment.GetEnvironmentVariable("AzureOpenAI_Endpoint") ?? "";
        var embeddingDeployment = Environment.GetEnvironmentVariable("AzureOpenAI_EmbeddingDeploymentName") ?? "text-embedding-3-large";
        var schema = AISearchSchemas.GetKnowledgeIndexSchema(openAIEndpoint, embeddingDeployment);
        await _aiSearchClient.EnsureIndexExistsAsync(IndexName, schema);

        // 6. Delete existing docs for this docId (idempotent re-index)
        await _aiSearchClient.DeleteDocumentsByFilterAsync(IndexName, $"docId eq '{docId}'");

        // 7. Upload in batches
        var uploadResult = await _aiSearchClient.UploadDocumentsAsync(
            IndexName,
            searchDocs.Cast<object>().ToList(),
            batchSize: 50);

        result.Uploaded = uploadResult.Succeeded;
        result.Failed = uploadResult.Failed;
        result.ProcessingTimeMs = sw.ElapsedMilliseconds;

        _logger.LogInformation("Knowledge ETL complete for {DocId}: {Uploaded} uploaded, {Failed} failed in {Time}ms",
            docId, result.Uploaded, result.Failed, result.ProcessingTimeMs);

        return result;
    }

    private KnowledgeSearchDocument TransformSection(Section section, string docId,
        SectionDependencyGraph depGraph, Dictionary<string, Section> sectionById)
    {
        var deps = depGraph.Sections.TryGetValue(section.SectionId, out var d) ? d : null;

        var contentText = section.Content ?? section.SectionText ?? "";
        var allTextParts = new List<string>
        {
            section.Title,
            section.SectionPath ?? "",
            string.Join(", ", section.Keywords ?? new List<string>()),
            string.Join(", ", section.CanonicalTerms ?? new List<string>()),
            string.Join("; ", section.GuideHints ?? new List<string>()),
            contentText
        };

        return new KnowledgeSearchDocument
        {
            Id = SanitizeId(section.SectionId),
            DocId = docId,
            Type = "section",
            Title = section.Title,
            SectionId = section.SectionId,
            ParentSectionId = section.ParentSectionId,
            SectionPath = section.SectionPath,
            Level = section.Level,
            Keywords = section.Keywords?.ToList() ?? new List<string>(),
            CanonicalTerms = section.CanonicalTerms?.ToList() ?? new List<string>(),
            GuideHints = section.GuideHints?.ToList() ?? new List<string>(),
            Content = contentText,
            PdfPages = section.PdfPages?.ToList() ?? new List<int>(),
            PrintedPages = section.PrintedPages?.Where(p => p > 0).ToList() ?? new List<int>(),
            PageRangeStart = section.PageRange?.Start,
            PageRangeEnd = section.PageRange?.End,
            LinkedTableIds = deps?.LinkedTableIds ?? new List<string>(),
            LinkedFormulaIds = deps?.LinkedFormulaIds ?? new List<string>(),
            LinkedTermIds = deps?.LinkedTermIds ?? new List<string>(),
            AllText = string.Join("\n", allTextParts.Where(p => !string.IsNullOrWhiteSpace(p))),
            IndexedAt = DateTimeOffset.UtcNow
        };
    }

    private KnowledgeSearchDocument TransformDefinition(PolicyAgent.Functions.Models.DefinitionTerm term, string docId,
        string? defSectionId, Dictionary<string, Section> sectionById)
    {
        var termId = $"term::{Slugify(term.Term)}";
        var sectionPath = "Definitions";
        if (!string.IsNullOrEmpty(defSectionId) && sectionById.TryGetValue(defSectionId, out var sec))
            sectionPath = sec.SectionPath ?? "Definitions";

        var allTextParts = new List<string>
        {
            term.Term,
            string.Join(", ", term.Aliases ?? new List<string>()),
            term.Definition ?? ""
        };

        return new KnowledgeSearchDocument
        {
            Id = SanitizeId(termId),
            DocId = docId,
            Type = "definition",
            Title = term.Term,
            Term = term.Term,
            TermId = termId,
            Aliases = term.Aliases?.ToList() ?? new List<string>(),
            DefinitionText = term.Definition,
            SectionId = defSectionId,
            SectionPath = sectionPath,
            AllText = string.Join("\n", allTextParts.Where(p => !string.IsNullOrWhiteSpace(p))),
            IndexedAt = DateTimeOffset.UtcNow
        };
    }

    private KnowledgeSearchDocument TransformTable(Table table, string docId,
        Dictionary<string, Section> sectionById)
    {
        var sectionPath = "";
        if (!string.IsNullOrEmpty(table.SectionId) && sectionById.TryGetValue(table.SectionId, out var sec))
            sectionPath = sec.SectionPath ?? "";

        var tableRowsFlat = table.Rows?.Select(row => string.Join(" — ", row)).ToList() ?? new List<string>();
        var tableMarkdown = BuildMarkdownTable(table.Headers, table.Rows);

        var allTextParts = new List<string>
        {
            table.Title ?? "Table",
            sectionPath,
            string.Join(", ", table.Headers ?? new List<string>()),
            string.Join("\n", tableRowsFlat)
        };

        return new KnowledgeSearchDocument
        {
            Id = SanitizeId(table.TableId),
            DocId = docId,
            Type = "table",
            Title = table.Title ?? "Table",
            TableId = table.TableId,
            SectionId = table.SectionId,
            SectionPath = sectionPath,
            TableHeaders = table.Headers?.ToList() ?? new List<string>(),
            TableRowsFlat = tableRowsFlat,
            TableMarkdown = tableMarkdown,
            TableRowCount = table.Rows?.Count ?? 0,
            PdfPages = table.PdfPage > 0 ? new List<int> { table.PdfPage } : new List<int>(),
            PrintedPages = table.PageNumber > 0 ? new List<int> { table.PageNumber } : new List<int>(),
            AllText = string.Join("\n", allTextParts.Where(p => !string.IsNullOrWhiteSpace(p))),
            IndexedAt = DateTimeOffset.UtcNow
        };
    }

    private KnowledgeSearchDocument TransformFormula(Formula formula, string docId,
        Dictionary<string, Section> sectionById)
    {
        var sectionPath = "";
        if (!string.IsNullOrEmpty(formula.SectionId) && sectionById.TryGetValue(formula.SectionId, out var sec))
            sectionPath = sec.SectionPath ?? "";

        var variablesText = formula.Variables?
            .Select(v => $"{v.EffectiveName}: {v.Description}")
            .ToList() ?? new List<string>();

        var allTextParts = new List<string>
        {
            formula.Title ?? "",
            formula.Expression ?? formula.FormulaText ?? "",
            formula.Description ?? formula.Context ?? "",
            string.Join("\n", variablesText),
            sectionPath
        };

        return new KnowledgeSearchDocument
        {
            Id = SanitizeId(formula.FormulaId),
            DocId = docId,
            Type = "formula",
            Title = formula.Title ?? formula.Expression ?? "Formula",
            FormulaId = formula.FormulaId,
            FormulaText = formula.Expression ?? formula.FormulaText,
            FormulaContext = formula.Description ?? formula.Context,
            VariablesText = variablesText,
            SectionId = formula.SectionId,
            SectionPath = sectionPath,
            PdfPages = formula.PageNumber > 0 ? new List<int> { formula.PageNumber } : new List<int>(),
            PrintedPages = formula.PageNumber > 0 ? new List<int> { formula.PageNumber } : new List<int>(),
            AllText = string.Join("\n", allTextParts.Where(p => !string.IsNullOrWhiteSpace(p))),
            IndexedAt = DateTimeOffset.UtcNow
        };
    }

    private KnowledgeSearchDocument TransformToc(TocItem tocItem, string docId,
        Dictionary<string, Section> sectionById)
    {
        var sectionPath = "";
        if (!string.IsNullOrEmpty(tocItem.SectionId) && sectionById.TryGetValue(tocItem.SectionId, out var sec))
            sectionPath = sec.SectionPath ?? "";

        return new KnowledgeSearchDocument
        {
            Id = SanitizeId(tocItem.TocId),
            DocId = docId,
            Type = "toc",
            Title = tocItem.Title,
            Level = tocItem.Level,
            Order = tocItem.Order,
            SectionId = tocItem.SectionId,
            PdfPages = tocItem.PdfPages?.ToList() ?? new List<int>(),
            PrintedPages = tocItem.PrintedPages?.Where(p => p > 0).ToList() ?? new List<int>(),
            AllText = string.Join("\n", new[] { tocItem.Title, sectionPath }.Where(p => !string.IsNullOrWhiteSpace(p))),
            IndexedAt = DateTimeOffset.UtcNow
        };
    }

    private List<TocItem> FlattenToc(List<TocItem> toc)
    {
        var flat = new List<TocItem>();
        foreach (var item in toc)
        {
            flat.Add(item);
            if (item.Children != null && item.Children.Count > 0)
                flat.AddRange(FlattenToc(item.Children));
        }
        return flat;
    }

    private static string BuildMarkdownTable(List<string>? headers, List<List<string>>? rows)
    {
        if (headers == null || headers.Count == 0) return "";

        var sb = new StringBuilder();
        sb.AppendLine("| " + string.Join(" | ", headers) + " |");
        sb.AppendLine("| " + string.Join(" | ", headers.Select(_ => "---")) + " |");

        if (rows != null)
        {
            foreach (var row in rows)
            {
                // Pad row to match header count
                var paddedRow = row.ToList();
                while (paddedRow.Count < headers.Count) paddedRow.Add("");
                sb.AppendLine("| " + string.Join(" | ", paddedRow.Take(headers.Count)) + " |");
            }
        }

        return sb.ToString();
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

    /// <summary>
    /// Sanitize the document ID for AI Search (only alphanumeric, dash, underscore, equals allowed).
    /// </summary>
    private static string SanitizeId(string id)
    {
        if (string.IsNullOrEmpty(id)) return Guid.NewGuid().ToString();
        // Replace :: with -- and remove any other invalid characters
        var sanitized = id.Replace("::", "--");
        sanitized = Regex.Replace(sanitized, @"[^a-zA-Z0-9\-_=]", "-");
        // Ensure it doesn't start or end with a dash
        sanitized = sanitized.Trim('-');
        if (string.IsNullOrEmpty(sanitized)) return Guid.NewGuid().ToString();
        return sanitized;
    }

    private static int SafeParseInt(string s)
    {
        return int.TryParse(s, out var v) ? v : 0;
    }
}
