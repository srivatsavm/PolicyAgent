using Microsoft.Extensions.Logging;
using PolicyAgent.Functions.Chat.Models;

namespace PolicyAgent.Functions.Chat.Services;

/// <summary>
/// ReAct Agent Controller — deterministic pipeline with ReAct loop at validation.
/// Orchestrates all 7 modules in sequence:
///   1. Span Extraction → 2. Query Rewrite → 3. Query Decompose
///   → [ReAct Loop: 4. Retrieve → 5. Assemble → 6. Synthesize → 7. Validate]
/// </summary>
public class PdsChatAgent : IPdsChatAgent
{
    private readonly ICandidateSpanExtractor _spanExtractor;
    private readonly IQueryRewriter _queryRewriter;
    private readonly IQueryDecomposer _queryDecomposer;
    private readonly IRetrievalExecutor _retrievalExecutor;
    private readonly IContextAssembler _contextAssembler;
    private readonly IAnswerSynthesizer _answerSynthesizer;
    private readonly IEvidenceValidator _evidenceValidator;
    private readonly ILogger<PdsChatAgent> _logger;
    private const int MaxIterations = 3;

    public PdsChatAgent(
        ICandidateSpanExtractor spanExtractor,
        IQueryRewriter queryRewriter,
        IQueryDecomposer queryDecomposer,
        IRetrievalExecutor retrievalExecutor,
        IContextAssembler contextAssembler,
        IAnswerSynthesizer answerSynthesizer,
        IEvidenceValidator evidenceValidator,
        ILogger<PdsChatAgent> logger)
    {
        _spanExtractor = spanExtractor;
        _queryRewriter = queryRewriter;
        _queryDecomposer = queryDecomposer;
        _retrievalExecutor = retrievalExecutor;
        _contextAssembler = contextAssembler;
        _answerSynthesizer = answerSynthesizer;
        _evidenceValidator = evidenceValidator;
        _logger = logger;
    }

    public async Task RunAsync(
        string userMessage,
        List<ChatHistoryMessage> history,
        GroundingContext groundingContext,
        IAgUiEventEmitter emitter)
    {
        var threadId = $"thread-{Guid.NewGuid():N}";
        var runId = $"run-{Guid.NewGuid():N}";

        _logger.LogInformation("Starting chat agent run {RunId} for doc {DocId}: {Message}",
            runId, groundingContext.DocId, userMessage);

        await emitter.EmitRunStartedAsync(threadId, runId);

        try
        {
            // ═══ STEP 1: Extract candidate spans ═══
            await emitter.EmitStepStartedAsync("span_extraction");
            var spans = await _spanExtractor.ExtractAsync(userMessage);
            await emitter.EmitActivitySnapshotAsync("act-spans", "SPANS",
                new { spans = spans.Spans.Select(s => s.Text).ToList(), count = spans.Spans.Count });
            await emitter.EmitStepFinishedAsync("span_extraction");

            // ═══ STEP 2: Rewrite query ═══
            await emitter.EmitStepStartedAsync("query_rewrite");
            var rewriteResult = await _queryRewriter.RewriteAsync(spans, groundingContext.VocabMicro, groundingContext.DocId);
            await emitter.EmitActivitySnapshotAsync("act-rewrite", "REWRITE", new
            {
                originalQuery = rewriteResult.OriginalQuery,
                rewrittenQuery = rewriteResult.RewrittenQuery,
                resolvedCount = rewriteResult.ResolvedEntities.Count,
                entities = rewriteResult.ResolvedEntities.Select(e => new { e.Raw, e.ResolvedAs, e.RecordType, e.Confidence }),
                intentHints = rewriteResult.IntentHints,
                needsDecomposition = rewriteResult.NeedsDecomposition
            });
            await emitter.EmitStepFinishedAsync("query_rewrite");

            // ═══ STEP 3: Decompose query ═══
            await emitter.EmitStepStartedAsync("query_decompose");
            var decomposition = await _queryDecomposer.DecomposeAsync(rewriteResult);
            await emitter.EmitActivitySnapshotAsync("act-decompose", "DECOMPOSE", new
            {
                subQueryCount = decomposition.SubQueries.Count,
                subQueries = decomposition.SubQueries.Select(sq => new
                {
                    id = sq.SubQueryId,
                    question = sq.Question,
                    intent = sq.Intent,
                    artifactTypes = sq.ArtifactTypes
                })
            });
            await emitter.EmitStepFinishedAsync("query_decompose");

            // ═══ ReAct LOOP ═══
            int iteration = 0;
            AssembledContext? cumulativeContext = null;

            while (iteration < MaxIterations)
            {
                iteration++;
                var stepSuffix = iteration > 1 ? $"_iteration_{iteration}" : "";

                // ═══ STEP 4: Retrieve documents ═══
                await emitter.EmitStepStartedAsync($"retrieval{stepSuffix}");
                var retrievalResult = await _retrievalExecutor.ExecuteAsync(decomposition, groundingContext.DocId);
                await emitter.EmitActivitySnapshotAsync($"act-retrieve-{iteration}", "RETRIEVE", new
                {
                    iteration,
                    totalDocuments = retrievalResult.TotalDocumentsRetrieved,
                    subQueryResults = retrievalResult.SubQueryResults.Select(r => new
                    {
                        subQueryId = r.SubQueryId,
                        documentsRetrieved = r.Documents.Count,
                        latencyMs = r.SearchLatencyMs,
                        documents = r.Documents.Take(5).Select(d => new
                        {
                            type = d.Type,
                            title = d.Title,
                            pages = d.PrintedPages,
                            score = Math.Round(d.RelevanceScore, 2)
                        })
                    })
                });
                await emitter.EmitStepFinishedAsync($"retrieval{stepSuffix}");

                // ═══ STEP 5: Assemble context ═══
                await emitter.EmitStepStartedAsync($"context_assembly{stepSuffix}");
                var context = await _contextAssembler.AssembleAsync(retrievalResult, groundingContext.DependencyGraph, groundingContext.DocId);
                cumulativeContext = MergeContexts(cumulativeContext, context);
                await emitter.EmitActivitySnapshotAsync($"act-context-{iteration}", "CONTEXT", new
                {
                    totalBlocks = cumulativeContext.Blocks.Count,
                    tokenEstimate = cumulativeContext.TotalTokenEstimate,
                    breakdown = cumulativeContext.Blocks.GroupBy(b => b.Type)
                        .ToDictionary(g => g.Key, g => g.Count()),
                    expansionTrace = cumulativeContext.ExpansionTrace.Take(5)
                });
                await emitter.EmitStepFinishedAsync($"context_assembly{stepSuffix}");

                // ═══ STEP 6: Synthesize answer ═══
                await emitter.EmitStepStartedAsync($"synthesis{stepSuffix}");
                var synthesisResult = await _answerSynthesizer.SynthesizeAsync(
                    userMessage, rewriteResult, decomposition, cumulativeContext,
                    groundingContext.ChatPrompt, history, emitter);
                await emitter.EmitStepFinishedAsync($"synthesis{stepSuffix}");

                // ═══ STEP 7: Validate evidence ═══
                await emitter.EmitStepStartedAsync($"validation{stepSuffix}");
                var validation = await _evidenceValidator.ValidateAsync(userMessage, synthesisResult, decomposition);
                await emitter.EmitActivitySnapshotAsync($"act-validate-{iteration}", "VALIDATE", new
                {
                    isComplete = validation.IsComplete,
                    addressedAspects = validation.AddressedAspects,
                    gaps = validation.MissingAspects,
                    iteration
                });
                await emitter.EmitStepFinishedAsync($"validation{stepSuffix}");

                if (!validation.ShouldIterate || iteration >= MaxIterations)
                {
                    _logger.LogInformation("Chat agent completed at iteration {Iteration}, complete={Complete}",
                        iteration, validation.IsComplete);
                    break;
                }

                // Prepare next iteration with additional queries
                decomposition = new DecompositionResult { SubQueries = validation.AdditionalQueries };
                _logger.LogInformation("ReAct loop iteration {Iteration}: {AddlQueries} additional queries",
                    iteration + 1, validation.AdditionalQueries.Count);
            }

            await emitter.EmitRunFinishedAsync(threadId, runId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Chat agent run {RunId} failed", runId);
            await emitter.EmitRunErrorAsync(ex.Message);
        }
    }

    private AssembledContext MergeContexts(AssembledContext? existing, AssembledContext newContext)
    {
        if (existing == null) return newContext;

        var seenIds = new HashSet<string>(existing.Blocks.Select(b => b.SourceId));
        var mergedBlocks = existing.Blocks.ToList();

        foreach (var block in newContext.Blocks)
        {
            if (seenIds.Add(block.SourceId))
            {
                mergedBlocks.Add(block);
            }
        }

        return new AssembledContext
        {
            Blocks = mergedBlocks,
            TotalTokenEstimate = existing.TotalTokenEstimate + newContext.TotalTokenEstimate,
            ExpansionTrace = existing.ExpansionTrace.Concat(newContext.ExpansionTrace).ToList()
        };
    }
}
