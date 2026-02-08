using System.Text.Json;
using System.Text.Json.Serialization;

namespace PolicyAgent.Functions.Indexing.Models;

public class DocumentGrounding
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty; // grounding::{docId}::{type}

    [JsonPropertyName("docId")]
    public string DocId { get; set; } = string.Empty;

    [JsonPropertyName("type")]
    public string Type { get; set; } = "DocumentGrounding";

    [JsonPropertyName("groundingType")]
    public string GroundingType { get; set; } = string.Empty; // structural or vocabulary

    [JsonPropertyName("version")]
    public string Version { get; set; } = string.Empty;

    [JsonPropertyName("generatedDate")]
    public DateTime GeneratedDate { get; set; }

    [JsonPropertyName("processingTimeMs")]
    public double ProcessingTimeMs { get; set; }

    [JsonPropertyName("data")]
    public JsonElement Data { get; set; }

    /// <summary>
    /// Helper to set Data from any strongly-typed object.
    /// Serializes via System.Text.Json so [JsonPropertyName] attributes are honoured.
    /// </summary>
    public void SetData<T>(T value)
    {
        Data = JsonSerializer.SerializeToElement(value);
    }

    /// <summary>
    /// Helper to deserialize Data back to a strongly-typed object.
    /// </summary>
    public T? GetData<T>()
    {
        return Data.Deserialize<T>();
    }
}

public class StructuralGrounding
{
    [JsonPropertyName("meta")]
    public StructuralMeta Meta { get; set; } = new();

    [JsonPropertyName("section_hierarchy")]
    public List<HierarchyNode> SectionHierarchy { get; set; } = new();

    [JsonPropertyName("navigation_map")]
    public NavigationMap NavigationMap { get; set; } = new();

    [JsonPropertyName("section_index")]
    public Dictionary<string, SectionIndexEntry> SectionIndex { get; set; } = new();

    [JsonPropertyName("cross_references")]
    public List<CrossReference> CrossReferences { get; set; } = new();

    [JsonPropertyName("table_section_map")]
    public Dictionary<string, TableSectionMapping> TableSectionMap { get; set; } = new();
}

public class StructuralMeta
{
    [JsonPropertyName("version")]
    public string Version { get; set; } = "2.0";

    [JsonPropertyName("generated")]
    public string Generated { get; set; } = string.Empty;

    [JsonPropertyName("sourceFile")]
    public string SourceFile { get; set; } = string.Empty;

    [JsonPropertyName("sourceSha256")]
    public string SourceSha256 { get; set; } = string.Empty;

    [JsonPropertyName("processingTime")]
    public string ProcessingTime { get; set; } = string.Empty;

    [JsonPropertyName("counts")]
    public StructuralCounts Counts { get; set; } = new();
}

public class StructuralCounts
{
    [JsonPropertyName("total_sections")]
    public int TotalSections { get; set; }

    [JsonPropertyName("level_1")]
    public int Level1 { get; set; }

    [JsonPropertyName("level_2")]
    public int Level2 { get; set; }

    [JsonPropertyName("level_3")]
    public int Level3 { get; set; }

    [JsonPropertyName("cross_references")]
    public int CrossReferences { get; set; }

    [JsonPropertyName("tables")]
    public int Tables { get; set; }
}

public class HierarchyNode
{
    [JsonPropertyName("sectionId")]
    public string SectionId { get; set; } = string.Empty;

    [JsonPropertyName("title")]
    public string Title { get; set; } = string.Empty;

    [JsonPropertyName("level")]
    public int Level { get; set; }

    [JsonPropertyName("parentId")]
    public string? ParentId { get; set; }

    [JsonPropertyName("children")]
    public List<string> Children { get; set; } = new();

    [JsonPropertyName("order")]
    public int Order { get; set; }
}

public class NavigationMap
{
    [JsonPropertyName("by_intent")]
    public Dictionary<string, List<string>> ByIntent { get; set; } = new();

    [JsonPropertyName("by_keyword")]
    public Dictionary<string, List<string>> ByKeyword { get; set; } = new();

    [JsonPropertyName("quick_access")]
    public List<QuickAccessItem> QuickAccess { get; set; } = new();
}

public class QuickAccessItem
{
    [JsonPropertyName("label")]
    public string Label { get; set; } = string.Empty;

    [JsonPropertyName("sectionId")]
    public string SectionId { get; set; } = string.Empty;

    [JsonPropertyName("icon")]
    public string Icon { get; set; } = string.Empty;
}

public class SectionIndexEntry
{
    [JsonPropertyName("title")]
    public string Title { get; set; } = string.Empty;

    [JsonPropertyName("pageRange")]
    public string PageRange { get; set; } = string.Empty;

    [JsonPropertyName("keywords")]
    public List<string> Keywords { get; set; } = new();

    [JsonPropertyName("relatedSections")]
    public List<string> RelatedSections { get; set; } = new();

    [JsonPropertyName("tableIds")]
    public List<string> TableIds { get; set; } = new();
}

public class CrossReference
{
    [JsonPropertyName("fromSection")]
    public string FromSection { get; set; } = string.Empty;

    [JsonPropertyName("toSection")]
    public string ToSection { get; set; } = string.Empty;

    [JsonPropertyName("type")]
    public string Type { get; set; } = string.Empty; // parent_child, definition_reference, exclusion_reference, process_reference

    [JsonPropertyName("context")]
    public string Context { get; set; } = string.Empty;

    [JsonPropertyName("referencedTerms")]
    public List<string> ReferencedTerms { get; set; } = new();
}

public class TableSectionMapping
{
    [JsonPropertyName("title")]
    public string Title { get; set; } = string.Empty;

    [JsonPropertyName("sectionId")]
    public string SectionId { get; set; } = string.Empty;

    [JsonPropertyName("purpose")]
    public string Purpose { get; set; } = string.Empty;
}

public class VocabularyGrounding
{
    [JsonPropertyName("meta")]
    public VocabularyMeta Meta { get; set; } = new();

    [JsonPropertyName("benefit_names")]
    public List<string> BenefitNames { get; set; } = new();

    [JsonPropertyName("canonical_terms")]
    public List<CanonicalTerm> CanonicalTerms { get; set; } = new();

    [JsonPropertyName("definition_terms")]
    public List<DefinitionTerm> DefinitionTerms { get; set; } = new();

    [JsonPropertyName("table_catalog")]
    public List<TableCatalog> TableCatalog { get; set; } = new();

    [JsonPropertyName("table_entity_index")]
    public List<TableEntity> TableEntityIndex { get; set; } = new();

    [JsonPropertyName("synonym_map")]
    public Dictionary<string, List<string>> SynonymMap { get; set; } = new();

    [JsonPropertyName("normalization")]
    public NormalizationRules Normalization { get; set; } = new();

    [JsonPropertyName("intent_hints")]
    public Dictionary<string, IntentHint> IntentHints { get; set; } = new();

    [JsonPropertyName("embedding_anchors")]
    public List<EmbeddingAnchor> EmbeddingAnchors { get; set; } = new();
}

public class VocabularyMeta
{
    [JsonPropertyName("version")]
    public string Version { get; set; } = "3.0";

    [JsonPropertyName("generated")]
    public string Generated { get; set; } = string.Empty;

    [JsonPropertyName("counts")]
    public VocabularyCounts Counts { get; set; } = new();

    [JsonPropertyName("embeddingPolicy")]
    public string EmbeddingPolicy { get; set; } = "generate_on_demand";
}

public class VocabularyCounts
{
    [JsonPropertyName("canonical_terms")]
    public int CanonicalTerms { get; set; }

    [JsonPropertyName("definitions")]
    public int Definitions { get; set; }

    [JsonPropertyName("synonyms")]
    public int Synonyms { get; set; }

    [JsonPropertyName("embedding_anchors")]
    public int EmbeddingAnchors { get; set; }
}

public class CanonicalTerm
{
    [JsonPropertyName("term")]
    public string Term { get; set; } = string.Empty;

    [JsonPropertyName("normalized")]
    public string Normalized { get; set; } = string.Empty;

    [JsonPropertyName("sectionIds")]
    public List<string> SectionIds { get; set; } = new();

    [JsonPropertyName("intentHint")]
    public string IntentHint { get; set; } = string.Empty;

    [JsonPropertyName("examples")]
    public List<string> Examples { get; set; } = new();
}

public class DefinitionTerm
{
    [JsonPropertyName("term")]
    public string Term { get; set; } = string.Empty;

    [JsonPropertyName("normalized")]
    public string Normalized { get; set; } = string.Empty;

    [JsonPropertyName("definition")]
    public string Definition { get; set; } = string.Empty;

    [JsonPropertyName("aliases")]
    public List<string> Aliases { get; set; } = new();

    [JsonPropertyName("category")]
    public string Category { get; set; } = string.Empty;

    [JsonPropertyName("sectionId")]
    public string SectionId { get; set; } = string.Empty;

    [JsonPropertyName("intentHint")]
    public string IntentHint { get; set; } = "definition_lookup";
}

public class TableCatalog
{
    [JsonPropertyName("tableId")]
    public string TableId { get; set; } = string.Empty;

    [JsonPropertyName("title")]
    public string Title { get; set; } = string.Empty;

    [JsonPropertyName("headers")]
    public List<string> Headers { get; set; } = new();

    [JsonPropertyName("entityCount")]
    public int EntityCount { get; set; }

    [JsonPropertyName("intentHint")]
    public string IntentHint { get; set; } = string.Empty;
}

public class TableEntity
{
    [JsonPropertyName("entityText")]
    public string EntityText { get; set; } = string.Empty;

    [JsonPropertyName("tableId")]
    public string TableId { get; set; } = string.Empty;

    [JsonPropertyName("sectionId")]
    public string SectionId { get; set; } = string.Empty;

    [JsonPropertyName("confidence")]
    public double Confidence { get; set; }

    [JsonPropertyName("intentHint")]
    public string IntentHint { get; set; } = string.Empty;
}

public class NormalizationRules
{
    [JsonPropertyName("lowercase")]
    public bool Lowercase { get; set; } = true;

    [JsonPropertyName("remove_punctuation")]
    public bool RemovePunctuation { get; set; } = true;

    [JsonPropertyName("collapse_whitespace")]
    public bool CollapseWhitespace { get; set; } = true;
}

public class IntentHint
{
    [JsonPropertyName("description")]
    public string Description { get; set; } = string.Empty;

    [JsonPropertyName("exampleQueries")]
    public List<string> ExampleQueries { get; set; } = new();
}

public class EmbeddingAnchor
{
    [JsonPropertyName("anchorId")]
    public string AnchorId { get; set; } = string.Empty;

    [JsonPropertyName("anchorText")]
    public string AnchorText { get; set; } = string.Empty;

    [JsonPropertyName("conceptType")]
    public string ConceptType { get; set; } = string.Empty;

    [JsonPropertyName("sectionId")]
    public string SectionId { get; set; } = string.Empty;

    [JsonPropertyName("purpose")]
    public string Purpose { get; set; } = string.Empty;
}

public class IndexingStatus
{
    [JsonPropertyName("docId")]
    public string DocId { get; set; } = string.Empty;

    [JsonPropertyName("status")]
    public string Status { get; set; } = string.Empty; // not_indexed, indexing, indexed, failed

    [JsonPropertyName("startedDate")]
    public DateTime? StartedDate { get; set; }

    [JsonPropertyName("completedDate")]
    public DateTime? CompletedDate { get; set; }

    [JsonPropertyName("currentStep")]
    public string CurrentStep { get; set; } = string.Empty;

    [JsonPropertyName("progress")]
    public IndexingProgress Progress { get; set; } = new();

    [JsonPropertyName("errorMessage")]
    public string? ErrorMessage { get; set; }
}

public class IndexingProgress
{
    [JsonPropertyName("structuralCompleted")]
    public bool StructuralCompleted { get; set; }

    [JsonPropertyName("structuralProcessingTime")]
    public double StructuralProcessingTime { get; set; }

    [JsonPropertyName("vocabularyCompleted")]
    public bool VocabularyCompleted { get; set; }

    [JsonPropertyName("vocabularyProcessingTime")]
    public double VocabularyProcessingTime { get; set; }

    [JsonPropertyName("vocabularyProgress")]
    public VocabularyProgress VocabularyProgressDetail { get; set; } = new();
}

public class VocabularyProgress
{
    [JsonPropertyName("canonicalTerms")]
    public int CanonicalTerms { get; set; }

    [JsonPropertyName("definitions")]
    public int Definitions { get; set; }

    [JsonPropertyName("synonyms")]
    public int Synonyms { get; set; }

    [JsonPropertyName("anchors")]
    public int Anchors { get; set; }
}
