using System.Diagnostics;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using PolicyAgent.Functions.Indexing.Models;

namespace PolicyAgent.Functions.Indexing.Services;

/// <summary>
/// Vocabulary ETL: transforms VocabularyGrounding into atomic vocabulary records
/// and uploads to the policy-vocab-v1 AI Search index.
/// </summary>
public class VocabIndexService : IVocabIndexService
{
    private readonly IAISearchClient _aiSearchClient;
    private readonly IEmbeddingService _embeddingService;
    private readonly ILogger<VocabIndexService> _logger;
    private const string IndexName = "policy-vocab-v1";

    public VocabIndexService(
        IAISearchClient aiSearchClient,
        IEmbeddingService embeddingService,
        ILogger<VocabIndexService> logger)
    {
        _aiSearchClient = aiSearchClient;
        _embeddingService = embeddingService;
        _logger = logger;
    }

    public async Task<VocabIndexResult> IndexAsync(string docId, VocabularyGrounding vocabulary)
    {
        var sw = Stopwatch.StartNew();
        var result = new VocabIndexResult();

        _logger.LogInformation("Starting vocabulary ETL for {DocId}", docId);

        var vocabDocs = new List<VocabSearchDocument>();

        // A) Canonical Concepts
        if (vocabulary.CanonicalTerms != null)
        {
            foreach (var term in vocabulary.CanonicalTerms)
            {
                vocabDocs.Add(new VocabSearchDocument
                {
                    Id = SanitizeId($"{docId}::concept::{Slugify(term.Term)}"),
                    DocId = docId,
                    RecordType = "canonical_concept",
                    CanonicalTerm = Slugify(term.Term),
                    NormalizedLabel = term.Normalized ?? term.Term,
                    SurfaceForms = term.Examples?.ToList() ?? new List<string>(),
                    SectionIds = term.SectionIds?.ToList() ?? new List<string>(),
                    IntentHint = term.IntentHint,
                    AllText = string.Join(" ",
                        new[] { term.Normalized ?? term.Term }
                        .Concat(term.Examples ?? new List<string>())
                        .Where(s => !string.IsNullOrWhiteSpace(s)))
                });
            }
            result.CountsByType["canonical_concept"] = vocabulary.CanonicalTerms.Count;
        }

        // B) Definition Terms
        if (vocabulary.DefinitionTerms != null)
        {
            foreach (var defn in vocabulary.DefinitionTerms)
            {
                var definitionSnippet = defn.Definition?.Length > 200
                    ? defn.Definition.Substring(0, 200)
                    : defn.Definition ?? "";

                vocabDocs.Add(new VocabSearchDocument
                {
                    Id = SanitizeId($"{docId}::defn::{Slugify(defn.Term)}"),
                    DocId = docId,
                    RecordType = "definition_term",
                    CanonicalTerm = Slugify(defn.Term),
                    NormalizedLabel = defn.Normalized ?? defn.Term,
                    SurfaceForms = defn.Aliases?.ToList() ?? new List<string>(),
                    TermIds = !string.IsNullOrEmpty(defn.SectionId) ? new List<string> { defn.SectionId } : new List<string>(),
                    IntentHint = defn.IntentHint ?? "definition_lookup",
                    AllText = string.Join(" ",
                        new[] { defn.Term }
                        .Concat(defn.Aliases ?? new List<string>())
                        .Append(definitionSnippet)
                        .Where(s => !string.IsNullOrWhiteSpace(s)))
                });
            }
            result.CountsByType["definition_term"] = vocabulary.DefinitionTerms.Count;
        }

        // C) Tables
        if (vocabulary.TableCatalog != null)
        {
            foreach (var tbl in vocabulary.TableCatalog)
            {
                vocabDocs.Add(new VocabSearchDocument
                {
                    Id = SanitizeId($"{docId}::table::{tbl.TableId}"),
                    DocId = docId,
                    RecordType = "table",
                    CanonicalTerm = Slugify(tbl.Title),
                    NormalizedLabel = tbl.Title,
                    SurfaceForms = tbl.Headers?.ToList() ?? new List<string>(),
                    TableIds = new List<string> { tbl.TableId },
                    IntentHint = tbl.IntentHint ?? "table_lookup",
                    AllText = string.Join(" ",
                        new[] { tbl.Title }
                        .Concat(tbl.Headers ?? new List<string>())
                        .Where(s => !string.IsNullOrWhiteSpace(s)))
                });
            }
            result.CountsByType["table"] = vocabulary.TableCatalog.Count;
        }

        // D) Table Row Entities
        if (vocabulary.TableEntityIndex != null)
        {
            foreach (var entity in vocabulary.TableEntityIndex)
            {
                vocabDocs.Add(new VocabSearchDocument
                {
                    Id = SanitizeId($"{docId}::entity::{Slugify(entity.EntityText)}::{entity.TableId}"),
                    DocId = docId,
                    RecordType = "table_row_entity",
                    CanonicalTerm = Slugify(entity.EntityText),
                    NormalizedLabel = entity.EntityText,
                    SurfaceForms = new List<string> { entity.EntityText },
                    TableIds = new List<string> { entity.TableId },
                    SectionIds = !string.IsNullOrEmpty(entity.SectionId) ? new List<string> { entity.SectionId } : new List<string>(),
                    IntentHint = entity.IntentHint ?? "table_row_lookup",
                    AllText = entity.EntityText
                });
            }
            result.CountsByType["table_row_entity"] = vocabulary.TableEntityIndex.Count;
        }

        // E) Embedding Anchors
        if (vocabulary.EmbeddingAnchors != null)
        {
            foreach (var anchor in vocabulary.EmbeddingAnchors)
            {
                vocabDocs.Add(new VocabSearchDocument
                {
                    Id = SanitizeId($"{docId}::anchor::{anchor.AnchorId}"),
                    DocId = docId,
                    RecordType = "embedding_anchor",
                    CanonicalTerm = Slugify(anchor.AnchorText),
                    NormalizedLabel = anchor.AnchorText,
                    SurfaceForms = new List<string> { anchor.AnchorText },
                    SectionIds = !string.IsNullOrEmpty(anchor.SectionId) ? new List<string> { anchor.SectionId } : new List<string>(),
                    IntentHint = "benefit_schedule",
                    AllText = anchor.AnchorText
                });
            }
            result.CountsByType["embedding_anchor"] = vocabulary.EmbeddingAnchors.Count;
        }

        // F) Synonyms
        if (vocabulary.SynonymMap != null)
        {
            int synonymCount = 0;
            foreach (var (key, values) in vocabulary.SynonymMap)
            {
                if (values == null) continue;
                foreach (var synonym in values)
                {
                    vocabDocs.Add(new VocabSearchDocument
                    {
                        Id = SanitizeId($"{docId}::syn::{Slugify(key)}::{Slugify(synonym)}"),
                        DocId = docId,
                        RecordType = "synonym",
                        CanonicalTerm = key,
                        NormalizedLabel = synonym,
                        SurfaceForms = new List<string> { synonym },
                        AllText = $"{synonym} {key}"
                    });
                    synonymCount++;
                }
            }
            result.CountsByType["synonym"] = synonymCount;
        }

        result.TotalDocuments = vocabDocs.Count;
        _logger.LogInformation("Transformed {Count} vocab records for {DocId}: {Types}",
            vocabDocs.Count, docId,
            string.Join(", ", result.CountsByType.Select(kv => $"{kv.Key}={kv.Value}")));

        // Generate embeddings
        _logger.LogInformation("Generating embeddings for {Count} vocab documents...", vocabDocs.Count);
        try
        {
            var allTexts = vocabDocs.Select(d => d.AllText).ToList();
            var vectors = await _embeddingService.GetEmbeddingsBatchAsync(allTexts);

            for (int i = 0; i < vocabDocs.Count; i++)
            {
                vocabDocs[i].AllTextVector = vectors[i];
            }
            _logger.LogInformation("Vocab embeddings generated successfully");
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to generate vocab embeddings, uploading text-only documents");
        }

        // Ensure index exists
        var openAIEndpoint = Environment.GetEnvironmentVariable("AzureOpenAI_Endpoint") ?? "";
        var embeddingDeployment = Environment.GetEnvironmentVariable("AzureOpenAI_EmbeddingDeploymentName") ?? "text-embedding-3-large";
        var schema = AISearchSchemas.GetVocabIndexSchema(openAIEndpoint, embeddingDeployment);
        await _aiSearchClient.EnsureIndexExistsAsync(IndexName, schema);

        // Delete existing docs for this docId
        await _aiSearchClient.DeleteDocumentsByFilterAsync(IndexName, $"docId eq '{docId}'");

        // Upload in batches
        var uploadResult = await _aiSearchClient.UploadDocumentsAsync(
            IndexName,
            vocabDocs.Cast<object>().ToList(),
            batchSize: 50);

        result.Uploaded = uploadResult.Succeeded;
        result.Failed = uploadResult.Failed;
        result.ProcessingTimeMs = sw.ElapsedMilliseconds;

        _logger.LogInformation("Vocab ETL complete for {DocId}: {Uploaded} uploaded, {Failed} failed in {Time}ms",
            docId, result.Uploaded, result.Failed, result.ProcessingTimeMs);

        return result;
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

    private static string SanitizeId(string id)
    {
        if (string.IsNullOrEmpty(id)) return Guid.NewGuid().ToString();
        var sanitized = id.Replace("::", "--");
        sanitized = Regex.Replace(sanitized, @"[^a-zA-Z0-9\-_=]", "-");
        sanitized = sanitized.Trim('-');
        if (string.IsNullOrEmpty(sanitized)) return Guid.NewGuid().ToString();
        return sanitized;
    }
}
