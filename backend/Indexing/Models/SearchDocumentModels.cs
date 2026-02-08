using System.Text.Json.Serialization;

namespace PolicyAgent.Functions.Indexing.Models;

/// <summary>
/// Knowledge search document for the policy-knowledge-v1 AI Search index.
/// One document per section/definition/table/formula/toc entry.
/// </summary>
public class KnowledgeSearchDocument
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("docId")]
    public string DocId { get; set; } = string.Empty;

    [JsonPropertyName("type")]
    public string Type { get; set; } = string.Empty; // section, definition, table, formula, toc

    [JsonPropertyName("title")]
    public string Title { get; set; } = string.Empty;

    [JsonPropertyName("sectionId")]
    public string? SectionId { get; set; }

    [JsonPropertyName("parentSectionId")]
    public string? ParentSectionId { get; set; }

    [JsonPropertyName("sectionPath")]
    public string? SectionPath { get; set; }

    [JsonPropertyName("level")]
    public int? Level { get; set; }

    [JsonPropertyName("order")]
    public int? Order { get; set; }

    [JsonPropertyName("allText")]
    public string AllText { get; set; } = string.Empty;

    [JsonPropertyName("content")]
    public string? Content { get; set; }

    [JsonPropertyName("keywords")]
    public List<string> Keywords { get; set; } = new();

    [JsonPropertyName("canonicalTerms")]
    public List<string> CanonicalTerms { get; set; } = new();

    [JsonPropertyName("guideHints")]
    public List<string> GuideHints { get; set; } = new();

    // Table fields
    [JsonPropertyName("tableId")]
    public string? TableId { get; set; }

    [JsonPropertyName("tableHeaders")]
    public List<string> TableHeaders { get; set; } = new();

    [JsonPropertyName("tableRowsFlat")]
    public List<string> TableRowsFlat { get; set; } = new();

    [JsonPropertyName("tableMarkdown")]
    public string? TableMarkdown { get; set; }

    [JsonPropertyName("tableRowCount")]
    public int? TableRowCount { get; set; }

    // Formula fields
    [JsonPropertyName("formulaId")]
    public string? FormulaId { get; set; }

    [JsonPropertyName("formulaText")]
    public string? FormulaText { get; set; }

    [JsonPropertyName("formulaContext")]
    public string? FormulaContext { get; set; }

    [JsonPropertyName("variablesText")]
    public List<string> VariablesText { get; set; } = new();

    // Definition fields
    [JsonPropertyName("termId")]
    public string? TermId { get; set; }

    [JsonPropertyName("term")]
    public string? Term { get; set; }

    [JsonPropertyName("aliases")]
    public List<string> Aliases { get; set; } = new();

    [JsonPropertyName("definitionText")]
    public string? DefinitionText { get; set; }

    // Dependency graph fields
    [JsonPropertyName("linkedTableIds")]
    public List<string> LinkedTableIds { get; set; } = new();

    [JsonPropertyName("linkedFormulaIds")]
    public List<string> LinkedFormulaIds { get; set; } = new();

    [JsonPropertyName("linkedTermIds")]
    public List<string> LinkedTermIds { get; set; } = new();

    // Page fields
    [JsonPropertyName("pdfPages")]
    public List<int> PdfPages { get; set; } = new();

    [JsonPropertyName("printedPages")]
    public List<int> PrintedPages { get; set; } = new();

    [JsonPropertyName("pageRangeStart")]
    public int? PageRangeStart { get; set; }

    [JsonPropertyName("pageRangeEnd")]
    public int? PageRangeEnd { get; set; }

    // Vector field (populated by embedding service)
    [JsonPropertyName("allTextVector")]
    public float[]? AllTextVector { get; set; }

    // Metadata
    [JsonPropertyName("sourceFile")]
    public string? SourceFile { get; set; }

    [JsonPropertyName("sourceHash")]
    public string? SourceHash { get; set; }

    [JsonPropertyName("indexedAt")]
    public DateTimeOffset IndexedAt { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>
/// Vocabulary search document for the policy-vocab-v1 AI Search index.
/// Atomic vocabulary records for fast query rewrite resolution.
/// </summary>
public class VocabSearchDocument
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("docId")]
    public string DocId { get; set; } = string.Empty;

    [JsonPropertyName("recordType")]
    public string RecordType { get; set; } = string.Empty; // canonical_concept, definition_term, table, table_row_entity, embedding_anchor, synonym

    [JsonPropertyName("canonicalTerm")]
    public string CanonicalTerm { get; set; } = string.Empty;

    [JsonPropertyName("normalizedLabel")]
    public string NormalizedLabel { get; set; } = string.Empty;

    [JsonPropertyName("surfaceForms")]
    public List<string> SurfaceForms { get; set; } = new();

    [JsonPropertyName("allText")]
    public string AllText { get; set; } = string.Empty;

    [JsonPropertyName("sectionIds")]
    public List<string> SectionIds { get; set; } = new();

    [JsonPropertyName("tableIds")]
    public List<string> TableIds { get; set; } = new();

    [JsonPropertyName("termIds")]
    public List<string> TermIds { get; set; } = new();

    [JsonPropertyName("intentHint")]
    public string? IntentHint { get; set; }

    // Vector field
    [JsonPropertyName("allTextVector")]
    public float[]? AllTextVector { get; set; }
}

/// <summary>
/// Result of a knowledge index ETL operation.
/// </summary>
public class KnowledgeIndexResult
{
    [JsonPropertyName("totalDocuments")]
    public int TotalDocuments { get; set; }

    [JsonPropertyName("uploaded")]
    public int Uploaded { get; set; }

    [JsonPropertyName("failed")]
    public int Failed { get; set; }

    [JsonPropertyName("countsByType")]
    public Dictionary<string, int> CountsByType { get; set; } = new();

    [JsonPropertyName("processingTimeMs")]
    public double ProcessingTimeMs { get; set; }
}

/// <summary>
/// Result of a vocabulary index ETL operation.
/// </summary>
public class VocabIndexResult
{
    [JsonPropertyName("totalDocuments")]
    public int TotalDocuments { get; set; }

    [JsonPropertyName("uploaded")]
    public int Uploaded { get; set; }

    [JsonPropertyName("failed")]
    public int Failed { get; set; }

    [JsonPropertyName("countsByType")]
    public Dictionary<string, int> CountsByType { get; set; } = new();

    [JsonPropertyName("processingTimeMs")]
    public double ProcessingTimeMs { get; set; }
}

/// <summary>
/// Section dependency graph: maps each section to its linked tables, formulas, definitions.
/// </summary>
public class SectionDependencyGraph
{
    [JsonPropertyName("docId")]
    public string DocId { get; set; } = string.Empty;

    [JsonPropertyName("sections")]
    public Dictionary<string, SectionDependencies> Sections { get; set; } = new();

    [JsonPropertyName("tableToSections")]
    public Dictionary<string, List<string>> TableToSections { get; set; } = new();

    [JsonPropertyName("formulaToSections")]
    public Dictionary<string, List<string>> FormulaToSections { get; set; } = new();

    [JsonPropertyName("definitionToSections")]
    public Dictionary<string, List<string>> DefinitionToSections { get; set; } = new();
}

public class SectionDependencies
{
    [JsonPropertyName("sectionId")]
    public string SectionId { get; set; } = string.Empty;

    [JsonPropertyName("title")]
    public string Title { get; set; } = string.Empty;

    [JsonPropertyName("parentSectionId")]
    public string? ParentSectionId { get; set; }

    [JsonPropertyName("childSectionIds")]
    public List<string> ChildSectionIds { get; set; } = new();

    [JsonPropertyName("linkedTableIds")]
    public List<string> LinkedTableIds { get; set; } = new();

    [JsonPropertyName("linkedFormulaIds")]
    public List<string> LinkedFormulaIds { get; set; } = new();

    [JsonPropertyName("linkedTermIds")]
    public List<string> LinkedTermIds { get; set; } = new();

    [JsonPropertyName("crossReferencedSectionIds")]
    public List<string> CrossReferencedSectionIds { get; set; } = new();
}

/// <summary>
/// Compact vocabulary for LLM context window (~3-5KB).
/// </summary>
public class VocabularyMicro
{
    [JsonPropertyName("benefitNames")]
    public List<string> BenefitNames { get; set; } = new();

    [JsonPropertyName("canonicalTerms")]
    public List<MicroCanonicalTerm> CanonicalTerms { get; set; } = new();

    [JsonPropertyName("definitionTerms")]
    public List<MicroDefinitionTerm> DefinitionTerms { get; set; } = new();

    [JsonPropertyName("tableCatalog")]
    public List<MicroTableCatalog> TableCatalog { get; set; } = new();

    [JsonPropertyName("topEntities")]
    public List<string> TopEntities { get; set; } = new();

    [JsonPropertyName("topSynonyms")]
    public Dictionary<string, List<string>> TopSynonyms { get; set; } = new();

    [JsonPropertyName("embeddingAnchors")]
    public List<MicroAnchor> EmbeddingAnchors { get; set; } = new();
}

public class MicroCanonicalTerm
{
    [JsonPropertyName("term")]
    public string Term { get; set; } = string.Empty;

    [JsonPropertyName("sectionIds")]
    public List<string> SectionIds { get; set; } = new();
}

public class MicroDefinitionTerm
{
    [JsonPropertyName("term")]
    public string Term { get; set; } = string.Empty;

    [JsonPropertyName("aliases")]
    public List<string> Aliases { get; set; } = new();
}

public class MicroTableCatalog
{
    [JsonPropertyName("tableId")]
    public string TableId { get; set; } = string.Empty;

    [JsonPropertyName("title")]
    public string Title { get; set; } = string.Empty;

    [JsonPropertyName("headers")]
    public List<string> Headers { get; set; } = new();
}

public class MicroAnchor
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("text")]
    public string Text { get; set; } = string.Empty;
}

/// <summary>
/// Pre-built chat system prompt for a specific PDS document.
/// </summary>
public class ChatPromptTemplate
{
    [JsonPropertyName("systemPrompt")]
    public string SystemPrompt { get; set; } = string.Empty;

    [JsonPropertyName("documentSummary")]
    public string DocumentSummary { get; set; } = string.Empty;

    [JsonPropertyName("benefitNames")]
    public List<string> BenefitNames { get; set; } = new();

    [JsonPropertyName("sectionOutline")]
    public string SectionOutline { get; set; } = string.Empty;
}

/// <summary>
/// Extended indexing progress for the full indexing pipeline.
/// </summary>
public class FullIndexingProgress
{
    [JsonPropertyName("structuralCompleted")]
    public bool StructuralCompleted { get; set; }

    [JsonPropertyName("structuralProcessingTime")]
    public double StructuralProcessingTime { get; set; }

    [JsonPropertyName("vocabularyCompleted")]
    public bool VocabularyCompleted { get; set; }

    [JsonPropertyName("vocabularyProcessingTime")]
    public double VocabularyProcessingTime { get; set; }

    [JsonPropertyName("dependencyGraphCompleted")]
    public bool DependencyGraphCompleted { get; set; }

    [JsonPropertyName("dependencyGraphProcessingTime")]
    public double DependencyGraphProcessingTime { get; set; }

    [JsonPropertyName("vocabularyMicroCompleted")]
    public bool VocabularyMicroCompleted { get; set; }

    [JsonPropertyName("chatPromptCompleted")]
    public bool ChatPromptCompleted { get; set; }

    [JsonPropertyName("knowledgeIndexCompleted")]
    public bool KnowledgeIndexCompleted { get; set; }

    [JsonPropertyName("knowledgeIndexDocCount")]
    public int KnowledgeIndexDocCount { get; set; }

    [JsonPropertyName("knowledgeIndexUploaded")]
    public int KnowledgeIndexUploaded { get; set; }

    [JsonPropertyName("knowledgeIndexProcessingTime")]
    public double KnowledgeIndexProcessingTime { get; set; }

    [JsonPropertyName("vocabIndexCompleted")]
    public bool VocabIndexCompleted { get; set; }

    [JsonPropertyName("vocabIndexDocCount")]
    public int VocabIndexDocCount { get; set; }

    [JsonPropertyName("vocabIndexUploaded")]
    public int VocabIndexUploaded { get; set; }

    [JsonPropertyName("vocabIndexProcessingTime")]
    public double VocabIndexProcessingTime { get; set; }
}

/// <summary>
/// Full indexing status for the multi-phase pipeline.
/// </summary>
public class FullIndexingStatus
{
    [JsonPropertyName("docId")]
    public string DocId { get; set; } = string.Empty;

    [JsonPropertyName("status")]
    public string Status { get; set; } = string.Empty; // not_indexed, indexing, indexed, failed

    [JsonPropertyName("phase")]
    public string Phase { get; set; } = string.Empty; // grounding, derived, ai_search, complete, failed

    [JsonPropertyName("startedDate")]
    public DateTime? StartedDate { get; set; }

    [JsonPropertyName("completedDate")]
    public DateTime? CompletedDate { get; set; }

    [JsonPropertyName("currentStep")]
    public string CurrentStep { get; set; } = string.Empty;

    [JsonPropertyName("overallProgress")]
    public int OverallProgress { get; set; }

    [JsonPropertyName("progress")]
    public FullIndexingProgress Progress { get; set; } = new();

    [JsonPropertyName("errorMessage")]
    public string? ErrorMessage { get; set; }
}

/// <summary>
/// Batch upload result from AI Search.
/// </summary>
public class BatchUploadResult
{
    public int Succeeded { get; set; }
    public int Failed { get; set; }
    public List<string> FailedDocumentIds { get; set; } = new();
}
