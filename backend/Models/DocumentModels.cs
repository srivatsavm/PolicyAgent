using System.Text.Json.Serialization;
using Newtonsoft.Json;

namespace PolicyAgent.Functions.Models;

public class DocumentMetadata
{
    [JsonPropertyName("id")]
    [JsonProperty("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("type")]
    [JsonProperty("type")]
    public string Type { get; set; } = "DocumentMetadata";

    [JsonPropertyName("docId")]
    [JsonProperty("docId")]
    public string DocId { get; set; } = string.Empty;

    [JsonPropertyName("status")]
    [JsonProperty("status")]
    public string Status { get; set; } = "uploaded"; // uploaded, processing, processed, failed

    [JsonPropertyName("documentType")]
    [JsonProperty("documentType")]
    public string DocumentType { get; set; } = "PolicyDocument";

    [JsonPropertyName("title")]
    [JsonProperty("title")]
    public string Title { get; set; } = string.Empty;

    [JsonPropertyName("issuer")]
    [JsonProperty("issuer")]
    public string Issuer { get; set; } = string.Empty;

    [JsonPropertyName("version")]
    [JsonProperty("version")]
    public string Version { get; set; } = string.Empty;

    [JsonPropertyName("storageUrl")]
    [JsonProperty("storageUrl")]
    public string StorageUrl { get; set; } = string.Empty;

    [JsonPropertyName("uploadedBy")]
    [JsonProperty("uploadedBy")]
    public string UploadedBy { get; set; } = string.Empty;

    [JsonPropertyName("uploadedDate")]
    [JsonProperty("uploadedDate")]
    public DateTime UploadedDate { get; set; }

    [JsonPropertyName("processedDate")]
    [JsonProperty("processedDate")]
    public DateTime? ProcessedDate { get; set; }

    [JsonPropertyName("fileSize")]
    [JsonProperty("fileSize")]
    public long FileSize { get; set; }

    [JsonPropertyName("errorMessage")]
    [JsonProperty("errorMessage")]
    public string? ErrorMessage { get; set; }

    [JsonPropertyName("statistics")]
    [JsonProperty("statistics")]
    public DocumentStatistics Statistics { get; set; } = new();

    [JsonPropertyName("groundingStatus")]
    [JsonProperty("groundingStatus")]
    public string GroundingStatus { get; set; } = "not_indexed"; // not_indexed, indexing, indexed, failed

    [JsonPropertyName("hasGrounding")]
    [JsonProperty("hasGrounding")]
    public bool HasGrounding { get; set; } = false;

    [JsonPropertyName("indexedDate")]
    [JsonProperty("indexedDate")]
    public DateTime? IndexedDate { get; set; }

    // Enhanced metadata fields (inspired by PolicyLibrary dashboard)
    [JsonPropertyName("lineOfBusiness")]
    [JsonProperty("lineOfBusiness")]
    public string? LineOfBusiness { get; set; }

    [JsonPropertyName("businessUnit")]
    [JsonProperty("businessUnit")]
    public string? BusinessUnit { get; set; }

    [JsonPropertyName("l400Codes")]
    [JsonProperty("l400Codes")]
    public List<string> L400Codes { get; set; } = new();

    [JsonPropertyName("customCodes")]
    [JsonProperty("customCodes")]
    public List<string> CustomCodes { get; set; } = new();

    [JsonPropertyName("fundNames")]
    [JsonProperty("fundNames")]
    public List<string> FundNames { get; set; } = new();

    [JsonPropertyName("contractName")]
    [JsonProperty("contractName")]
    public string? ContractName { get; set; }

    [JsonPropertyName("description")]
    [JsonProperty("description")]
    public string? Description { get; set; }

    [JsonPropertyName("policyReplacementDate")]
    [JsonProperty("policyReplacementDate")]
    public string? PolicyReplacementDate { get; set; }
}

public class DocumentStatistics
{
    [JsonPropertyName("totalSections")]
    public int TotalSections { get; set; }

    [JsonPropertyName("totalTocItems")]
    public int TotalTocItems { get; set; }

    [JsonPropertyName("totalTables")]
    public int TotalTables { get; set; }

    [JsonPropertyName("totalFormulas")]
    public int TotalFormulas { get; set; }

    [JsonPropertyName("totalDefinitions")]
    public int TotalDefinitions { get; set; }
}

// Wrapper classes for the actual JSON file structure
public class RawDocumentWrapper
{
    [JsonPropertyName("toc")]
    public TocWrapper? Toc { get; set; }

    [JsonPropertyName("sections")]
    public SectionsWrapper? Sections { get; set; }

    [JsonPropertyName("tables")]
    public TablesWrapper? Tables { get; set; }

    [JsonPropertyName("formulas")]
    public FormulasWrapper? Formulas { get; set; }

    [JsonPropertyName("definitions")]
    public DefinitionsWrapper? Definitions { get; set; }
}

public class TocWrapper
{
    [JsonPropertyName("docId")]
    public string DocId { get; set; } = string.Empty;

    [JsonPropertyName("toc")]
    public List<TocItem> Toc { get; set; } = new();
}

public class SectionsWrapper
{
    [JsonPropertyName("docId")]
    public string DocId { get; set; } = string.Empty;

    [JsonPropertyName("sections")]
    public List<Section> Sections { get; set; } = new();
}

public class TablesWrapper
{
    [JsonPropertyName("docId")]
    public string DocId { get; set; } = string.Empty;

    [JsonPropertyName("tables")]
    public List<Table> Tables { get; set; } = new();
}

public class FormulasWrapper
{
    [JsonPropertyName("docId")]
    public string DocId { get; set; } = string.Empty;

    [JsonPropertyName("formulas")]
    public List<RawFormula> Formulas { get; set; } = new();
}

public class RawFormula
{
    [JsonPropertyName("formulaId")]
    public string FormulaId { get; set; } = string.Empty;

    [JsonPropertyName("title")]
    public string? Title { get; set; }

    [JsonPropertyName("formulaText")]
    public string FormulaText { get; set; } = string.Empty;

    [JsonPropertyName("context")]
    public string Context { get; set; } = string.Empty;

    [JsonPropertyName("sectionId")]
    public string SectionId { get; set; } = string.Empty;

    [JsonPropertyName("pdfPage")]
    public int PdfPage { get; set; }

    [JsonPropertyName("printedPage")]
    public int PrintedPage { get; set; }

    [JsonPropertyName("variables")]
    public List<RawFormulaVariable> Variables { get; set; } = new();
}

public class RawFormulaVariable
{
    [JsonPropertyName("variable")]
    public string Variable { get; set; } = string.Empty;

    [JsonPropertyName("description")]
    public string Description { get; set; } = string.Empty;
}

public class DefinitionsWrapper
{
    [JsonPropertyName("docId")]
    public string DocId { get; set; } = string.Empty;

    [JsonPropertyName("definitions")]
    public NestedDefinitionsWrapper? Definitions { get; set; }
}

public class NestedDefinitionsWrapper
{
    [JsonPropertyName("definitionsSectionId")]
    public string DefinitionsSectionId { get; set; } = string.Empty;

    [JsonPropertyName("terms")]
    public List<RawDefinitionTerm> Terms { get; set; } = new();
}

public class RawDefinitionTerm
{
    [JsonPropertyName("term")]
    public string Term { get; set; } = string.Empty;

    [JsonPropertyName("termId")]
    public string TermId { get; set; } = string.Empty;

    [JsonPropertyName("definitionText")]
    public string DefinitionText { get; set; } = string.Empty;

    [JsonPropertyName("aliases")]
    public List<string> Aliases { get; set; } = new();
}

public class DocumentContent
{
    [JsonPropertyName("id")]
    [JsonProperty("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("docId")]
    [JsonProperty("docId")]
    public string DocId { get; set; } = string.Empty;

    [JsonPropertyName("type")]
    [JsonProperty("type")]
    public string Type { get; set; } = "DocumentContent";

    [JsonPropertyName("toc")]
    [JsonProperty("toc")]
    public List<TocItem> Toc { get; set; } = new();

    [JsonPropertyName("sections")]
    [JsonProperty("sections")]
    public List<Section> Sections { get; set; } = new();

    [JsonPropertyName("tables")]
    [JsonProperty("tables")]
    public List<Table> Tables { get; set; } = new();

    [JsonPropertyName("formulas")]
    [JsonProperty("formulas")]
    public List<Formula> Formulas { get; set; } = new();

    [JsonPropertyName("definitions")]
    [JsonProperty("definitions")]
    public DefinitionsSection Definitions { get; set; } = new();
}

public class TocItem
{
    [JsonPropertyName("tocId")]
    public string TocId { get; set; } = string.Empty;

    [JsonPropertyName("title")]
    public string Title { get; set; } = string.Empty;

    [JsonPropertyName("level")]
    public int Level { get; set; }

    [JsonPropertyName("order")]
    public int Order { get; set; }

    [JsonPropertyName("sectionId")]
    public string SectionId { get; set; } = string.Empty;

    [JsonPropertyName("page")]
    public int Page { get; set; }

    [JsonPropertyName("pdfPages")]
    public List<int> PdfPages { get; set; } = new();

    [JsonPropertyName("printedPages")]
    public List<int> PrintedPages { get; set; } = new();

    [JsonPropertyName("children")]
    public List<TocItem> Children { get; set; } = new();
}

public class Section
{
    [JsonPropertyName("sectionId")]
    public string SectionId { get; set; } = string.Empty;

    [JsonPropertyName("title")]
    public string Title { get; set; } = string.Empty;

    [JsonPropertyName("level")]
    public int Level { get; set; }

    [JsonPropertyName("sectionPath")]
    public string SectionPath { get; set; } = string.Empty;

    [JsonPropertyName("parentSectionId")]
    public string? ParentSectionId { get; set; }

    [JsonPropertyName("childSectionIds")]
    public List<string> ChildSectionIds { get; set; } = new();

    [JsonPropertyName("canonicalTerms")]
    public List<string> CanonicalTerms { get; set; } = new();

    [JsonPropertyName("keywords")]
    public List<string> Keywords { get; set; } = new();

    [JsonPropertyName("guideHints")]
    public List<string> GuideHints { get; set; } = new();

    [JsonPropertyName("pageRange")]
    public PageRange PageRange { get; set; } = new();

    [JsonPropertyName("pdfPages")]
    public List<int> PdfPages { get; set; } = new();

    [JsonPropertyName("printedPages")]
    public List<int> PrintedPages { get; set; } = new();

    [JsonPropertyName("content")]
    public string Content { get; set; } = string.Empty;

    [JsonPropertyName("sectionText")]
    public string? SectionText { get; set; }

    [JsonPropertyName("references")]
    public List<SectionReference> References { get; set; } = new();
}

public class SectionReference
{
    [JsonPropertyName("section_ref_id")]
    public string SectionRefId { get; set; } = string.Empty;

    [JsonPropertyName("reference_type")]
    public string ReferenceType { get; set; } = "section"; // section, definition-section, definition-term

    [JsonPropertyName("explicit_page_mentions")]
    public List<int> ExplicitPageMentions { get; set; } = new();

    [JsonPropertyName("definition_term")]
    public string? DefinitionTerm { get; set; }

    [JsonPropertyName("reference_quotes")]
    public List<string> ReferenceQuotes { get; set; } = new();
}

public class PageRange
{
    [JsonPropertyName("start")]
    public int Start { get; set; }

    [JsonPropertyName("end")]
    public int End { get; set; }
}

public class Table
{
    [JsonPropertyName("tableId")]
    public string TableId { get; set; } = string.Empty;

    [JsonPropertyName("title")]
    public string? Title { get; set; }

    [JsonPropertyName("sectionId")]
    public string SectionId { get; set; } = string.Empty;

    [JsonPropertyName("headers")]
    public List<string> Headers { get; set; } = new();

    [JsonPropertyName("rows")]
    public List<List<string>> Rows { get; set; } = new();

    [JsonPropertyName("pageNumber")]
    public int PageNumber { get; set; }

    [JsonPropertyName("pdfPage")]
    public int PdfPage { get; set; }
}

public class Formula
{
    [JsonPropertyName("formulaId")]
    public string FormulaId { get; set; } = string.Empty;

    [JsonPropertyName("title")]
    public string? Title { get; set; }

    [JsonPropertyName("expression")]
    public string Expression { get; set; } = string.Empty;

    [JsonPropertyName("formulaText")]
    public string? FormulaText { get; set; }

    [JsonPropertyName("description")]
    public string Description { get; set; } = string.Empty;

    [JsonPropertyName("context")]
    public string? Context { get; set; }

    [JsonPropertyName("sectionId")]
    public string SectionId { get; set; } = string.Empty;

    [JsonPropertyName("variables")]
    public List<FormulaVariable> Variables { get; set; } = new();

    [JsonPropertyName("pageNumber")]
    public int PageNumber { get; set; }
}

public class FormulaVariable
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("variable")]
    public string? Variable { get; set; }

    [JsonPropertyName("description")]
    public string Description { get; set; } = string.Empty;

    [JsonPropertyName("type")]
    public string Type { get; set; } = "Number";

    [JsonPropertyName("defaultValue")]
    public string? DefaultValue { get; set; }

    /// <summary>Gets the effective variable name, preferring Name, falling back to Variable</summary>
    public string EffectiveName => !string.IsNullOrEmpty(Name) ? Name : (Variable ?? string.Empty);
}

public class DefinitionsSection
{
    [JsonPropertyName("definitionsSectionId")]
    public string DefinitionsSectionId { get; set; } = string.Empty;

    [JsonPropertyName("terms")]
    public List<DefinitionTerm> Terms { get; set; } = new();
}

public class DefinitionTerm
{
    [JsonPropertyName("term")]
    public string Term { get; set; } = string.Empty;

    [JsonPropertyName("normalized")]
    public string Normalized { get; set; } = string.Empty;

    [JsonPropertyName("definition")]
    public string Definition { get; set; } = string.Empty;

    [JsonPropertyName("sectionId")]
    public string SectionId { get; set; } = string.Empty;

    [JsonPropertyName("aliases")]
    public List<string> Aliases { get; set; } = new();

    [JsonPropertyName("category")]
    public string Category { get; set; } = "General";

    [JsonPropertyName("intentHint")]
    public string IntentHint { get; set; } = "definition_lookup";
}

public class ProcessingStatus
{
    [JsonPropertyName("documentId")]
    public string DocumentId { get; set; } = string.Empty;

    [JsonPropertyName("status")]
    public string Status { get; set; } = "processing";

    [JsonPropertyName("progress")]
    public int Progress { get; set; }

    [JsonPropertyName("currentStep")]
    public string CurrentStep { get; set; } = string.Empty;

    [JsonPropertyName("estimatedTimeRemaining")]
    public int EstimatedTimeRemaining { get; set; }

    [JsonPropertyName("message")]
    public string Message { get; set; } = string.Empty;
}

public class UploadResponse
{
    [JsonPropertyName("documentId")]
    public string DocumentId { get; set; } = string.Empty;

    [JsonPropertyName("status")]
    public string Status { get; set; } = "uploaded";

    [JsonPropertyName("storageUrl")]
    public string StorageUrl { get; set; } = string.Empty;

    [JsonPropertyName("message")]
    public string Message { get; set; } = string.Empty;
}

public class UploadDocumentRequest
{
    [JsonPropertyName("title")]
    public string? Title { get; set; }

    [JsonPropertyName("contractName")]
    public string? ContractName { get; set; }

    [JsonPropertyName("description")]
    public string? Description { get; set; }

    [JsonPropertyName("lineOfBusiness")]
    public string? LineOfBusiness { get; set; }

    [JsonPropertyName("businessUnit")]
    public string? BusinessUnit { get; set; }

    [JsonPropertyName("l400Codes")]
    public List<string>? L400Codes { get; set; }

    [JsonPropertyName("customCodes")]
    public List<string>? CustomCodes { get; set; }

    [JsonPropertyName("fundNames")]
    public List<string>? FundNames { get; set; }

    [JsonPropertyName("policyReplacementDate")]
    public string? PolicyReplacementDate { get; set; }
}

public class ErrorResponse
{
    [JsonPropertyName("error")]
    public string Error { get; set; } = string.Empty;

    [JsonPropertyName("message")]
    public string Message { get; set; } = string.Empty;

    [JsonPropertyName("details")]
    public string? Details { get; set; }
}
