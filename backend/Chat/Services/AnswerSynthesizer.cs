using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using PolicyAgent.Functions.Chat.Models;
using PolicyAgent.Functions.Indexing.Models;

namespace PolicyAgent.Functions.Chat.Services;

/// <summary>
/// Module 6: Generates the final answer from assembled context,
/// streaming it token-by-token via AG-UI events.
/// </summary>
public class AnswerSynthesizer : IAnswerSynthesizer
{
    private readonly ChatLlmClient _llm;
    private readonly ILogger<AnswerSynthesizer> _logger;

    public AnswerSynthesizer(ILogger<AnswerSynthesizer> logger)
    {
        _llm = new ChatLlmClient(logger);
        _logger = logger;
    }

    public async Task<SynthesisResult> SynthesizeAsync(
        string originalQuestion,
        RewriteResult rewriteResult,
        DecompositionResult decomposition,
        AssembledContext context,
        ChatPromptTemplate? systemPrompt,
        List<ChatHistoryMessage> history,
        IAgUiEventEmitter emitter)
    {
        _logger.LogInformation("Synthesizing answer for: {Question}", originalQuestion);
        var sw = Stopwatch.StartNew();

        var messages = BuildPromptMessages(originalQuestion, rewriteResult, context, systemPrompt, history);
        var messageId = $"msg-{Guid.NewGuid().ToString()[..8]}";

        await emitter.EmitTextMessageStartAsync(messageId);

        var fullAnswer = new StringBuilder();

        try
        {
            await _llm.StreamAsync(messages, async delta =>
            {
                fullAnswer.Append(delta);
                await emitter.EmitTextMessageContentAsync(messageId, delta);
            }, temperature: 0.3f, maxTokens: 4000);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Streaming failed, falling back to non-streaming");

            // Fallback to non-streaming
            if (fullAnswer.Length == 0)
            {
                var response = await _llm.CompleteWithMessagesAsync(messages, temperature: 0.3f, maxTokens: 4000);
                fullAnswer.Append(response);
                await emitter.EmitTextMessageContentAsync(messageId, response);
            }
        }

        await emitter.EmitTextMessageEndAsync(messageId);

        sw.Stop();
        var answer = fullAnswer.ToString();
        var citations = ExtractCitations(answer, context);
        var gaps = DetectEvidenceGaps(originalQuestion, answer);

        _logger.LogInformation("Synthesis complete: {Length} chars, {Citations} citations, {Gaps} gaps in {Ms}ms",
            answer.Length, citations.Count, gaps.Count, sw.ElapsedMilliseconds);

        return new SynthesisResult
        {
            FullAnswer = answer,
            Citations = citations,
            EvidenceGaps = gaps,
            Confidence = gaps.Count == 0 ? 0.9 : 0.6,
            ProcessingTimeMs = sw.ElapsedMilliseconds
        };
    }

    private List<(string role, string content)> BuildPromptMessages(
        string originalQuestion,
        RewriteResult rewriteResult,
        AssembledContext context,
        ChatPromptTemplate? systemPrompt,
        List<ChatHistoryMessage> history)
    {
        var messages = new List<(string role, string content)>();

        // System prompt
        var sysPrompt = systemPrompt?.SystemPrompt ?? DefaultSystemPrompt;
        messages.Add(("system", sysPrompt));

        // Chat history (last 10 messages)
        foreach (var msg in history.TakeLast(10))
        {
            messages.Add((msg.Role, msg.Content));
        }

        // Context + question
        var contextText = context.Blocks.Count > 0
            ? string.Join("\n\n---\n\n", context.Blocks.Select(b => b.Content))
            : "(No context documents were retrieved)";

        messages.Add(("user", $@"RETRIEVED CONTEXT:
{contextText}

---

QUESTION (original): {originalQuestion}
QUESTION (rewritten for PDS): {rewriteResult.RewrittenQuery}

Please answer the question based ONLY on the retrieved context above.
For each claim, cite the page number in brackets [p##].
If tables are relevant, present the relevant rows.
If formulas are relevant, show the formula and explain each variable.
If information is not found in the context, state that explicitly."));

        return messages;
    }

    private List<Citation> ExtractCitations(string answer, AssembledContext context)
    {
        var pageRefPattern = new Regex(@"\[p(\d+(?:-\d+)?)\]");
        var citations = new List<Citation>();
        var seen = new HashSet<string>();

        foreach (Match match in pageRefPattern.Matches(answer))
        {
            var pageStr = match.Groups[1].Value;
            var page = int.Parse(pageStr.Split('-')[0]);

            var block = context.Blocks.FirstOrDefault(b => b.PrintedPages.Contains(page));
            if (block != null && seen.Add(block.SourceId))
            {
                citations.Add(new Citation
                {
                    SourceId = block.SourceId,
                    Type = block.Type,
                    Title = block.Title,
                    PrintedPages = block.PrintedPages
                });
            }
        }

        return citations;
    }

    private List<string> DetectEvidenceGaps(string question, string answer)
    {
        var gaps = new List<string>();
        var lowerAnswer = answer.ToLowerInvariant();

        if (lowerAnswer.Contains("not found") || lowerAnswer.Contains("not available") || lowerAnswer.Contains("no information"))
            gaps.Add("Some information was not found in the retrieved context");
        if (lowerAnswer.Contains("not addressed") || lowerAnswer.Contains("not mentioned"))
            gaps.Add("Some aspects of the question were not addressed");

        return gaps;
    }

    private const string DefaultSystemPrompt = @"You are a helpful insurance policy assistant. You answer questions about 
Product Disclosure Statements (PDS) based on the retrieved context.

Guidelines:
- Answer ONLY based on the provided context
- Cite page numbers in brackets [p##] for every claim
- Present relevant table data when available
- If information is not in the context, say so explicitly
- Be precise and factual
- Use clear, professional language";
}
