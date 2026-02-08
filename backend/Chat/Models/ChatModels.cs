using System.Text.Json.Serialization;
using PolicyAgent.Functions.Indexing.Models;

namespace PolicyAgent.Functions.Chat.Models;

// ─── Request / Response ──────────────────────────────────────────

public class ChatRequest
{
    [JsonPropertyName("message")]
    public string Message { get; set; } = string.Empty;

    [JsonPropertyName("history")]
    public List<ChatHistoryMessage> History { get; set; } = new();

    [JsonPropertyName("docId")]
    public string? DocId { get; set; }
}

public class ChatHistoryMessage
{
    [JsonPropertyName("role")]
    public string Role { get; set; } = string.Empty;  // "user" | "assistant"

    [JsonPropertyName("content")]
    public string Content { get; set; } = string.Empty;
}

// ─── Module 1: Span Extraction ─────────────────────────────────

public class SpanExtractionResult
{
    public string OriginalQuery { get; set; } = string.Empty;
    public List<CandidateSpan> Spans { get; set; } = new();
    public string NormalizedQuery { get; set; } = string.Empty;
}

public class CandidateSpan
{
    public string Text { get; set; } = string.Empty;
    public string Normalized { get; set; } = string.Empty;
    public SpanType Type { get; set; } = SpanType.NounPhrase;
    public int StartIndex { get; set; }
    public int EndIndex { get; set; }
}

public enum SpanType { NounPhrase, Number, Condition, Action, Question }

// ─── Module 2: Query Rewrite ────────────────────────────────────

public class RewriteResult
{
    public string OriginalQuery { get; set; } = string.Empty;
    public string RewrittenQuery { get; set; } = string.Empty;
    public List<ResolvedEntity> ResolvedEntities { get; set; } = new();
    public List<string> IntentHints { get; set; } = new();
    public bool NeedsDecomposition { get; set; }
    public double Confidence { get; set; }
}

public class ResolvedEntity
{
    public string Raw { get; set; } = string.Empty;
    public string ResolvedAs { get; set; } = string.Empty;
    public string RecordType { get; set; } = string.Empty;
    public ResolvedIds MappedIds { get; set; } = new();
    public double Confidence { get; set; }
    public List<string> Evidence { get; set; } = new();
}

public class ResolvedIds
{
    public List<string> SectionIds { get; set; } = new();
    public List<string> TableIds { get; set; } = new();
    public List<string> TermIds { get; set; } = new();
    public List<string> FormulaIds { get; set; } = new();
}

// ─── Module 3: Query Decomposition ─────────────────────────────

public class DecompositionResult
{
    public List<SubQuery> SubQueries { get; set; } = new();
}

public class SubQuery
{
    public string SubQueryId { get; set; } = string.Empty;
    public string Intent { get; set; } = string.Empty;
    public string Question { get; set; } = string.Empty;
    public List<RetrievalTarget> Targets { get; set; } = new();
    public List<string> ArtifactTypes { get; set; } = new();
    public string Notes { get; set; } = string.Empty;
}

public class RetrievalTarget
{
    public string Type { get; set; } = string.Empty;
    public string Id { get; set; } = string.Empty;
    public List<string> RowHints { get; set; } = new();
}

// ─── Module 4: Retrieval ────────────────────────────────────────

public class RetrievalResult
{
    public List<SubQueryResult> SubQueryResults { get; set; } = new();
    public int TotalDocumentsRetrieved { get; set; }
}

public class SubQueryResult
{
    public string SubQueryId { get; set; } = string.Empty;
    public List<RetrievedDocument> Documents { get; set; } = new();
    public double SearchLatencyMs { get; set; }
}

public class RetrievedDocument
{
    public string Id { get; set; } = string.Empty;
    public string DocId { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? SectionId { get; set; }
    public string? SectionPath { get; set; }
    public double RelevanceScore { get; set; }
    public string? Content { get; set; }
    public string? DefinitionText { get; set; }
    public string? TableMarkdown { get; set; }
    public string? FormulaText { get; set; }
    public string? FormulaContext { get; set; }
    public List<string> VariablesText { get; set; } = new();
    public List<int> PdfPages { get; set; } = new();
    public List<int> PrintedPages { get; set; } = new();
    public List<string> LinkedTableIds { get; set; } = new();
    public List<string> LinkedFormulaIds { get; set; } = new();
    public List<string> LinkedTermIds { get; set; } = new();
}

// ─── Module 5: Context Assembly ─────────────────────────────────

public class AssembledContext
{
    public List<ContextBlock> Blocks { get; set; } = new();
    public int TotalTokenEstimate { get; set; }
    public List<string> ExpansionTrace { get; set; } = new();
}

public class ContextBlock
{
    public string SubQueryId { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public List<int> PrintedPages { get; set; } = new();
    public bool IsExpanded { get; set; }
    public string SourceId { get; set; } = string.Empty;
    public double RelevanceScore { get; set; }
}

// ─── Module 6: Answer Synthesis ─────────────────────────────────

public class SynthesisResult
{
    public string FullAnswer { get; set; } = string.Empty;
    public List<Citation> Citations { get; set; } = new();
    public double Confidence { get; set; }
    public List<string> EvidenceGaps { get; set; } = new();
    public double ProcessingTimeMs { get; set; }
}

public class Citation
{
    public string SourceId { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public List<int> PrintedPages { get; set; } = new();
}

// ─── Module 7: Evidence Validation ──────────────────────────────

public class ValidationResult
{
    public bool IsComplete { get; set; }
    public List<string> AddressedAspects { get; set; } = new();
    public List<string> MissingAspects { get; set; } = new();
    public List<SubQuery> AdditionalQueries { get; set; } = new();
    public bool ShouldIterate { get; set; }
    public int Iteration { get; set; }
}

// ─── Grounding Context ──────────────────────────────────────────

public class GroundingContext
{
    public string DocId { get; set; } = string.Empty;
    public VocabularyMicro? VocabMicro { get; set; }
    public SectionDependencyGraph? DependencyGraph { get; set; }
    public ChatPromptTemplate? ChatPrompt { get; set; }
}
