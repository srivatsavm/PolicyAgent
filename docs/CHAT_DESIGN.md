# PDS Document Chat — Query Processing & Answer Synthesis Design

> **Scope:** Detailed design for the end-to-end chat feature — from a user clicking the 💬 icon on a document, through query understanding, rewriting, decomposition, retrieval, synthesis, and streaming the answer back with full thinking visibility via AG-UI.

---

## Table of Contents

1. [Overview & Architecture](#1-overview--architecture)
2. [What AG-UI Is and Why (Not CopilotKit)](#2-what-ag-ui-is-and-why-not-copilotkit)
3. [Frontend — Chat UI Integration](#3-frontend--chat-ui-integration)
4. [AG-UI Event Protocol & Thinking Panel](#4-ag-ui-event-protocol--thinking-panel)
5. [Backend — Chat Endpoint & SSE Streaming](#5-backend--chat-endpoint--sse-streaming)
6. [Module 1: Candidate Span Extractor](#6-module-1-candidate-span-extractor)
7. [Module 2: Query Rewriter](#7-module-2-query-rewriter)
8. [Module 3: Query Decomposer](#8-module-3-query-decomposer)
9. [Module 4: Retrieval Executor](#9-module-4-retrieval-executor)
10. [Module 5: Context Assembler](#10-module-5-context-assembler)
11. [Module 6: Answer Synthesizer](#11-module-6-answer-synthesizer)
12. [Module 7: Evidence Validator (ReAct Loop)](#12-module-7-evidence-validator-react-loop)
13. [ReAct Agent Controller](#13-react-agent-controller)
14. [Grounding Context Loading](#14-grounding-context-loading)
15. [Complete Data Flow Trace (Worked Example)](#15-complete-data-flow-trace-worked-example)
16. [Module Interface Summary](#16-module-interface-summary)
17. [Error Handling & Edge Cases](#17-error-handling--edge-cases)
18. [Chat History & Follow-Up Questions](#18-chat-history--follow-up-questions)
19. [Configuration & Tuning Parameters](#19-configuration--tuning-parameters)
20. [New Files & Integration Points](#20-new-files--integration-points)
21. [Implementation Checklist](#21-implementation-checklist)

---

## 1. Overview & Architecture

```
┌──────────────────────────────────────────────────────────────────────┐
│                        FRONTEND (React)                               │
│                                                                       │
│  DocumentViewer ─────── Chat Panel ─────── Thinking Panel             │
│  (existing)             (new: 💬 icon)     (new: AG-UI activities)    │
│                              │                    ▲                    │
│                              │ SSE stream         │ AG-UI events      │
│                              ▼                    │                    │
│                     EventSource / fetch           │                    │
│                     (AG-UI client)                │                    │
└──────────────────────────────────────────────────────────────────────┘
                               │ POST /api/chat/{docId}
                               │ + SSE response stream
                               ▼
┌──────────────────────────────────────────────────────────────────────┐
│                    BACKEND (Azure Functions .NET)                      │
│                                                                       │
│  ChatFunction (new endpoint)                                          │
│       │                                                               │
│       ▼                                                               │
│  ReAct Agent Controller (Microsoft Agent Framework)                   │
│       │                                                               │
│       ├── Tool: CandidateSpanExtractor                                │
│       ├── Tool: QueryRewriter                                         │
│       ├── Tool: QueryDecomposer                                       │
│       ├── Tool: RetrievalExecutor                                     │
│       ├── Tool: ContextAssembler                                      │
│       ├── Tool: AnswerSynthesizer                                     │
│       └── Tool: EvidenceValidator                                     │
│                                                                       │
│  Each tool emits AG-UI events (StepStarted/Finished, Activity, Text)  │
│  via an IEventEmitter that writes to the SSE response stream          │
│                                                                       │
│       ▼                          ▼                                    │
│  policy-knowledge-v1        policy-vocab-v1                           │
│  (AI Search)                (AI Search)                               │
└──────────────────────────────────────────────────────────────────────┘
```

### Why 7 Modules?

Each module handles **one concern** with a well-defined input/output contract:

| # | Module | Responsibility |
|---|--------|---------------|
| 1 | **Candidate Span Extractor** | Extract noun phrases and key terms from raw user query |
| 2 | **Query Rewriter** | Map user language → PDS canonical language using vocab grounding + vocab index |
| 3 | **Query Decomposer** | Split complex multi-part questions into focused sub-queries with targets |
| 4 | **Retrieval Executor** | Execute sub-queries against AI Search with filters, retrieve documents |
| 5 | **Context Assembler** | Expand retrieved docs using dependency graph, assemble LLM context |
| 6 | **Answer Synthesizer** | Generate the final answer from assembled context, stream it to user |
| 7 | **Evidence Validator** | Check answer completeness, trigger ReAct loop if gaps exist |

---

## 2. What AG-UI Is and Why (Not CopilotKit)

**AG-UI** (Agent-User Interaction Protocol) is an open, event-based protocol that standardizes how AI agents communicate with frontend applications. It defines ~16 event types covering:

- **Lifecycle**: `RunStarted`, `RunFinished`, `RunError`
- **Steps**: `StepStarted`, `StepFinished` (named phases — perfect for showing rewrite/decompose/retrieve/synthesize)
- **Text streaming**: `TextMessageStart`, `TextMessageContent`, `TextMessageEnd`
- **Tool calls**: `ToolCallStart`, `ToolCallArgs`, `ToolCallEnd`, `ToolCallResult`
- **State/Activity**: `ActivitySnapshot`, `ActivityDelta` (structured data for thinking panel)
- **Reasoning** (draft): `ReasoningStart`, `ReasoningMessageContent`, `ReasoningEnd`

### Why AG-UI directly (not CopilotKit)?

- CopilotKit is a full-featured React framework that **wraps** AG-UI. It adds UI components, state management, and opinions about layout.
- For this project, we need **granular control** over the chat panel design (it's embedded in an existing DocumentViewer, not a standalone app).
- AG-UI's event protocol is simple enough to consume directly with `EventSource` or `fetch` with streaming.
- The backend can emit AG-UI events as **Server-Sent Events (SSE)** — no WebSocket infrastructure needed.

### What We Implement

| Layer | Technology |
|-------|-----------|
| Protocol | AG-UI event types (JSON over SSE) |
| Backend emission | Custom `IAgUiEventEmitter` that writes to `HttpResponseData` stream |
| Frontend consumption | Native `EventSource` API or `fetch` with `ReadableStream` |
| Frontend rendering | Custom React components (ChatPanel, ThinkingPanel) |

---

## 3. Frontend — Chat UI Integration

### 3.1 Chat Icon on Document

**Location:** `DocumentViewer.tsx` — add a floating 💬 button that opens/closes the chat panel.

```tsx
// In DocumentViewer.tsx toolbar section:
<button 
  onClick={() => setChatOpen(!chatOpen)} 
  className="chat-toggle-btn"
  title="Chat with this document"
>
  <MessageCircle size={20} />
  Chat
</button>
```

### 3.2 Layout When Chat Is Open

```
┌────────────────────────────────────────────────────────────────────────┐
│ Document Toolbar: [← Back] [Title] [Index] [Chat 💬]                  │
├──────────────────────────┬─────────────────────────────────────────────┤
│                          │                                             │
│  Document Content        │  Chat Panel (right sidebar, ~400px)         │
│  (existing viewer)       │  ┌─────────────────────────────────────┐   │
│                          │  │ 🧠 Thinking (collapsible)           │   │
│  Sections, Tables,       │  │   ► Rewrite: "melanoma" → "cancer" │   │
│  Formulas, Definitions   │  │   ► Decompose: 2 sub-queries       │   │
│                          │  │   ► Retrieve: 4 docs from p18-21   │   │
│                          │  │   ► Synthesize: streaming...        │   │
│                          │  ├─────────────────────────────────────┤   │
│                          │  │                                     │   │
│                          │  │  Chat Messages                      │   │
│                          │  │                                     │   │
│                          │  │  User: Am I covered for melanoma?   │   │
│                          │  │                                     │   │
│                          │  │  Agent: Yes, melanoma falls under   │   │
│                          │  │  the Cancer definition [p39] and    │   │
│                          │  │  is covered under Trauma Cover      │   │
│                          │  │  [p18-19]. The benefit payable      │   │
│                          │  │  is 100% of your sum insured...     │   │
│                          │  │                                     │   │
│                          │  ├─────────────────────────────────────┤   │
│                          │  │ [Type your question...]    [Send ▶] │   │
│                          │  └─────────────────────────────────────┘   │
└──────────────────────────┴─────────────────────────────────────────────┘
```

### 3.3 New Frontend Components

| Component | File | Purpose |
|-----------|------|---------|
| `ChatPanel` | `frontend/src/features/chat/components/ChatPanel.tsx` | Main chat container (message list, input, thinking panel) |
| `ChatMessage` | `frontend/src/features/chat/components/ChatMessage.tsx` | Renders a single message (user or agent) with markdown + citations |
| `ThinkingPanel` | `frontend/src/features/chat/components/ThinkingPanel.tsx` | Renders AG-UI StepStarted/StepFinished + ActivitySnapshot events |
| `ChatInput` | `frontend/src/features/chat/components/ChatInput.tsx` | Text input with send button |
| `CitationLink` | `frontend/src/features/chat/components/CitationLink.tsx` | Clickable [p18] reference that scrolls document viewer to that page/section |
| `useAgUiStream` | `frontend/src/features/chat/hooks/useAgUiStream.ts` | Custom hook that consumes SSE stream and dispatches AG-UI events |

### 3.4 `useAgUiStream` Hook — AG-UI SSE Consumer

```typescript
// frontend/src/features/chat/hooks/useAgUiStream.ts

interface AgUiState {
  runId: string | null;
  status: 'idle' | 'running' | 'completed' | 'error';
  steps: StepState[];           // StepStarted/Finished events
  activities: ActivityState[];  // ActivitySnapshot/Delta events
  messages: ChatMessage[];      // TextMessage events → assembled messages
  currentMessage: string;       // Accumulating TextMessageContent deltas
  error: string | null;
}

interface StepState {
  stepName: string;
  status: 'started' | 'finished';
  startedAt: number;
  finishedAt?: number;
}

interface ActivityState {
  messageId: string;
  activityType: string;  // "REWRITE", "DECOMPOSE", "RETRIEVE", "SYNTHESIZE"
  content: any;          // Structured JSON payload
}

function useAgUiStream(apiBaseUrl: string) {
  const [state, dispatch] = useReducer(agUiReducer, initialState);

  const sendMessage = useCallback(async (docId: string, message: string, history: ChatMessage[]) => {
    dispatch({ type: 'RUN_START' });

    const response = await fetch(`${apiBaseUrl}/chat/${docId}`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ message, history }),
    });

    const reader = response.body!.getReader();
    const decoder = new TextDecoder();
    let buffer = '';

    while (true) {
      const { done, value } = await reader.read();
      if (done) break;

      buffer += decoder.decode(value, { stream: true });
      const lines = buffer.split('\n');
      buffer = lines.pop()!; // Keep incomplete line in buffer

      for (const line of lines) {
        if (line.startsWith('data: ')) {
          const event = JSON.parse(line.slice(6));
          dispatch({ type: 'AG_UI_EVENT', event });
        }
      }
    }
  }, [apiBaseUrl]);

  return { state, sendMessage };
}
```

### 3.5 AG-UI Event Reducer

```typescript
function agUiReducer(state: AgUiState, action: AgUiAction): AgUiState {
  if (action.type === 'RUN_START') {
    return { ...initialState, status: 'running' };
  }
  
  const event = action.event;
  switch (event.type) {
    case 'RunStarted':
      return { ...state, runId: event.runId, status: 'running' };
    
    case 'StepStarted':
      return { ...state, steps: [...state.steps, { stepName: event.stepName, status: 'started', startedAt: Date.now() }] };
    
    case 'StepFinished':
      return { ...state, steps: state.steps.map(s => s.stepName === event.stepName ? { ...s, status: 'finished', finishedAt: Date.now() } : s) };
    
    case 'ActivitySnapshot':
      return { ...state, activities: [...state.activities.filter(a => a.messageId !== event.messageId), { messageId: event.messageId, activityType: event.activityType, content: event.content }] };
    
    case 'TextMessageStart':
      return { ...state, currentMessage: '' };
    
    case 'TextMessageContent':
      return { ...state, currentMessage: state.currentMessage + event.delta };
    
    case 'TextMessageEnd':
      return { ...state, messages: [...state.messages, { role: 'assistant', content: state.currentMessage }], currentMessage: '' };
    
    case 'RunFinished':
      return { ...state, status: 'completed' };
    
    case 'RunError':
      return { ...state, status: 'error', error: event.message };
    
    default:
      return state;
  }
}
```

---

## 4. AG-UI Event Protocol & Thinking Panel

### 4.1 Complete Event Flow for a Chat Query

The backend emits these events in order. Each event is a JSON line prefixed with `data: ` (SSE format).

```
1. data: {"type":"RunStarted","threadId":"t1","runId":"r1"}
2. data: {"type":"StepStarted","stepName":"span_extraction"}
3. data: {"type":"ActivitySnapshot","messageId":"act-1","activityType":"SPANS","content":{"spans":["melanoma","covered","how much"]}}
4. data: {"type":"StepFinished","stepName":"span_extraction"}
5. data: {"type":"StepStarted","stepName":"query_rewrite"}
6. data: {"type":"ActivitySnapshot","messageId":"act-2","activityType":"REWRITE","content":{...rewrite result...}}
7. data: {"type":"StepFinished","stepName":"query_rewrite"}
8. data: {"type":"StepStarted","stepName":"query_decompose"}
9. data: {"type":"ActivitySnapshot","messageId":"act-3","activityType":"DECOMPOSE","content":{...sub-queries...}}
10. data: {"type":"StepFinished","stepName":"query_decompose"}
11. data: {"type":"StepStarted","stepName":"retrieval"}
12. data: {"type":"ActivitySnapshot","messageId":"act-4","activityType":"RETRIEVE","content":{...retrieved docs per SQ...}}
13. data: {"type":"StepFinished","stepName":"retrieval"}
14. data: {"type":"StepStarted","stepName":"context_assembly"}
15. data: {"type":"ActivitySnapshot","messageId":"act-5","activityType":"CONTEXT","content":{...expanded context summary...}}
16. data: {"type":"StepFinished","stepName":"context_assembly"}
17. data: {"type":"StepStarted","stepName":"synthesis"}
18. data: {"type":"TextMessageStart","messageId":"msg-1","role":"assistant"}
19. data: {"type":"TextMessageContent","messageId":"msg-1","delta":"Yes, "}
20. data: {"type":"TextMessageContent","messageId":"msg-1","delta":"melanoma falls "}
21. data: {"type":"TextMessageContent","messageId":"msg-1","delta":"under the Cancer..."}
...  (streaming tokens)
22. data: {"type":"TextMessageEnd","messageId":"msg-1"}
23. data: {"type":"StepFinished","stepName":"synthesis"}
24. data: {"type":"StepStarted","stepName":"validation"}
25. data: {"type":"ActivitySnapshot","messageId":"act-6","activityType":"VALIDATE","content":{"isComplete":true,"gaps":[]}}
26. data: {"type":"StepFinished","stepName":"validation"}
27. data: {"type":"RunFinished","threadId":"t1","runId":"r1"}
```

### 4.2 If ReAct Loop Triggers (Iteration 2)

If the Evidence Validator detects gaps:

```
25. data: {"type":"ActivitySnapshot","messageId":"act-6","activityType":"VALIDATE","content":{"isComplete":false,"gaps":["waiver conditions not addressed"],"iteration":1}}
26. data: {"type":"StepFinished","stepName":"validation"}
27. data: {"type":"StepStarted","stepName":"retrieval_iteration_2"}
28. data: {"type":"ActivitySnapshot","messageId":"act-7","activityType":"RETRIEVE","content":{...additional docs...}}
29. data: {"type":"StepFinished","stepName":"retrieval_iteration_2"}
30. data: {"type":"StepStarted","stepName":"synthesis_iteration_2"}
31. data: {"type":"TextMessageStart","messageId":"msg-2","role":"assistant"}
32. ... (streaming supplemental answer)
33. data: {"type":"TextMessageEnd","messageId":"msg-2"}
34. data: {"type":"StepFinished","stepName":"synthesis_iteration_2"}
35. data: {"type":"RunFinished","threadId":"t1","runId":"r1"}
```

### 4.3 Thinking Panel Rendering

The `ThinkingPanel` component maps AG-UI events to a tree view:

```tsx
// ThinkingPanel.tsx (pseudo-rendering)
<div className="thinking-panel">
  <h4>🧠 Agent Thinking</h4>
  
  {steps.map(step => (
    <div key={step.stepName} className={`step ${step.status}`}>
      <span className="step-icon">
        {step.status === 'started' ? '⏳' : '✅'}
      </span>
      <span className="step-name">{formatStepName(step.stepName)}</span>
      {step.finishedAt && (
        <span className="step-time">
          [{((step.finishedAt - step.startedAt) / 1000).toFixed(1)}s]
        </span>
      )}
      
      {/* Render activity detail for this step */}
      {getActivityForStep(step.stepName) && (
        <ActivityDetail activity={getActivityForStep(step.stepName)} />
      )}
    </div>
  ))}
</div>
```

**ActivityDetail by type:**

| activityType | What to render |
|---|---|
| `SPANS` | List of extracted candidate spans as pills/tags |
| `REWRITE` | Original query → rewritten query, with resolved entities table (raw → canonical, confidence) |
| `DECOMPOSE` | Tree of sub-queries, each showing target artefact types and IDs |
| `RETRIEVE` | Per sub-query: list of retrieved documents with type, title, page numbers |
| `CONTEXT` | Summary of expanded context: total sections, tables, formulas, definitions loaded |
| `VALIDATE` | Completeness check: ✅ complete or ⚠️ gaps detected with gap descriptions |

---

## 5. Backend — Chat Endpoint & SSE Streaming

### 5.1 New Azure Function

```csharp
// backend/Chat/Functions/ChatFunctions.cs

[Function("ChatWithDocument")]
public async Task<HttpResponseData> ChatWithDocument(
    [HttpTrigger(AuthorizationLevel.Function, "post", Route = "chat/{docId}")]
    HttpRequestData req, string docId)
{
    var request = await req.ReadFromJsonAsync<ChatRequest>();
    
    // Set up SSE response
    var response = req.CreateResponse(HttpStatusCode.OK);
    response.Headers.Add("Content-Type", "text/event-stream");
    response.Headers.Add("Cache-Control", "no-cache");
    response.Headers.Add("Connection", "keep-alive");
    response.Headers.Add("Access-Control-Allow-Origin", "*");
    
    var eventEmitter = new SseEventEmitter(response.Body);
    
    // Load grounding context for this document
    var groundingContext = await _groundingLoader.LoadAsync(docId);
    
    // Create and run the ReAct agent
    var agent = _agentFactory.CreatePdsChatAgent(groundingContext, eventEmitter);
    await agent.RunAsync(request.Message, request.History);
    
    return response;
}
```

### 5.2 Chat Request/Response Models

```csharp
public class ChatRequest
{
    public string Message { get; set; }
    public List<ChatHistoryMessage> History { get; set; } = new();
}

public class ChatHistoryMessage
{
    public string Role { get; set; }  // "user" or "assistant"
    public string Content { get; set; }
}
```

### 5.3 SSE Event Emitter

```csharp
// backend/Chat/Services/SseEventEmitter.cs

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

public class SseEventEmitter : IAgUiEventEmitter
{
    private readonly Stream _outputStream;
    private readonly StreamWriter _writer;

    public SseEventEmitter(Stream outputStream)
    {
        _outputStream = outputStream;
        _writer = new StreamWriter(outputStream, leaveOpen: true) { AutoFlush = true };
    }

    private async Task EmitAsync(object agUiEvent)
    {
        var json = JsonSerializer.Serialize(agUiEvent);
        await _writer.WriteLineAsync($"data: {json}");
        await _writer.WriteLineAsync(); // SSE requires blank line between events
        await _writer.FlushAsync();
    }

    public async Task EmitRunStartedAsync(string threadId, string runId)
        => await EmitAsync(new { type = "RunStarted", threadId, runId });

    public async Task EmitStepStartedAsync(string stepName)
        => await EmitAsync(new { type = "StepStarted", stepName });

    public async Task EmitActivitySnapshotAsync(string messageId, string activityType, object content)
        => await EmitAsync(new { type = "ActivitySnapshot", messageId, activityType, content });

    public async Task EmitTextMessageContentAsync(string messageId, string delta)
        => await EmitAsync(new { type = "TextMessageContent", messageId, delta });

    // ... remaining methods follow same pattern
}
```

---

## 6. Module 1: Candidate Span Extractor

### Purpose

Extract **noun phrases, key terms, and potential entity mentions** from the raw user query before any PDS-specific processing. This produces the "spans" that the Query Rewriter will attempt to resolve.

### Interface

```csharp
public interface ICandidateSpanExtractor
{
    Task<SpanExtractionResult> ExtractAsync(string userQuery);
}

public class SpanExtractionResult
{
    public string OriginalQuery { get; set; }
    public List<CandidateSpan> Spans { get; set; } = new();
    public string NormalizedQuery { get; set; }  // lowercased, trimmed, de-duplicated
}

public class CandidateSpan
{
    public string Text { get; set; }          // "melanoma"
    public string Normalized { get; set; }    // "melanoma" (lowercased)
    public SpanType Type { get; set; }        // NounPhrase, Number, Condition, Action
    public int StartIndex { get; set; }
    public int EndIndex { get; set; }
}

public enum SpanType { NounPhrase, Number, Condition, Action, Question }
```

### Implementation Strategy

**Option A (LLM-based, recommended for accuracy):**
Use a short LLM call with a focused prompt:

```text
System: Extract candidate spans from this insurance policy question. 
Return ONLY a JSON array of spans. Each span is a key term, noun phrase, 
condition name, or action the user is asking about.

User: "Am I covered for melanoma and stroke, how much would be paid?"

Output: ["melanoma", "stroke", "covered", "how much", "paid"]
```

**Option B (Rule-based, faster, for latency-sensitive scenarios):**
- Use regex/NLP patterns to extract noun phrases
- Filter out stop words
- Keep numbers, medical terms, insurance terms

**Recommended:** Use Option A (LLM) with a **fast model** (GPT-4o-mini or similar small completion) — typical latency <200ms for this simple extraction.

### AG-UI Events Emitted

```
StepStarted("span_extraction")
ActivitySnapshot("act-spans", "SPANS", { spans: ["melanoma", "stroke", "covered", "how much"] })
StepFinished("span_extraction")
```

---

## 7. Module 2: Query Rewriter

### Purpose

Map each candidate span from **user language** to **PDS canonical language** using the Vocabulary Grounding and the `policy-vocab-v1` AI Search index. The output is a rewritten query with resolved entities and routing hints.

### Interface

```csharp
public interface IQueryRewriter
{
    Task<RewriteResult> RewriteAsync(
        SpanExtractionResult spans,
        VocabularyMicro vocabMicro,       // In-memory (from Cosmos)
        string docId);                     // For AI Search filtering
}

public class RewriteResult
{
    public string OriginalQuery { get; set; }
    public string RewrittenQuery { get; set; }     // "Cancer (from melanoma) and Stroke coverage; benefit payable"
    public List<ResolvedEntity> ResolvedEntities { get; set; } = new();
    public List<string> IntentHints { get; set; } = new();  // ["benefit_schedule", "definition_lookup"]
    public bool NeedsDecomposition { get; set; }
    public double Confidence { get; set; }
}

public class ResolvedEntity
{
    public string Raw { get; set; }              // "melanoma"
    public string ResolvedAs { get; set; }       // "cancer"
    public string RecordType { get; set; }       // "embedding_anchor", "definition_term", "canonical_concept", etc.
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
```

### Resolution Strategy (3-tier)

For each candidate span, attempt resolution in this order:

#### Tier 1: Exact Match (local, no API call)

Check the span against `VocabularyMicro.SynonymMap`:

```csharp
// Normalize span: lowercase, collapse whitespace
var normalized = NormalizeText(span.Text);

// Check synonym_map
if (vocabMicro.TopSynonyms.TryGetValue(normalized, out var synonymTargets))
{
    // Direct hit: "waiting period" → canonicalTerm "waiting_period"
    return ResolvedEntity { ResolvedAs = synonymTargets[0], RecordType = "synonym", Confidence = 0.95 };
}

// Check canonical terms directly
var termMatch = vocabMicro.CanonicalTerms.FirstOrDefault(t => 
    t.Term == normalized || t.SectionIds.Any(s => s.Contains(normalized)));
if (termMatch != null)
{
    return ResolvedEntity { ResolvedAs = termMatch.Term, RecordType = "canonical_concept", Confidence = 0.90 };
}

// Check definition terms
var defnMatch = vocabMicro.DefinitionTerms.FirstOrDefault(d => 
    d.Term.ToLower() == normalized || d.Aliases.Any(a => a.ToLower() == normalized));
if (defnMatch != null)
{
    return ResolvedEntity { ResolvedAs = defnMatch.Term, RecordType = "definition_term", Confidence = 0.90 };
}
```

#### Tier 2: Fuzzy/Hybrid Search (AI Search API call)

For spans NOT resolved by Tier 1, batch-query `policy-vocab-v1`:

```csharp
// Single hybrid query with multiple spans batched
var searchResults = await _searchClient.SearchAsync("policy-vocab-v1", new SearchQuery
{
    QueryText = string.Join(" ", unresolvedSpans.Select(s => s.Text)),
    Filter = $"docId eq '{docId}'",
    QueryType = "semantic",
    SemanticConfigurationName = "vocab-semantic-config",
    Top = 5 * unresolvedSpans.Count,
    Select = "id,recordType,canonicalTerm,normalizedLabel,sectionIds,tableIds,termIds,intentHint"
});

// Match results back to specific spans
foreach (var span in unresolvedSpans)
{
    var bestMatch = searchResults
        .Where(r => r.Score > 0.7 && 
               (r.NormalizedLabel.Contains(span.Normalized) || r.SurfaceForms.Contains(span.Normalized)))
        .OrderByDescending(r => r.Score)
        .FirstOrDefault();
    
    if (bestMatch != null)
    {
        resolved.Add(new ResolvedEntity { ResolvedAs = bestMatch.CanonicalTerm, ... });
    }
}
```

#### Tier 3: Embedding Fallback (for still-unresolved spans)

For spans STILL unresolved, do a **vector-only search** against embedding anchors:

```csharp
// Vector search against embedding_anchor records
var vectorResults = await _searchClient.VectorSearchAsync("policy-vocab-v1", new VectorQuery
{
    Vector = await _embeddingService.GetEmbeddingAsync(span.Text),
    Filter = $"docId eq '{docId}' and recordType eq 'embedding_anchor'",
    Top = 3,
    Select = "id,canonicalTerm,normalizedLabel,sectionIds,tableIds"
});

// Accept if similarity > threshold (configurable, default 0.75)
var bestAnchor = vectorResults.FirstOrDefault(r => r.Score > 0.75);
if (bestAnchor != null)
{
    resolved.Add(new ResolvedEntity
    {
        Raw = span.Text,
        ResolvedAs = bestAnchor.CanonicalTerm,
        RecordType = "embedding_anchor",
        Confidence = bestAnchor.Score,
        Evidence = new List<string> { $"Vector similarity: {bestAnchor.Score:F2}" }
    });
}
```

### Assemble Rewritten Query

After all resolutions, use an LLM to produce the `RewrittenQuery`:

```text
System: Rewrite this insurance question using the resolved policy terms.
Original: "Am I covered for melanoma and stroke, how much would be paid?"
Resolved terms: melanoma→cancer (embedding_anchor), stroke→stroke (definition_term)
Output a single concise rewritten query using the policy terms.

Output: "Cancer (melanoma) and Stroke coverage under Trauma cover; benefit amount payable"
```

### Determine `NeedsDecomposition`

```csharp
NeedsDecomposition = 
    resolvedEntities.Count > 1 ||                          // Multiple concepts
    intentHints.Distinct().Count() > 1 ||                 // Multiple intents
    originalQuery.Contains(" and ") ||                     // Conjunction
    resolvedEntities.Any(e => e.RecordType == "table_row_entity" 
        && resolvedEntities.Any(e2 => e2.RecordType == "definition_term"));  // Mixed artifact types
```

### AG-UI Events Emitted

```json
// ActivitySnapshot for REWRITE step
{
  "activityType": "REWRITE",
  "content": {
    "originalQuery": "Am I covered for melanoma and stroke, how much would be paid?",
    "rewrittenQuery": "Cancer (melanoma) and Stroke coverage under Trauma cover; benefit amount payable",
    "resolvedEntities": [
      { "raw": "melanoma", "resolvedAs": "cancer", "recordType": "embedding_anchor", "confidence": 0.89,
        "mappedIds": { "sectionIds": ["sec::trauma-cover"], "tableIds": ["tbl::trauma-events"], "termIds": ["term::cancer"] }},
      { "raw": "stroke", "resolvedAs": "stroke", "recordType": "definition_term", "confidence": 0.95,
        "mappedIds": { "sectionIds": ["sec::trauma-cover"], "tableIds": ["tbl::trauma-events"], "termIds": ["term::stroke"] }}
    ],
    "intentHints": ["benefit_schedule"],
    "needsDecomposition": true
  }
}
```

---

## 8. Module 3: Query Decomposer

### Purpose

Split a rewritten query into **focused sub-queries**, each targeting specific artefact types and IDs. If `NeedsDecomposition == false`, produce a single sub-query.

### Interface

```csharp
public interface IQueryDecomposer
{
    Task<DecompositionResult> DecomposeAsync(RewriteResult rewriteResult);
}

public class DecompositionResult
{
    public List<SubQuery> SubQueries { get; set; } = new();
}

public class SubQuery
{
    public string SubQueryId { get; set; }    // "SQ1", "SQ2"
    public string Intent { get; set; }        // "benefit_schedule", "definition_lookup"
    public string Question { get; set; }      // "Is Cancer covered under Trauma Cover and how much is payable?"
    public List<RetrievalTarget> Targets { get; set; } = new();
    public List<string> ArtifactTypes { get; set; } = new();  // ["definition", "table", "section"]
    public string Notes { get; set; }         // Explanation for debugging
}

public class RetrievalTarget
{
    public string Type { get; set; }          // "section", "definition", "table", "formula"
    public string Id { get; set; }            // "sec::trauma-cover", "tbl::trauma-events"
    public List<string> RowHints { get; set; } = new();  // For table row filtering: ["Cancer", "Stroke"]
}
```

### Decomposition Rules

The decomposer uses an **LLM call** with the Vocabulary Micro as context:

```text
System: You are a PDS query decomposition engine. Given a rewritten query with 
resolved entities and routing targets, split it into focused sub-queries.

Rules:
1. Create ONE sub-query per distinct concept/entity group
2. Create SEPARATE sub-queries when the question spans multiple intents 
   (e.g., definition + calculation, or schedule + explanation)
3. Each sub-query must specify:
   - targets: which sections/tables/definitions/formulas to retrieve
   - artifactTypes: which artefact types are expected in the answer
4. If entities share the same section/table, they can be in ONE sub-query
5. Always include a definition sub-query when a defined term is involved
6. Maximum 5 sub-queries per user question

Input:
  rewrittenQuery: "{rewriteResult.RewrittenQuery}"
  resolvedEntities: {json(rewriteResult.ResolvedEntities)}
  
Output: JSON array of sub-queries
```

### Decomposition Patterns

| User Query Pattern | Decomposition |
|---|---|
| Single concept ("what is waiting period?") | SQ1: definition lookup for term::waiting-period |
| Single concept + table ("how long for paraplegia?") | SQ1: table lookup tbl::specific-injuries + section |
| Multiple concepts ("melanoma AND stroke") | SQ1: cancer coverage (table + section), SQ2: stroke coverage (table + section) — OR merge if same table |
| Concept + calculation ("how is premium calculated?") | SQ1: premium section, SQ2: formula lookup |
| Mixed intent ("what is TPD and how much does it cost?") | SQ1: TPD definition, SQ2: TPD premium/schedule |

### Example Output

For query: "Am I covered for melanoma and stroke, how much would be paid?"

```json
{
  "subQueries": [
    {
      "subQueryId": "SQ1",
      "intent": "benefit_schedule",
      "question": "Is Cancer (mapped from melanoma) and Stroke covered under Trauma Cover?",
      "targets": [
        { "type": "table", "id": "tbl::trauma-events", "rowHints": ["Cancer", "Stroke"] },
        { "type": "section", "id": "sec::trauma-cover" }
      ],
      "artifactTypes": ["table", "section"],
      "notes": "Both entities route to the same table and section — combined into one SQ."
    },
    {
      "subQueryId": "SQ2",
      "intent": "definition_lookup",
      "question": "Policy definitions for Cancer and Stroke",
      "targets": [
        { "type": "definition", "id": "term::cancer" },
        { "type": "definition", "id": "term::stroke" }
      ],
      "artifactTypes": ["definition"],
      "notes": "Supporting definitions for the conditions mentioned."
    },
    {
      "subQueryId": "SQ3",
      "intent": "benefit_schedule",
      "question": "How much benefit is payable for Trauma Cover?",
      "targets": [
        { "type": "section", "id": "sec::trauma-cover" },
        { "type": "section", "id": "sec::what-youre-covered-for" }
      ],
      "artifactTypes": ["section"],
      "notes": "Benefit amount details typically in the main coverage section."
    }
  ]
}
```

### AG-UI Events Emitted

```json
{
  "activityType": "DECOMPOSE",
  "content": {
    "subQueryCount": 3,
    "subQueries": [
      { "id": "SQ1", "question": "Is Cancer and Stroke covered under Trauma Cover?", "targets": ["tbl::trauma-events", "sec::trauma-cover"] },
      { "id": "SQ2", "question": "Policy definitions for Cancer and Stroke", "targets": ["term::cancer", "term::stroke"] },
      { "id": "SQ3", "question": "How much benefit is payable for Trauma Cover?", "targets": ["sec::trauma-cover"] }
    ]
  }
}
```

---

## 9. Module 4: Retrieval Executor

### Purpose

Execute each sub-query against `policy-knowledge-v1` using hybrid (BM25 + vector) search with filters, semantic ranking, and type-specific topK.

### Interface

```csharp
public interface IRetrievalExecutor
{
    Task<RetrievalResult> ExecuteAsync(
        DecompositionResult decomposition,
        string docId);
}

public class RetrievalResult
{
    public List<SubQueryResult> SubQueryResults { get; set; } = new();
    public int TotalDocumentsRetrieved { get; set; }
}

public class SubQueryResult
{
    public string SubQueryId { get; set; }
    public List<RetrievedDocument> Documents { get; set; } = new();
    public double SearchLatencyMs { get; set; }
}

public class RetrievedDocument
{
    public string Id { get; set; }
    public string DocId { get; set; }
    public string Type { get; set; }           // "section", "definition", "table", "formula", "toc"
    public string Title { get; set; }
    public string SectionId { get; set; }
    public string SectionPath { get; set; }
    public double RelevanceScore { get; set; }
    
    // Content fields (populated based on type)
    public string Content { get; set; }         // For sections
    public string DefinitionText { get; set; }  // For definitions
    public string TableMarkdown { get; set; }   // For tables
    public string FormulaText { get; set; }     // For formulas
    public string FormulaContext { get; set; }   // For formulas
    public List<string> VariablesText { get; set; } = new();
    
    // Citation fields
    public List<int> PdfPages { get; set; } = new();
    public List<int> PrintedPages { get; set; } = new();
    
    // Cross-reference fields
    public List<string> LinkedTableIds { get; set; } = new();
    public List<string> LinkedFormulaIds { get; set; } = new();
    public List<string> LinkedTermIds { get; set; } = new();
}
```

### Retrieval Strategy Per Sub-Query

For each `SubQuery`, construct and execute an AI Search query:

#### A) Filter Construction

```csharp
var filters = new List<string>();
filters.Add($"docId eq '{docId}'");

// If specific targets are provided, use targeted retrieval
if (subQuery.Targets.Any())
{
    var typeFilters = subQuery.ArtifactTypes.Select(t => $"type eq '{t}'");
    filters.Add($"({string.Join(" or ", typeFilters)})");
    
    // Add specific ID filters
    var idFilters = subQuery.Targets
        .Where(t => !string.IsNullOrEmpty(t.Id))
        .Select(t => t.Type switch
        {
            "section" => $"sectionId eq '{t.Id}'",
            "table" => $"tableId eq '{t.Id}'",
            "definition" => $"termId eq '{t.Id}'",
            "formula" => $"formulaId eq '{t.Id}'",
            _ => ""
        })
        .Where(f => !string.IsNullOrEmpty(f));
    
    if (idFilters.Any())
        filters.Add($"({string.Join(" or ", idFilters)})");
}
```

#### B) Search Execution

```csharp
var searchOptions = new SearchOptions
{
    Filter = string.Join(" and ", filters),
    QueryType = SearchQueryType.Semantic,
    SemanticSearch = new SemanticSearchOptions
    {
        SemanticConfigurationName = "pds-semantic-config",
        QueryCaption = new QueryCaption(QueryCaptionType.Extractive)
    },
    Size = topK,  // Configurable per artifact type
    Select = {
        "id", "docId", "type", "title", "sectionId", "sectionPath",
        "content", "definitionText", "tableMarkdown", "formulaText", "formulaContext", "variablesText",
        "pdfPages", "printedPages",
        "linkedTableIds", "linkedFormulaIds", "linkedTermIds"
    }
};

// Hybrid search: text + vector
var results = await _searchClient.SearchAsync<SearchDocument>(
    subQuery.Question,
    searchOptions);
```

#### C) TopK Configuration

| Artifact Type | Default TopK | Notes |
|---|---|---|
| section | 5 | More sections for broad context |
| definition | 3 | Definitions are precise |
| table | 3 | Tables are specific |
| formula | 2 | Formulas are rare per query |
| toc | 2 | Only for navigation queries |

### AG-UI Events Emitted

```json
{
  "activityType": "RETRIEVE",
  "content": {
    "subQueryResults": [
      { "subQueryId": "SQ1", "documentsRetrieved": 3, "documents": [
        { "type": "table", "title": "Trauma Events", "pages": [20,21], "score": 0.94 },
        { "type": "section", "title": "Trauma cover", "pages": [18,19], "score": 0.91 }
      ]},
      { "subQueryId": "SQ2", "documentsRetrieved": 2, "documents": [
        { "type": "definition", "title": "Cancer", "pages": [39], "score": 0.96 },
        { "type": "definition", "title": "Stroke", "pages": [40], "score": 0.93 }
      ]}
    ],
    "totalDocuments": 5
  }
}
```

---

## 10. Module 5: Context Assembler

### Purpose

Take the raw retrieval results and **expand** them using the Section Dependency Graph, then **assemble** a structured context block optimized for LLM consumption.

### Interface

```csharp
public interface IContextAssembler
{
    Task<AssembledContext> AssembleAsync(
        RetrievalResult retrievalResult,
        SectionDependencyGraph depGraph,
        string docId);
}

public class AssembledContext
{
    public List<ContextBlock> Blocks { get; set; } = new();
    public int TotalTokenEstimate { get; set; }
    public List<string> ExpansionTrace { get; set; } = new();  // For debugging
}

public class ContextBlock
{
    public string SubQueryId { get; set; }
    public string Type { get; set; }          // "section", "definition", "table", "formula"
    public string Title { get; set; }
    public string Content { get; set; }        // The actual text/markdown to pass to LLM
    public List<int> PrintedPages { get; set; }
    public bool IsExpanded { get; set; }       // True if this was added via dependency expansion
    public string SourceId { get; set; }       // sectionId/tableId/termId/formulaId
}
```

### Expansion Logic

For each retrieved document, check the dependency graph and pull related artefacts:

```csharp
foreach (var doc in retrievedDocuments)
{
    // 1. If it's a section, also retrieve its linked tables/formulas/definitions
    if (doc.Type == "section" && depGraph.Sections.ContainsKey(doc.SectionId))
    {
        var deps = depGraph.Sections[doc.SectionId];
        
        foreach (var tableId in deps.LinkedTableIds)
        {
            if (!alreadyRetrieved.Contains(tableId))
            {
                var tableDoc = await FetchFromIndex("policy-knowledge-v1", tableId);
                if (tableDoc != null) expandedDocs.Add(tableDoc);
            }
        }
        
        foreach (var formulaId in deps.LinkedFormulaIds)
        {
            if (!alreadyRetrieved.Contains(formulaId))
            {
                var formulaDoc = await FetchFromIndex("policy-knowledge-v1", formulaId);
                if (formulaDoc != null) expandedDocs.Add(formulaDoc);
            }
        }
        
        // Optionally pull parent section for broader context
        if (deps.ParentSectionId != null && !alreadyRetrieved.Contains(deps.ParentSectionId))
        {
            var parentDoc = await FetchFromIndex("policy-knowledge-v1", deps.ParentSectionId);
            if (parentDoc != null) expandedDocs.Add(parentDoc);
        }
    }
    
    // 2. If it's a table, also retrieve the parent section for narrative context
    if (doc.Type == "table" && depGraph.TableToSections.ContainsKey(doc.Id))
    {
        foreach (var parentSectionId in depGraph.TableToSections[doc.Id])
        {
            if (!alreadyRetrieved.Contains(parentSectionId))
            {
                var sectionDoc = await FetchFromIndex("policy-knowledge-v1", parentSectionId);
                if (sectionDoc != null) expandedDocs.Add(sectionDoc);
            }
        }
    }
}
```

### Expansion Limits

| Artifact Type | Max Expanded per SubQuery |
|---|---|
| Sections | 10 total (retrieved + expanded) |
| Tables | 5 total |
| Formulas | 3 total |
| Definitions | 8 total |

### Context Block Assembly

Transform each document into an LLM-consumable text block:

```csharp
private ContextBlock BuildBlock(RetrievedDocument doc)
{
    var content = doc.Type switch
    {
        "section" => $"[Section: {doc.Title}] (Pages {FormatPages(doc.PrintedPages)})\n{doc.Content}",
        
        "definition" => $"[Definition: {doc.Title}] (Pages {FormatPages(doc.PrintedPages)})\n{doc.DefinitionText}",
        
        "table" => $"[Table: {doc.Title}] (Pages {FormatPages(doc.PrintedPages)})\n{doc.TableMarkdown}",
        
        "formula" => $"[Formula: {doc.Title}] (Pages {FormatPages(doc.PrintedPages)})\n" +
                     $"Expression: {doc.FormulaText}\n" +
                     $"Context: {doc.FormulaContext}\n" +
                     $"Variables:\n{string.Join("\n", doc.VariablesText.Select(v => $"  • {v}"))}",
        
        _ => $"[{doc.Type}: {doc.Title}]\n{doc.Content}"
    };

    return new ContextBlock { SubQueryId = doc.SubQueryId, Type = doc.Type, Title = doc.Title, Content = content, PrintedPages = doc.PrintedPages, SourceId = doc.Id };
}
```

### Token Budget Management

```csharp
const int MAX_CONTEXT_TOKENS = 60000; // Leave room for system prompt + answer
int tokenCount = 0;

// Priority: direct retrieval hits first, then expanded docs
var prioritized = blocks
    .OrderBy(b => b.IsExpanded ? 1 : 0)       // Direct hits first
    .ThenByDescending(b => b.RelevanceScore);  // Higher relevance first

var finalBlocks = new List<ContextBlock>();
foreach (var block in prioritized)
{
    var blockTokens = EstimateTokens(block.Content);
    if (tokenCount + blockTokens > MAX_CONTEXT_TOKENS) break;
    finalBlocks.Add(block);
    tokenCount += blockTokens;
}
```

### AG-UI Events Emitted

```json
{
  "activityType": "CONTEXT",
  "content": {
    "totalBlocks": 8,
    "tokenEstimate": 4200,
    "breakdown": { "sections": 3, "tables": 2, "definitions": 2, "formulas": 1 },
    "expansionTrace": [
      "SQ1: section sec::trauma-cover → expanded with tbl::trauma-events",
      "SQ2: definition term::cancer → no expansion needed",
      "SQ1: table tbl::trauma-events → expanded with parent sec::what-youre-covered-for"
    ]
  }
}
```

---

## 11. Module 6: Answer Synthesizer

### Purpose

Generate the final answer from the assembled context, **streaming** it token-by-token to the user via AG-UI `TextMessageContent` events.

### Interface

```csharp
public interface IAnswerSynthesizer
{
    Task<SynthesisResult> SynthesizeAsync(
        string originalQuestion,
        RewriteResult rewriteResult,
        DecompositionResult decomposition,
        AssembledContext context,
        ChatPromptTemplate systemPrompt,
        List<ChatHistoryMessage> history,
        IAgUiEventEmitter emitter);       // For streaming tokens
}

public class SynthesisResult
{
    public string FullAnswer { get; set; }
    public List<Citation> Citations { get; set; } = new();
    public double Confidence { get; set; }
    public List<string> EvidenceGaps { get; set; } = new();
    public double ProcessingTimeMs { get; set; }
}

public class Citation
{
    public string SourceId { get; set; }      // sectionId/tableId/termId
    public string Type { get; set; }           // "section", "definition", "table", "formula"
    public string Title { get; set; }
    public List<int> PrintedPages { get; set; }
}
```

### LLM Prompt Construction

```csharp
private List<ChatMessage> BuildPromptMessages(
    string originalQuestion,
    RewriteResult rewriteResult,
    AssembledContext context,
    ChatPromptTemplate systemPrompt,
    List<ChatHistoryMessage> history)
{
    var messages = new List<ChatMessage>();
    
    // 1. System prompt (pre-built per PDS)
    messages.Add(new SystemMessage(systemPrompt.SystemPrompt));
    
    // 2. Chat history (if follow-up question)
    foreach (var msg in history.TakeLast(10))  // Last 10 messages for context
    {
        messages.Add(msg.Role == "user" 
            ? new UserMessage(msg.Content) 
            : new AssistantMessage(msg.Content));
    }
    
    // 3. Current question with context
    var contextText = string.Join("\n\n---\n\n", context.Blocks.Select(b => b.Content));
    
    messages.Add(new UserMessage($@"
RETRIEVED CONTEXT:
{contextText}

---

QUESTION (original): {originalQuestion}
QUESTION (rewritten for PDS): {rewriteResult.RewrittenQuery}

Please answer the question based ONLY on the retrieved context above.
For each claim, cite the page number in brackets [p##].
If tables are relevant, present the relevant rows.
If formulas are relevant, show the formula and explain each variable.
If information is not found, state that explicitly.
"));
    
    return messages;
}
```

### Streaming Implementation

```csharp
public async Task<SynthesisResult> SynthesizeAsync(...)
{
    var messageId = $"msg-{Guid.NewGuid().ToString()[..8]}";
    await emitter.EmitTextMessageStartAsync(messageId);
    
    var fullAnswer = new StringBuilder();
    
    // Stream from Azure OpenAI
    await foreach (var update in _openAIClient.CompleteChatStreamingAsync(messages))
    {
        foreach (var part in update.ContentUpdate)
        {
            fullAnswer.Append(part.Text);
            await emitter.EmitTextMessageContentAsync(messageId, part.Text);
        }
    }
    
    await emitter.EmitTextMessageEndAsync(messageId);
    
    // Extract citations from the generated text
    var citations = ExtractCitations(fullAnswer.ToString(), context);
    
    // Detect evidence gaps (sections of the question not addressed)
    var gaps = DetectEvidenceGaps(originalQuestion, fullAnswer.ToString(), context);
    
    return new SynthesisResult
    {
        FullAnswer = fullAnswer.ToString(),
        Citations = citations,
        EvidenceGaps = gaps,
        Confidence = gaps.Count == 0 ? 0.9 : 0.6
    };
}
```

### Citation Extraction

```csharp
// Find [p##] references in the answer and link them to context blocks
private List<Citation> ExtractCitations(string answer, AssembledContext context)
{
    var pageRefPattern = new Regex(@"\[p(\d+(?:-\d+)?)\]");
    var citations = new List<Citation>();
    
    foreach (Match match in pageRefPattern.Matches(answer))
    {
        var pageStr = match.Groups[1].Value;
        var page = int.Parse(pageStr.Split('-')[0]);
        
        // Find the context block that contains this page
        var block = context.Blocks.FirstOrDefault(b => b.PrintedPages.Contains(page));
        if (block != null)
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
    
    return citations.DistinctBy(c => c.SourceId).ToList();
}
```

---

## 12. Module 7: Evidence Validator (ReAct Loop)

### Purpose

After synthesis, check whether the answer **completely addresses** the user's question. If gaps are detected, produce additional sub-queries for another retrieval-synthesis iteration.

### Interface

```csharp
public interface IEvidenceValidator
{
    Task<ValidationResult> ValidateAsync(
        string originalQuestion,
        SynthesisResult synthesisResult,
        DecompositionResult decomposition);
}

public class ValidationResult
{
    public bool IsComplete { get; set; }
    public List<string> AddressedAspects { get; set; } = new();
    public List<string> MissingAspects { get; set; } = new();
    public List<SubQuery> AdditionalQueries { get; set; } = new();
    public bool ShouldIterate { get; set; }
    public int Iteration { get; set; }
}
```

### Validation Logic (LLM-based)

```text
System: You are a quality checker for insurance policy answers. 
Compare the user's original question against the generated answer 
and determine if all aspects are addressed.

Input:
  Original question: "{originalQuestion}"
  Generated answer: "{synthesisResult.FullAnswer}"
  Sub-queries that were answered: {json(decomposition.SubQueries)}

Check:
1. Is every part of the original question addressed in the answer?
2. Are there any claims without page citations?
3. Did the answer say "information not found" for any aspect?
4. Are there contradictions in the answer?

Output JSON:
{
  "isComplete": true/false,
  "addressedAspects": ["coverage for melanoma", "benefit amount"],
  "missingAspects": ["waiting period waiver"],
  "suggestedAdditionalQueries": [
    { "question": "Waiting period waiver conditions for trauma cover", "artifactTypes": ["section", "definition"] }
  ]
}
```

### ReAct Decision

```csharp
var validationResult = await _validator.ValidateAsync(originalQuestion, synthesisResult, decomposition);

if (!validationResult.IsComplete && iteration < MAX_ITERATIONS)
{
    validationResult.ShouldIterate = true;
    validationResult.Iteration = iteration + 1;
}
else
{
    validationResult.ShouldIterate = false;
}
```

### Iteration Limits

```
MAX_ITERATIONS = 3 (including the initial run)
```

So the maximum is:
1. Initial: Rewrite → Decompose → Retrieve → Synthesize → Validate (gaps found)
2. Iteration 2: Retrieve(additional) → Synthesize(supplemental) → Validate (gaps found)
3. Iteration 3: Retrieve → Synthesize → **STOP** (even if gaps remain)

### AG-UI Events Emitted

```json
// Complete validation
{ "activityType": "VALIDATE", "content": { "isComplete": true, "addressedAspects": ["coverage", "benefit amount", "definitions"], "gaps": [] }}

// Incomplete validation (triggers iteration)
{ "activityType": "VALIDATE", "content": { "isComplete": false, "addressedAspects": ["coverage"], "gaps": ["waiver conditions not addressed"], "iteration": 2 }}
```

---

## 13. ReAct Agent Controller

### Purpose

Orchestrates the 7 modules in a **Reason-Act-Observe** loop using Microsoft Agent Framework.

### Implementation Approach

The ReAct controller can be implemented in two ways:

#### Option A: Tool-based Agent (Microsoft Agent Framework)

Register each module as a tool/function that the LLM decides when to call:

```csharp
var agent = new AgentBuilder()
    .WithName("PDSChatAgent")
    .WithInstructions(REACT_INSTRUCTIONS)
    .AddTool("extract_spans", _spanExtractor)
    .AddTool("rewrite_query", _queryRewriter)
    .AddTool("decompose_query", _queryDecomposer)
    .AddTool("retrieve_documents", _retrievalExecutor)
    .AddTool("assemble_context", _contextAssembler)
    .AddTool("synthesize_answer", _answerSynthesizer)
    .AddTool("validate_evidence", _evidenceValidator)
    .Build();
```

#### Option B: Deterministic Pipeline with ReAct Loop (Recommended)

Since the pipeline order is well-defined (extract → rewrite → decompose → retrieve → assemble → synthesize → validate), use **deterministic sequencing** with the ReAct loop ONLY at the validate step.

```csharp
// backend/Chat/Services/PdsChatAgent.cs

public class PdsChatAgent
{
    private readonly ICandidateSpanExtractor _spanExtractor;
    private readonly IQueryRewriter _queryRewriter;
    private readonly IQueryDecomposer _queryDecomposer;
    private readonly IRetrievalExecutor _retrievalExecutor;
    private readonly IContextAssembler _contextAssembler;
    private readonly IAnswerSynthesizer _answerSynthesizer;
    private readonly IEvidenceValidator _evidenceValidator;

    public async Task RunAsync(
        string userMessage,
        List<ChatHistoryMessage> history,
        GroundingContext groundingContext,
        IAgUiEventEmitter emitter)
    {
        var threadId = $"thread-{Guid.NewGuid():N}";
        var runId = $"run-{Guid.NewGuid():N}";
        
        await emitter.EmitRunStartedAsync(threadId, runId);
        
        try
        {
            // === STEP 1: Extract candidate spans ===
            await emitter.EmitStepStartedAsync("span_extraction");
            var spans = await _spanExtractor.ExtractAsync(userMessage);
            await emitter.EmitActivitySnapshotAsync("act-spans", "SPANS", new { spans = spans.Spans.Select(s => s.Text) });
            await emitter.EmitStepFinishedAsync("span_extraction");
            
            // === STEP 2: Rewrite query ===
            await emitter.EmitStepStartedAsync("query_rewrite");
            var rewriteResult = await _queryRewriter.RewriteAsync(spans, groundingContext.VocabMicro, groundingContext.DocId);
            await emitter.EmitActivitySnapshotAsync("act-rewrite", "REWRITE", BuildRewriteActivity(rewriteResult));
            await emitter.EmitStepFinishedAsync("query_rewrite");
            
            // === STEP 3: Decompose query ===
            await emitter.EmitStepStartedAsync("query_decompose");
            var decomposition = await _queryDecomposer.DecomposeAsync(rewriteResult);
            await emitter.EmitActivitySnapshotAsync("act-decompose", "DECOMPOSE", BuildDecomposeActivity(decomposition));
            await emitter.EmitStepFinishedAsync("query_decompose");
            
            // === ReAct LOOP ===
            int iteration = 0;
            const int MAX_ITERATIONS = 3;
            AssembledContext cumulativeContext = null;
            
            while (iteration < MAX_ITERATIONS)
            {
                iteration++;
                var stepSuffix = iteration > 1 ? $"_iteration_{iteration}" : "";
                
                // === STEP 4: Retrieve documents ===
                await emitter.EmitStepStartedAsync($"retrieval{stepSuffix}");
                var retrievalResult = await _retrievalExecutor.ExecuteAsync(decomposition, groundingContext.DocId);
                await emitter.EmitActivitySnapshotAsync($"act-retrieve-{iteration}", "RETRIEVE", BuildRetrievalActivity(retrievalResult));
                await emitter.EmitStepFinishedAsync($"retrieval{stepSuffix}");
                
                // === STEP 5: Assemble context ===
                await emitter.EmitStepStartedAsync($"context_assembly{stepSuffix}");
                var context = await _contextAssembler.AssembleAsync(retrievalResult, groundingContext.DependencyGraph, groundingContext.DocId);
                cumulativeContext = MergeContexts(cumulativeContext, context); // Accumulate across iterations
                await emitter.EmitActivitySnapshotAsync($"act-context-{iteration}", "CONTEXT", BuildContextActivity(cumulativeContext));
                await emitter.EmitStepFinishedAsync($"context_assembly{stepSuffix}");
                
                // === STEP 6: Synthesize answer ===
                await emitter.EmitStepStartedAsync($"synthesis{stepSuffix}");
                var synthesisResult = await _answerSynthesizer.SynthesizeAsync(
                    userMessage, rewriteResult, decomposition, cumulativeContext,
                    groundingContext.ChatPrompt, history, emitter);
                await emitter.EmitStepFinishedAsync($"synthesis{stepSuffix}");
                
                // === STEP 7: Validate evidence ===
                await emitter.EmitStepStartedAsync($"validation{stepSuffix}");
                var validation = await _evidenceValidator.ValidateAsync(userMessage, synthesisResult, decomposition);
                await emitter.EmitActivitySnapshotAsync($"act-validate-{iteration}", "VALIDATE", BuildValidationActivity(validation));
                await emitter.EmitStepFinishedAsync($"validation{stepSuffix}");
                
                if (!validation.ShouldIterate || iteration >= MAX_ITERATIONS)
                    break;
                
                // Prepare next iteration: use additional queries from validator
                decomposition = new DecompositionResult { SubQueries = validation.AdditionalQueries };
            }
            
            await emitter.EmitRunFinishedAsync(threadId, runId);
        }
        catch (Exception ex)
        {
            await emitter.EmitRunErrorAsync(ex.Message);
        }
    }
}
```

**Recommendation:** Use **Option B** (deterministic pipeline with ReAct at validation). The pipeline order is well-defined and doesn't benefit from LLM-driven tool selection. The ReAct loop only kicks in when evidence is insufficient.

---

## 14. Grounding Context Loading

### Purpose

When a chat session starts, load all per-PDS grounding artefacts into memory.

### Interface

```csharp
public interface IGroundingContextLoader
{
    Task<GroundingContext> LoadAsync(string docId);
}

public class GroundingContext
{
    public string DocId { get; set; }
    public StructuralGrounding Structural { get; set; }
    public VocabularyMicro VocabMicro { get; set; }          // Compact version for LLM context
    public SectionDependencyGraph DependencyGraph { get; set; }
    public ChatPromptTemplate ChatPrompt { get; set; }
}
```

### Implementation

```csharp
public async Task<GroundingContext> LoadAsync(string docId)
{
    // Parallel load from Cosmos DB
    var structuralTask = _groundingStorage.GetGroundingAsync(docId, "structural");
    var vocabMicroTask = _groundingStorage.GetGroundingAsync(docId, "vocabulary_micro");
    var depGraphTask = _groundingStorage.GetGroundingAsync(docId, "dependency_graph");
    var chatPromptTask = _groundingStorage.GetGroundingAsync(docId, "chat_prompt");
    
    await Task.WhenAll(structuralTask, vocabMicroTask, depGraphTask, chatPromptTask);
    
    return new GroundingContext
    {
        DocId = docId,
        Structural = Deserialize<StructuralGrounding>(structuralTask.Result.Data),
        VocabMicro = Deserialize<VocabularyMicro>(vocabMicroTask.Result.Data),
        DependencyGraph = Deserialize<SectionDependencyGraph>(depGraphTask.Result.Data),
        ChatPrompt = Deserialize<ChatPromptTemplate>(chatPromptTask.Result.Data)
    };
}
```

### Caching

- Cache `GroundingContext` in an in-memory `ConcurrentDictionary<string, GroundingContext>` keyed by `docId`
- TTL: 30 minutes (grounding doesn't change unless re-indexed)
- Invalidate on re-index

---

## 15. Complete Data Flow Trace (Worked Example)

### User Query

> "If I suffer paraplegia, how long will benefits be paid and is there any waiting period waiver?"

### Step 1: Span Extraction

```json
{ "spans": ["paraplegia", "benefits", "paid", "how long", "waiting period", "waiver"] }
```

### Step 2: Query Rewrite

| Span | Resolution | Tier | Record Type | Mapped IDs |
|------|-----------|------|------------|------------|
| paraplegia | paraplegia | Tier 1 (synonym) | table_row_entity | tbl::specific-injuries-payment-periods, sec::specific-injuries-benefit |
| waiting period | waiting_period | Tier 1 (canonical) | canonical_concept | term::waiting-period, sec::important-definitions |
| waiver | waiting_period_waiver | Tier 2 (AI Search) | canonical_concept | sec::waiting-period-waiver |
| benefits, paid, how long | _(contextual, not resolved as entities)_ | — | — | — |

**Rewritten Query:** "Paraplegia: specific injuries payment period and waiting period waiver rules"

**Intents:** `["benefit_schedule", "eligibility"]`

**NeedsDecomposition:** `true` (multiple concepts, multiple intents)

### Step 3: Query Decomposition

```json
{
  "subQueries": [
    {
      "subQueryId": "SQ1",
      "intent": "benefit_schedule",
      "question": "Specific injuries payment period for paraplegia",
      "targets": [
        { "type": "table", "id": "tbl::specific-injuries-payment-periods", "rowHints": ["Paraplegia"] },
        { "type": "section", "id": "sec::specific-injuries-benefit" }
      ],
      "artifactTypes": ["table", "section"]
    },
    {
      "subQueryId": "SQ2",
      "intent": "eligibility",
      "question": "Waiting Period definition and waiver conditions for serious injuries",
      "targets": [
        { "type": "definition", "id": "term::waiting-period" },
        { "type": "section", "id": "sec::waiting-period-waiver" }
      ],
      "artifactTypes": ["definition", "section"]
    }
  ]
}
```

### Step 4: Retrieval

**SQ1 Results:**
| # | Type | Title | Score | Pages |
|---|------|-------|-------|-------|
| 1 | table | Specific Injuries Payment Periods | 0.94 | p15 |
| 2 | section | Specific Injuries Benefit | 0.91 | p14-15 |

**SQ2 Results:**
| # | Type | Title | Score | Pages |
|---|------|-------|-------|-------|
| 1 | definition | Waiting Period | 0.96 | p42 |
| 2 | section | When we won't pay | 0.78 | p17 |

### Step 5: Context Assembly

**Expansion:**
- SQ1: section sec::specific-injuries-benefit → expanded with parent sec::benefits (p12)
- SQ1: table → no additional expansion needed
- SQ2: definition term::waiting-period → expanded with sec::important-definitions (p41-42)

**Assembled Blocks:**
1. `[Table: Specific Injuries Payment Periods] (p15)` — markdown table with Paraplegia row highlighted
2. `[Section: Specific Injuries Benefit] (p14-15)` — narrative about the benefit
3. `[Definition: Waiting Period] (p42)` — full definition text
4. `[Section: When we won't pay] (p17)` — waiver conditions
5. `[Section: Benefits] (p12)` — expanded parent for overall context

**Token estimate:** ~3,800 tokens

### Step 6: Synthesis (Streamed)

> If you suffer paraplegia, benefits would be paid according to the Specific Injuries Payment Periods table [p15]. Paraplegia is classified as a specific injury with a payment period of **60 months** (5 years), during which your Monthly Benefit would be paid.
>
> Regarding the Waiting Period: the policy defines it as "the period shown in the Policy Schedule during which no benefits are payable" [p42]. However, under the Specific Injuries Benefit, the standard waiting period **does not apply** — benefits commence from the date the specific injury is diagnosed by a qualified medical practitioner [p14].
>
> Note that general exclusions under "When we won't pay" [p17] may still apply...

### Step 7: Validation

```json
{
  "isComplete": true,
  "addressedAspects": ["payment period for paraplegia", "waiting period definition", "waiver conditions"],
  "gaps": [],
  "shouldIterate": false
}
```

---

## 16. Module Interface Summary

| Module | Interface | Input | Output | Calls |
|--------|-----------|-------|--------|-------|
| Span Extractor | `ICandidateSpanExtractor` | `string userQuery` | `SpanExtractionResult` | LLM (fast model) |
| Query Rewriter | `IQueryRewriter` | `SpanExtractionResult` + `VocabularyMicro` + `docId` | `RewriteResult` | Local match + AI Search + Embedding + LLM |
| Query Decomposer | `IQueryDecomposer` | `RewriteResult` | `DecompositionResult` | LLM |
| Retrieval Executor | `IRetrievalExecutor` | `DecompositionResult` + `docId` | `RetrievalResult` | AI Search (hybrid+semantic) |
| Context Assembler | `IContextAssembler` | `RetrievalResult` + `SectionDependencyGraph` + `docId` | `AssembledContext` | AI Search (point lookups for expansion) |
| Answer Synthesizer | `IAnswerSynthesizer` | all above + `ChatPromptTemplate` + history + `IAgUiEventEmitter` | `SynthesisResult` | LLM (streaming) |
| Evidence Validator | `IEvidenceValidator` | `string question` + `SynthesisResult` + `DecompositionResult` | `ValidationResult` | LLM |
| ReAct Controller | `PdsChatAgent` | `string message` + history + `GroundingContext` + `IAgUiEventEmitter` | — (streamed) | Orchestrates all above |
| Grounding Loader | `IGroundingContextLoader` | `string docId` | `GroundingContext` | Cosmos DB |

---

## 17. Error Handling & Edge Cases

### Per-Module Error Handling

| Module | Error Scenario | Handling |
|--------|---------------|---------|
| Span Extraction | LLM call fails | Fallback: split query by whitespace, use all words as spans |
| Query Rewriter | AI Search unavailable | Fallback: use VocabMicro exact match only, set confidence low |
| Query Rewriter | No entities resolved | Set `NeedsDecomposition = false`, pass raw query as-is to decomposer |
| Query Decomposer | LLM call fails | Fallback: single sub-query with no specific targets |
| Retrieval Executor | AI Search returns 0 results | Log warning, return empty result set, let synthesizer say "not found" |
| Context Assembler | Dependency graph missing | Skip expansion, use only directly retrieved docs |
| Answer Synthesizer | LLM streaming fails mid-stream | Emit `TextMessageEnd` with partial content + `RunError` |
| Evidence Validator | LLM call fails | Default to `isComplete = true` (don't iterate) |

### Edge Cases

| Case | Handling |
|------|---------|
| User asks question unrelated to PDS | Synthesizer instructed to say "This question is not addressed in the PDS" |
| User asks very broad question ("tell me everything") | Decomposer produces max 5 sub-queries covering key sections |
| PDS not indexed (no AI Search docs) | Return error before pipeline starts: "Please index this document first" |
| Chat history very long (>20 messages) | Truncate to last 10 messages for context window |
| Concurrent chat sessions on same doc | GroundingContext is read-only and cached — safe for concurrency |

---

## 18. Chat History & Follow-Up Questions

### History Management

- Frontend maintains a `messages[]` array in component state
- On each new user message, send the full history (last 10 messages) to the backend
- The backend includes history in the LLM prompt for follow-up continuity

### Follow-Up Question Handling

When the user asks a follow-up (e.g., "What about for stroke?"):

1. **Span Extraction** detects "stroke" but also sees the implicit reference to the previous context
2. **Query Rewriter** includes conversation context to resolve pronouns/ellipsis:

```text
System: Given this conversation history and the current question, 
extract and resolve entities. The current question may reference 
entities from earlier messages.

History:
  User: "If I suffer paraplegia, how long will benefits be paid?"
  Agent: "Paraplegia has a payment period of 60 months under the Specific Injuries table..."
  User: "What about for stroke?"

Resolve: "stroke" is being asked in the same context as the previous paraplegia question 
→ resolve as: stroke, definition_term, specific injuries payment period
```

### Session Storage

Chat history is stored **client-side only** (in React state). No server-side session storage needed since:
- History is sent with each request
- The GroundingContext is stateless and cached
- No need for persistent chat storage (can be added later if needed)

---

## 19. Configuration & Tuning Parameters

### Configurable via `local.settings.json`

```json
{
  "Chat_MaxIterations": "3",
  "Chat_MaxContextTokens": "60000",
  "Chat_EmbeddingThreshold": "0.75",
  "Chat_TopK_Section": "5",
  "Chat_TopK_Definition": "3",
  "Chat_TopK_Table": "3",
  "Chat_TopK_Formula": "2",
  "Chat_TopK_Toc": "2",
  "Chat_MaxExpansionSections": "10",
  "Chat_MaxExpansionTables": "5",
  "Chat_MaxExpansionFormulas": "3",
  "Chat_MaxExpansionDefinitions": "8",
  "Chat_MaxHistoryMessages": "10",
  "Chat_GroundingCacheTtlMinutes": "30",
  "Chat_SpanExtractionModel": "gpt-4o-mini",
  "Chat_SynthesisModel": "gpt-4.1"
}
```

---

## 20. New Files & Integration Points

### New Backend Files

| File / Folder | Purpose |
|--------------|---------|
| `backend/Chat/` | New top-level folder for chat feature |
| `backend/Chat/Functions/ChatFunctions.cs` | Azure Function: `POST /api/chat/{docId}` + SSE streaming |
| `backend/Chat/Services/PdsChatAgent.cs` | ReAct controller (orchestrates all modules) |
| `backend/Chat/Services/SseEventEmitter.cs` | `IAgUiEventEmitter` implementation |
| `backend/Chat/Services/CandidateSpanExtractor.cs` | Module 1 |
| `backend/Chat/Services/QueryRewriter.cs` | Module 2 |
| `backend/Chat/Services/QueryDecomposer.cs` | Module 3 |
| `backend/Chat/Services/RetrievalExecutor.cs` | Module 4 |
| `backend/Chat/Services/ContextAssembler.cs` | Module 5 |
| `backend/Chat/Services/AnswerSynthesizer.cs` | Module 6 |
| `backend/Chat/Services/EvidenceValidator.cs` | Module 7 |
| `backend/Chat/Services/GroundingContextLoader.cs` | Loads grounding artefacts from Cosmos |
| `backend/Chat/Services/IAgUiEventEmitter.cs` | Interface definition |
| `backend/Chat/Services/IChatServices.cs` | All 7 module interfaces |
| `backend/Chat/Models/ChatModels.cs` | All DTOs: ChatRequest, RewriteResult, SubQuery, etc. |

### New Frontend Files

| File | Purpose |
|------|---------|
| `frontend/src/features/chat/` | New feature folder |
| `frontend/src/features/chat/components/ChatPanel.tsx` | Main chat container |
| `frontend/src/features/chat/components/ChatMessage.tsx` | Message rendering with markdown + citations |
| `frontend/src/features/chat/components/ThinkingPanel.tsx` | AG-UI activity rendering |
| `frontend/src/features/chat/components/ChatInput.tsx` | Text input + send |
| `frontend/src/features/chat/components/CitationLink.tsx` | Clickable page reference |
| `frontend/src/features/chat/hooks/useAgUiStream.ts` | SSE consumer hook |
| `frontend/src/features/chat/types.ts` | Chat + AG-UI TypeScript types |
| `frontend/src/features/chat/chat.css` | Chat panel styles |

### Modified Files

| File | Change |
|------|--------|
| `backend/Program.cs` | Add DI for chat services |
| `frontend/src/App.tsx` | No route changes needed (chat is in DocumentViewer) |
| `frontend/src/pages/DocumentViewer.tsx` | Add Chat toggle button, import and render `ChatPanel` |
| `frontend/src/pages/DocumentViewer.css` | Add layout styles for side-by-side view |

### NuGet Packages Needed

| Package | Purpose |
|---------|---------|
| `Azure.Search.Documents` | AI Search client for retrieval |
| `Azure.AI.OpenAI` | Streaming chat completions |
| `Microsoft.Agents.AI` (optional) | If using Agent Framework tool-based approach |

### NPM Packages Needed

| Package | Purpose |
|---------|---------|
| `react-markdown` | Render markdown in chat messages |
| `remark-gfm` | GFM tables in markdown |

---

## 21. Implementation Checklist

### Phase A: Backend Infrastructure
- [ ] Create `backend/Chat/` folder structure
- [ ] Implement `IAgUiEventEmitter` / `SseEventEmitter`
- [ ] Implement `IGroundingContextLoader` with caching
- [ ] Add `ChatFunctions.cs` with SSE endpoint
- [ ] Add DI registrations to `Program.cs`
- [ ] Ensure `Azure.Search.Documents` NuGet is installed

### Phase B: Query Understanding Modules
- [ ] Implement `ICandidateSpanExtractor`
- [ ] Implement `IQueryRewriter` (3-tier resolution)
- [ ] Implement `IQueryDecomposer`
- [ ] Unit test each module with sample PDS queries

### Phase C: Retrieval & Context
- [ ] Implement `IRetrievalExecutor` (AI Search hybrid queries)
- [ ] Implement `IContextAssembler` (dependency graph expansion + token budget)
- [ ] Integration test: decomposed query → AI Search → assembled context

### Phase D: Synthesis & Validation
- [ ] Implement `IAnswerSynthesizer` with streaming
- [ ] Implement `IEvidenceValidator`
- [ ] Implement `PdsChatAgent` (ReAct controller)
- [ ] End-to-end test: full pipeline with AG-UI events

### Phase E: Frontend
- [ ] Create `useAgUiStream` hook (SSE consumer)
- [ ] Create `ChatPanel`, `ChatMessage`, `ChatInput`, `ThinkingPanel` components
- [ ] Create `CitationLink` (scrolls to section in DocumentViewer)
- [ ] Add Chat toggle to `DocumentViewer.tsx`
- [ ] Style side-by-side layout
- [ ] Install `react-markdown` + `remark-gfm`

### Phase F: Integration Testing
- [ ] Test with AIA Life Insurance PDS (existing test doc)
- [ ] Test edge cases: broad questions, unrelated questions, follow-ups
- [ ] Test ReAct loop triggers (multi-aspect questions with gaps)
- [ ] Test with un-indexed document (should show "index first" error)
- [ ] Verify AG-UI events render correctly in ThinkingPanel
- [ ] Performance test: end-to-end latency target < 8 seconds for typical query
