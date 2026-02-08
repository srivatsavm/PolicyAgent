using PolicyAgent.Functions.Chat.Models;
using PolicyAgent.Functions.Indexing.Models;

namespace PolicyAgent.Functions.Chat.Services;

// ─── AG-UI Event Emitter ────────────────────────────────────────

public interface IAgUiEventEmitter
{
    Task EmitRunStartedAsync(string threadId, string runId);
    Task EmitRunFinishedAsync(string threadId, string runId);
    Task EmitRunErrorAsync(string message, string? code = null);
    Task EmitStepStartedAsync(string stepName);
    Task EmitStepFinishedAsync(string stepName);
    Task EmitActivitySnapshotAsync(string messageId, string activityType, object content);
    Task EmitTextMessageStartAsync(string messageId, string role = "assistant");
    Task EmitTextMessageContentAsync(string messageId, string delta);
    Task EmitTextMessageEndAsync(string messageId);
}

// ─── Module 1: Candidate Span Extractor ─────────────────────────

public interface ICandidateSpanExtractor
{
    Task<SpanExtractionResult> ExtractAsync(string userQuery);
}

// ─── Module 2: Query Rewriter ───────────────────────────────────

public interface IQueryRewriter
{
    Task<RewriteResult> RewriteAsync(
        SpanExtractionResult spans,
        VocabularyMicro? vocabMicro,
        string docId);
}

// ─── Module 3: Query Decomposer ────────────────────────────────

public interface IQueryDecomposer
{
    Task<DecompositionResult> DecomposeAsync(RewriteResult rewriteResult);
}

// ─── Module 4: Retrieval Executor ──────────────────────────────

public interface IRetrievalExecutor
{
    Task<RetrievalResult> ExecuteAsync(
        DecompositionResult decomposition,
        string docId);
}

// ─── Module 5: Context Assembler ───────────────────────────────

public interface IContextAssembler
{
    Task<AssembledContext> AssembleAsync(
        RetrievalResult retrievalResult,
        SectionDependencyGraph? depGraph,
        string docId);
}

// ─── Module 6: Answer Synthesizer ──────────────────────────────

public interface IAnswerSynthesizer
{
    Task<SynthesisResult> SynthesizeAsync(
        string originalQuestion,
        RewriteResult rewriteResult,
        DecompositionResult decomposition,
        AssembledContext context,
        ChatPromptTemplate? systemPrompt,
        List<ChatHistoryMessage> history,
        IAgUiEventEmitter emitter);
}

// ─── Module 7: Evidence Validator ──────────────────────────────

public interface IEvidenceValidator
{
    Task<ValidationResult> ValidateAsync(
        string originalQuestion,
        SynthesisResult synthesisResult,
        DecompositionResult decomposition);
}

// ─── Grounding Context Loader ──────────────────────────────────

public interface IGroundingContextLoader
{
    Task<GroundingContext> LoadAsync(string docId);
}

// ─── ReAct Agent Controller ────────────────────────────────────

public interface IPdsChatAgent
{
    Task RunAsync(
        string userMessage,
        List<ChatHistoryMessage> history,
        GroundingContext groundingContext,
        IAgUiEventEmitter emitter);
}
