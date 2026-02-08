# Indexing Pipeline Design — PDS JSON → Grounding → AI Search

> **Scope:** End-to-end design for when a user clicks **"Index"** on the frontend. Covers all artefact generation, ETL, AI Search index creation, and the UI integration.

---

## Table of Contents

1. [Overview & Artefact Inventory](#1-overview--artefact-inventory)
2. [What Happens When the User Clicks "Index"](#2-what-happens-when-the-user-clicks-index)
3. [Frontend — Index Button & UI](#3-frontend--index-button--ui)
4. [Backend — Orchestration Endpoint](#4-backend--orchestration-endpoint)
5. [Step 1: Generate Structural Grounding](#5-step-1-generate-structural-grounding)
6. [Step 2: Generate Vocabulary Grounding](#6-step-2-generate-vocabulary-grounding)
7. [Step 3: Generate Vocabulary Micro (LLM Context)](#7-step-3-generate-vocabulary-micro-llm-context)
8. [Step 4: Generate Section Dependency Graph](#8-step-4-generate-section-dependency-graph)
9. [Step 5: Knowledge ETL → AI Search `policy-knowledge` Index](#9-step-5-knowledge-etl--ai-search-policy-knowledge-index)
10. [Step 6: Vocabulary ETL → AI Search `policy-vocab` Index](#10-step-6-vocabulary-etl--ai-search-policy-vocab-index)
11. [Step 7: Generate Embedding Anchor Vectors](#11-step-7-generate-embedding-anchor-vectors)
12. [Step 8: Generate Chat System Prompt Template](#12-step-8-generate-chat-system-prompt-template)
13. [AI Search Index Schemas](#13-ai-search-index-schemas)
14. [Storage Layout](#14-storage-layout)
15. [Error Handling & Idempotency](#15-error-handling--idempotency)
16. [Status Tracking & Progress Events](#16-status-tracking--progress-events)
17. [Existing Code Integration Points](#17-existing-code-integration-points)
18. [Implementation Checklist](#18-implementation-checklist)

---

## 1. Overview & Artefact Inventory

When the user clicks "Index" on a document, the system must generate **8 artefacts** from a single PDS JSON file. Here is the complete inventory:

| # | Artefact | Per-PDS? | Storage | Purpose |
|---|---------|----------|---------|---------|
| 1 | **Structural Grounding** | Yes | Cosmos DB (`DocumentGrounding` container) | Section hierarchy, TOC skeleton, routing signals, page maps |
| 2 | **Vocabulary Grounding** | Yes | Cosmos DB (`DocumentGrounding` container) | Canonical terms, synonyms, embedding anchors, intent hints |
| 3 | **Vocabulary Micro** | Yes | Cosmos DB (`DocumentGrounding` container) | Compact version of vocab grounding for fitting in LLM context window (~4K tokens) |
| 4 | **Section Dependency Graph** | Yes | Cosmos DB (`DocumentGrounding` container) | Cross-artefact links: section→tables, section→formulas, section→definitions |
| 5 | **Knowledge Index Documents** | Yes | Azure AI Search (`policy-knowledge-v1` index) | One document per section/definition/table/formula/toc for retrieval |
| 6 | **Vocabulary Index Documents** | Yes | Azure AI Search (`policy-vocab-v1` index) | Atomic vocab records for query rewrite resolution |
| 7 | **Embedding Anchor Vectors** | Yes | Part of Vocab Index (embedded in records) | Pre-computed vectors for semantic fallback matching of unknown terms |
| 8 | **Chat System Prompt** | Yes | Cosmos DB (`DocumentGrounding` container) | Pre-built system prompt with PDS-specific metadata, benefit names, section outline |

### What Was Already Being Generated (existing code)

The existing `IndexDocument` function in `Indexing/Functions/IndexingFunctions.cs` generates:
- Structural Grounding (via `IStructuralGroundingGenerator`)
- Vocabulary Grounding (via `IVocabularyGroundingGenerator`)
- Stores both in Cosmos DB via `IGroundingStorageService`

### What Is NEW and Needs to Be Added

| New Artefact | New Service Interface | Description |
|---|---|---|
| Vocabulary Micro | `IVocabularyMicroGenerator` | Produces a compact version of vocabulary grounding |
| Section Dependency Graph | `ISectionDependencyGraphGenerator` | Analyses cross-references between sections, tables, formulas, definitions |
| Knowledge Index | `IKnowledgeIndexService` | ETL: PDS JSON → search documents → AI Search upload |
| Vocabulary Index | `IVocabIndexService` | ETL: Vocabulary grounding → atomic vocab records → AI Search upload |
| Embedding Anchor Vectors | Part of `IVocabIndexService` | Embeds anchor texts and stores vectors in vocab index docs |
| Chat System Prompt | `IChatPromptGenerator` | Generates a per-PDS system prompt for the chat agent |

---

## 2. What Happens When the User Clicks "Index"

```
User clicks "Index" button on DocumentViewer page
        │
        ▼
Frontend calls POST /api/index/{docId}/full
        │
        ▼
Backend IndexingOrchestrator receives request
        │
        ├── Phase 1: Grounding Generation (parallel)
        │   ├── Generate Structural Grounding ──► Save to Cosmos
        │   ├── Generate Vocabulary Grounding ──► Save to Cosmos
        │   └── Generate Section Dependency Graph ──► Save to Cosmos
        │
        ├── Phase 2: Derived Artefacts (depends on Phase 1)
        │   ├── Generate Vocabulary Micro (from Vocab Grounding) ──► Save to Cosmos
        │   └── Generate Chat System Prompt (from Structural + Vocab) ──► Save to Cosmos
        │
        ├── Phase 3: AI Search ETL (depends on Phase 1)
        │   ├── Knowledge ETL (PDS JSON → search docs → embeddings → upload to policy-knowledge-v1)
        │   └── Vocabulary ETL (Vocab Grounding → atomic vocab docs → embeddings → upload to policy-vocab-v1)
        │
        └── Phase 4: Update Status
            └── Update DocumentMetadata.groundingStatus = "indexed"
            └── Update DocumentMetadata.indexedDate = now
```

### Phase Dependencies

```
Phase 1: Structural, Vocabulary, DependencyGraph ──► can run in PARALLEL
Phase 2: VocabMicro(needs Vocab), ChatPrompt(needs Structural+Vocab) ──► SEQUENTIAL after Phase 1
Phase 3: KnowledgeETL(needs DependencyGraph), VocabETL(needs Vocab) ──► PARALLEL after Phase 1
Phase 4: Status update ──► after ALL above
```

---

## 3. Frontend — Index Button & UI

### 3.1 Where the Button Goes

The "Index" button already exists as `<IndexButton>` in `frontend/src/features/indexing/components/IndexButton.tsx`. Currently it triggers grounding generation only.

**Changes needed:**

1. **Add a "Full Index" button** alongside the existing index button on the `DocumentViewer` page
2. This button should call `POST /api/index/{docId}/full` (new endpoint)
3. Show a **multi-step progress panel** with status for each phase

### 3.2 UI Component Specification

**Location:** Add to `DocumentViewer.tsx` in the document header toolbar area (next to existing Index button).

```tsx
// New component: FullIndexButton
// frontend/src/features/indexing/components/FullIndexButton.tsx

interface FullIndexProgress {
  phase: 'grounding' | 'derived' | 'ai_search' | 'complete' | 'failed';
  steps: {
    structuralGrounding: StepStatus;
    vocabularyGrounding: StepStatus;
    dependencyGraph: StepStatus;
    vocabularyMicro: StepStatus;
    chatPrompt: StepStatus;
    knowledgeIndex: StepStatus;    // NEW
    vocabIndex: StepStatus;        // NEW
  };
  currentStep: string;
  overallProgress: number;  // 0-100
  error?: string;
}

type StepStatus = 'pending' | 'running' | 'completed' | 'failed' | 'skipped';
```

**UI rendering:**

```
┌─ Full Index ────────────────────────────────────────────┐
│                                                          │
│  ✅ Structural Grounding                        [1.2s]   │
│  ✅ Vocabulary Grounding                        [3.4s]   │
│  ✅ Section Dependency Graph                    [0.8s]   │
│  ✅ Vocabulary Micro                            [0.2s]   │
│  ✅ Chat System Prompt                          [0.1s]   │
│  ⏳ Knowledge Index (uploading 47/127 docs)     [...]    │
│  ⬜ Vocabulary Index                                     │
│                                                          │
│  Overall: ████████████░░░░░░░░ 62%                       │
│                                                          │
│  [Cancel]                                                │
└──────────────────────────────────────────────────────────┘
```

### 3.3 Frontend API Changes

Add to `frontend/src/services/indexingApi.ts`:

```typescript
// Full index (grounding + AI Search ETL)
async fullIndexDocument(docId: string): Promise<{ message: string; docId: string; status: string }> {
  const response = await axios.post(`${API_BASE_URL}/index/${docId}/full`);
  return response.data;
},

// Get full indexing status (includes AI Search progress)
async getFullIndexingStatus(docId: string): Promise<FullIndexingStatus> {
  const response = await axios.get(`${API_BASE_URL}/index/${docId}/full-status`);
  return response.data;
},
```

### 3.4 Polling Strategy

- Poll `GET /api/index/{docId}/full-status` every **2 seconds** while indexing is in progress
- Stop polling when `status === 'indexed'` or `status === 'failed'`
- Use `@tanstack/react-query` with `refetchInterval` (consistent with existing patterns in the codebase)

---

## 4. Backend — Orchestration Endpoint

### 4.1 New Azure Function: `FullIndexDocument`

**File:** `backend/Indexing/Functions/IndexingFunctions.cs` (add to existing class)

```csharp
[Function("FullIndexDocument")]
public async Task<HttpResponseData> FullIndexDocument(
    [HttpTrigger(AuthorizationLevel.Function, "post", Route = "index/{docId}/full")]
    HttpRequestData req, string docId)
```

### 4.2 Orchestration Logic (Pseudo-code)

```csharp
// Phase 1: Grounding (parallel)
var structuralTask = _structuralGenerator.GenerateAsync(docId);
var vocabularyTask = _vocabularyGenerator.GenerateAsync(docId);
var dependencyTask = _dependencyGraphGenerator.GenerateAsync(docId);
await Task.WhenAll(structuralTask, vocabularyTask, dependencyTask);

// Save Phase 1 results to Cosmos
await SaveGrounding(docId, "structural", structuralTask.Result);
await SaveGrounding(docId, "vocabulary", vocabularyTask.Result);
await SaveGrounding(docId, "dependency_graph", dependencyTask.Result);

// Phase 2: Derived artefacts
var vocabMicro = _vocabMicroGenerator.Generate(vocabularyTask.Result);
var chatPrompt = _chatPromptGenerator.Generate(structuralTask.Result, vocabularyTask.Result, metadata);
await SaveGrounding(docId, "vocabulary_micro", vocabMicro);
await SaveGrounding(docId, "chat_prompt", chatPrompt);

// Phase 3: AI Search ETL (parallel)
var knowledgeTask = _knowledgeIndexService.IndexAsync(docId, dependencyTask.Result);
var vocabIndexTask = _vocabIndexService.IndexAsync(docId, vocabularyTask.Result);
await Task.WhenAll(knowledgeTask, vocabIndexTask);

// Phase 4: Update status
await UpdateMetadataStatus(docId, "indexed");
```

### 4.3 New Service Interfaces

Add to `backend/Indexing/Services/IGroundingServices.cs`:

```csharp
public interface ISectionDependencyGraphGenerator
{
    Task<SectionDependencyGraph> GenerateAsync(string docId);
}

public interface IVocabularyMicroGenerator
{
    VocabularyMicro Generate(VocabularyGrounding fullVocab);
}

public interface IChatPromptGenerator
{
    ChatPromptTemplate Generate(
        StructuralGrounding structural,
        VocabularyGrounding vocabulary,
        DocumentMetadata metadata);
}

public interface IKnowledgeIndexService
{
    Task<KnowledgeIndexResult> IndexAsync(string docId, SectionDependencyGraph depGraph);
}

public interface IVocabIndexService
{
    Task<VocabIndexResult> IndexAsync(string docId, VocabularyGrounding vocabulary);
}

public interface IAISearchClient
{
    Task EnsureIndexExistsAsync(string indexName, object schema);
    Task<BatchUploadResult> UploadDocumentsAsync(string indexName, List<object> documents, int batchSize = 50);
    Task DeleteDocumentsByFilterAsync(string indexName, string filter);
}

public interface IEmbeddingService
{
    Task<float[]> GetEmbeddingAsync(string text);
    Task<List<float[]>> GetEmbeddingsBatchAsync(List<string> texts, int batchSize = 16);
}
```

### 4.4 DI Registration

Update `backend/Program.cs`:

```csharp
// Existing
services.AddSingleton<IStructuralGroundingGenerator, StructuralGroundingGenerator>();
services.AddSingleton<IVocabularyGroundingGenerator, VocabularyGroundingGenerator>();

// NEW
services.AddSingleton<ISectionDependencyGraphGenerator, SectionDependencyGraphGenerator>();
services.AddSingleton<IVocabularyMicroGenerator, VocabularyMicroGenerator>();
services.AddSingleton<IChatPromptGenerator, ChatPromptGenerator>();
services.AddSingleton<IKnowledgeIndexService, KnowledgeIndexService>();
services.AddSingleton<IVocabIndexService, VocabIndexService>();
services.AddSingleton<IAISearchClient, AISearchClient>();
services.AddSingleton<IEmbeddingService, AzureOpenAIEmbeddingService>();
```

---

## 5. Step 1: Generate Structural Grounding

**Existing:** `StructuralGroundingGenerator.cs` already implements this. It reads `DocumentContent` from Cosmos DB and builds:
- `SectionHierarchy` — flat list of `HierarchyNode` with parent/child relationships
- `NavigationMap` — intent-based and keyword-based routing
- `SectionIndex` — keyed section metadata
- `CrossReferences` — section-to-section reference links
- `TableSectionMap` — table-to-section mapping

**No changes needed** to existing generator. Output stored as `grounding::{docId}::structural` in Cosmos.

---

## 6. Step 2: Generate Vocabulary Grounding

**Existing:** `VocabularyGroundingGenerator.cs` already implements this using LLM enhancement. Produces:
- `BenefitNames` — list of benefit/option names
- `CanonicalTerms` — terms with `sectionIds` and `intentHint`
- `DefinitionTerms` — glossary terms with aliases
- `TableCatalog` — table metadata
- `TableEntityIndex` — row-level entities for routing
- `SynonymMap` — user phrase → canonical term mapping
- `EmbeddingAnchors` — anchor concepts for vector fallback
- `IntentHints` — intent category descriptions

**No changes needed** to existing generator. Output stored as `grounding::{docId}::vocabulary` in Cosmos.

---

## 7. Step 3: Generate Vocabulary Micro (LLM Context)

### Purpose

The full vocabulary grounding can be 50–100KB — too large to include in every LLM call. The "micro" version is a **compact projection** (~3–5KB) that fits in the LLM context window for query rewriting.

### Interface

```csharp
public interface IVocabularyMicroGenerator
{
    VocabularyMicro Generate(VocabularyGrounding fullVocab);
}
```

### What Gets Included (from full Vocabulary Grounding)

| Source | Micro Output | Limit |
|--------|-------------|-------|
| `BenefitNames` | All | No limit (typically 10-15 items) |
| `CanonicalTerms` | `canonicalTerm` + `sectionIds` only (drop `examples`) | All |
| `DefinitionTerms` | `term` + `aliases` only (drop `definition` text) | All |
| `TableCatalog` | `tableId` + `title` + `headers` | All |
| `TableEntityIndex` | Top entities only (unique `entityText` values) | Max 50 |
| `SynonymMap` | Top 2 synonyms per key | Max 60 entries |
| `EmbeddingAnchors` | `anchorId` + `anchorText` only | All |

### Implementation Logic

```csharp
public VocabularyMicro Generate(VocabularyGrounding fullVocab)
{
    return new VocabularyMicro
    {
        BenefitNames = fullVocab.BenefitNames,
        CanonicalTerms = fullVocab.CanonicalTerms
            .Select(t => new MicroCanonicalTerm { Term = t.Term, SectionIds = t.SectionIds })
            .ToList(),
        DefinitionTerms = fullVocab.DefinitionTerms
            .Select(t => new MicroDefinitionTerm { Term = t.Term, Aliases = t.Aliases })
            .ToList(),
        TableCatalog = fullVocab.TableCatalog
            .Select(t => new MicroTableCatalog { TableId = t.TableId, Title = t.Title, Headers = t.Headers })
            .ToList(),
        TopEntities = fullVocab.TableEntityIndex
            .Select(e => e.EntityText).Distinct().Take(50).ToList(),
        TopSynonyms = fullVocab.SynonymMap
            .Take(60).ToDictionary(kv => kv.Key, kv => kv.Value.Take(2).ToList()),
        EmbeddingAnchors = fullVocab.EmbeddingAnchors
            .Select(a => new MicroAnchor { Id = a.AnchorId, Text = a.AnchorText })
            .ToList()
    };
}
```

**Storage:** `grounding::{docId}::vocabulary_micro` in Cosmos.

---

## 8. Step 4: Generate Section Dependency Graph

### Purpose

Maps every section to its **related artefacts** (tables, formulas, definitions it references). Used at retrieval time for deterministic context expansion — when a section matches a query, the dependency graph tells us exactly which tables/formulas/definitions to also retrieve.

### Interface

```csharp
public interface ISectionDependencyGraphGenerator
{
    Task<SectionDependencyGraph> GenerateAsync(string docId);
}
```

### Data Model

```csharp
public class SectionDependencyGraph
{
    public string DocId { get; set; }
    public Dictionary<string, SectionDependencies> Sections { get; set; } = new();
    public Dictionary<string, List<string>> TableToSections { get; set; } = new();
    public Dictionary<string, List<string>> FormulaToSections { get; set; } = new();
    public Dictionary<string, List<string>> DefinitionToSections { get; set; } = new();
}

public class SectionDependencies
{
    public string SectionId { get; set; }
    public string Title { get; set; }
    public string ParentSectionId { get; set; }
    public List<string> ChildSectionIds { get; set; } = new();
    public List<string> LinkedTableIds { get; set; } = new();
    public List<string> LinkedFormulaIds { get; set; } = new();
    public List<string> LinkedTermIds { get; set; } = new();
    public List<string> CrossReferencedSectionIds { get; set; } = new();
}
```

### Generation Logic

1. **Tables → Sections**: For each `Table` in `DocumentContent`, map `table.SectionId → table.TableId`
2. **Formulas → Sections**: For each `Formula`, map `formula.SectionId → formula.FormulaId`
3. **Definitions → Sections**: For each `Section.References` where `reference_type == "definition-term"`, map the section to the `termId`
4. **Section cross-references**: For each `Section.References` where `reference_type == "section"`, map section-to-section links
5. **Build reverse maps**: `TableToSections`, `FormulaToSections`, `DefinitionToSections` — for when retrieval starts from a table/formula and needs to find the parent section context

### Example Output

```json
{
  "sections": {
    "sec::specific-injuries-benefit": {
      "sectionId": "sec::specific-injuries-benefit",
      "title": "Specific Injuries Benefit",
      "parentSectionId": "sec::benefits",
      "childSectionIds": [],
      "linkedTableIds": ["tbl::specific-injuries-payment-periods"],
      "linkedFormulaIds": [],
      "linkedTermIds": ["term::waiting-period", "term::benefit-period"],
      "crossReferencedSectionIds": ["sec::how-to-claim"]
    }
  },
  "tableToSections": {
    "tbl::specific-injuries-payment-periods": ["sec::specific-injuries-benefit"]
  }
}
```

**Storage:** `grounding::{docId}::dependency_graph` in Cosmos.

---

## 9. Step 5: Knowledge ETL → AI Search `policy-knowledge` Index

### Purpose

Transform the PDS JSON (`DocumentContent` from Cosmos DB) into **granular search documents** — one per section, definition, table, formula, and TOC entry — and upload to the `policy-knowledge-v1` AI Search index.

### Interface

```csharp
public interface IKnowledgeIndexService
{
    Task<KnowledgeIndexResult> IndexAsync(string docId, SectionDependencyGraph depGraph);
}

public class KnowledgeIndexResult
{
    public int TotalDocuments { get; set; }
    public int Uploaded { get; set; }
    public int Failed { get; set; }
    public Dictionary<string, int> CountsByType { get; set; } // section:47, definition:38, etc.
    public double ProcessingTimeMs { get; set; }
}
```

### Step-by-Step ETL Process

#### 9.1 Read Source Data

```csharp
var content = await _cosmosDbService.GetContentAsync(docId);
// content.Sections, content.Tables, content.Formulas, content.Definitions, content.Toc
```

#### 9.2 Build Lookup Maps

```csharp
var sectionById = content.Sections.ToDictionary(s => s.SectionId);
var tablesBySectionId = content.Tables.GroupBy(t => t.SectionId).ToDictionary(g => g.Key, g => g.ToList());
var formulasBySectionId = content.Formulas.GroupBy(f => f.SectionId).ToDictionary(g => g.Key, g => g.ToList());
```

#### 9.3 Transform Each Artefact Type

##### A) Section → Search Document

```
For each section in content.Sections:
  id             = section.SectionId
  docId          = content.DocId
  type           = "section"
  title          = section.Title
  sectionId      = section.SectionId
  parentSectionId = section.ParentSectionId
  sectionPath    = section.SectionPath
  level          = section.Level
  keywords       = section.Keywords
  canonicalTerms = section.CanonicalTerms
  guideHints     = section.GuideHints
  content        = section.Content ?? section.SectionText ?? ""
  pdfPages       = section.PdfPages
  printedPages   = section.PrintedPages
  pageRangeStart = section.PageRange.Start
  pageRangeEnd   = section.PageRange.End

  // Cross-reference fields from DependencyGraph
  linkedTableIds   = depGraph.Sections[sectionId].LinkedTableIds
  linkedFormulaIds = depGraph.Sections[sectionId].LinkedFormulaIds
  linkedTermIds    = depGraph.Sections[sectionId].LinkedTermIds

  // allText composition (ORDER MATTERS for BM25 weighting):
  allText = Join("\n",
    section.Title,
    section.SectionPath,
    Join(", ", section.Keywords),
    Join(", ", section.CanonicalTerms),
    Join("; ", section.GuideHints),
    section.Content ?? section.SectionText ?? ""
  )
```

##### B) Definition → Search Document

```
For each term in content.Definitions.Terms:
  id             = term.TermId (or "term::" + slugify(term.Term))
  docId          = content.DocId
  type           = "definition"
  title          = term.Term
  term           = term.Term
  termId         = id (same)
  aliases        = term.Aliases
  definitionText = term.Definition (or term.DefinitionText)
  sectionId      = content.Definitions.DefinitionsSectionId
  sectionPath    = sectionById[sectionId]?.SectionPath ?? "Definitions"

  allText = Join("\n",
    term.Term,
    Join(", ", term.Aliases),
    term.Definition
  )
```

##### C) Table → Search Document

```
For each table in content.Tables:
  id             = table.TableId
  docId          = content.DocId
  type           = "table"
  title          = table.Title ?? "Table"
  tableId        = table.TableId
  sectionId      = table.SectionId
  sectionPath    = sectionById[table.SectionId]?.SectionPath ?? ""
  tableHeaders   = table.Headers
  pdfPages       = [table.PdfPage]
  printedPages   = [table.PageNumber]

  // Flatten rows: each row → "Cell1 — Cell2 — Cell3"
  tableRowsFlat = table.Rows.Select(row => String.Join(" — ", row))

  // Build full markdown table for LLM consumption
  tableMarkdown  = BuildMarkdownTable(table.Headers, table.Rows)

  tableRowCount  = table.Rows.Count

  allText = Join("\n",
    table.Title ?? "Table",
    sectionPath,
    Join(", ", table.Headers),
    Join("\n", tableRowsFlat)
  )
```

**`BuildMarkdownTable` function:**

```
| Header1 | Header2 | Header3 |
|---------|---------|---------|
| Cell1   | Cell2   | Cell3   |
| Cell4   | Cell5   | Cell6   |
```

##### D) Formula → Search Document

```
For each formula in content.Formulas:
  id             = formula.FormulaId
  docId          = content.DocId
  type           = "formula"
  title          = formula.Title ?? formula.Expression
  formulaId      = formula.FormulaId
  formulaText    = formula.Expression ?? formula.FormulaText
  formulaContext = formula.Description ?? formula.Context
  sectionId      = formula.SectionId
  sectionPath    = sectionById[formula.SectionId]?.SectionPath ?? ""
  pdfPages       = [formula.PdfPage ?? formula.PageNumber]
  printedPages   = [formula.PrintedPage ?? formula.PageNumber]

  // Variables: "A: description"
  variablesText = formula.Variables
    .Select(v => $"{v.EffectiveName}: {v.Description}")

  allText = Join("\n",
    formula.Title ?? "",
    formula.Expression ?? formula.FormulaText ?? "",
    formula.Description ?? formula.Context ?? "",
    Join("\n", variablesText),
    sectionPath
  )
```

##### E) TOC → Search Document

```
For each tocItem in content.Toc (flattened):
  id             = tocItem.TocId
  docId          = content.DocId
  type           = "toc"
  title          = tocItem.Title
  level          = tocItem.Level
  order          = tocItem.Order
  sectionId      = tocItem.SectionId
  pdfPages       = tocItem.PdfPages
  printedPages   = tocItem.PrintedPages

  allText = Join("\n",
    tocItem.Title,
    sectionById[tocItem.SectionId]?.SectionPath ?? ""
  )
```

#### 9.4 Generate Embeddings

For each search document, compute `allTextVector`:

```csharp
// Batch embedding calls (max 16 texts per API call)
var allTexts = searchDocuments.Select(d => d.AllText).ToList();
var vectors = await _embeddingService.GetEmbeddingsBatchAsync(allTexts);

for (int i = 0; i < searchDocuments.Count; i++)
    searchDocuments[i].AllTextVector = vectors[i];
```

**Chunking strategy for long `allText`:**
- If `allText` exceeds 8,000 tokens (embedding model limit):
  - Split into chunks of ~1,500 tokens with 200-token overlap
  - Embed each chunk separately
  - Store the mean-pooled vector (average of all chunk vectors) as the single `allTextVector`

#### 9.5 Upload to AI Search

```csharp
// Ensure index exists (create if not)
await _aiSearchClient.EnsureIndexExistsAsync("policy-knowledge-v1", KnowledgeIndexSchema);

// Delete existing docs for this docId (for idempotent re-index)
await _aiSearchClient.DeleteDocumentsByFilterAsync("policy-knowledge-v1", $"docId eq '{docId}'");

// Upload in batches of 50
var result = await _aiSearchClient.UploadDocumentsAsync("policy-knowledge-v1", searchDocuments, batchSize: 50);
```

---

## 10. Step 6: Vocabulary ETL → AI Search `policy-vocab` Index

### Purpose

Transform the Vocabulary Grounding into **atomic vocabulary records** for fast query rewrite resolution.

### Interface

```csharp
public interface IVocabIndexService
{
    Task<VocabIndexResult> IndexAsync(string docId, VocabularyGrounding vocabulary);
}
```

### Record Types to Generate

| Source | recordType | Purpose |
|--------|-----------|---------|
| `CanonicalTerms[]` | `canonical_concept` | Map concept names → sections |
| `DefinitionTerms[]` | `definition_term` | Map glossary terms → definitions |
| `TableCatalog[]` | `table` | Map table names → table metadata |
| `TableEntityIndex[]` | `table_row_entity` | Map row-level mentions → specific tables |
| `EmbeddingAnchors[]` | `embedding_anchor` | Semantic fallback for unknown terms |
| `SynonymMap` entries | `synonym` | Lightweight cross-reference records |

### Transform Logic Per Record Type

#### A) Canonical Concept

```
For each term in vocabulary.CanonicalTerms:
  id            = $"{docId}::concept::{term.Term}"
  docId         = docId
  recordType    = "canonical_concept"
  canonicalTerm = term.Term
  normalizedLabel = term.Normalized
  surfaceForms  = term.Examples
  sectionIds    = term.SectionIds
  intentHint    = term.IntentHint
  allText       = Join(" ", term.Normalized, Join(" ", term.Examples))
```

#### B) Definition Term

```
For each defn in vocabulary.DefinitionTerms:
  id            = $"{docId}::defn::{slugify(defn.Term)}"
  docId         = docId
  recordType    = "definition_term"
  canonicalTerm = slugify(defn.Term)
  normalizedLabel = defn.Normalized
  surfaceForms  = defn.Aliases
  termIds       = [defn.SectionId]  // definition term ID
  intentHint    = defn.IntentHint
  allText       = Join(" ", defn.Term, Join(" ", defn.Aliases), defn.Definition.Substring(0, 200))
```

#### C) Table

```
For each tbl in vocabulary.TableCatalog:
  id            = $"{docId}::table::{tbl.TableId}"
  docId         = docId
  recordType    = "table"
  canonicalTerm = slugify(tbl.Title)
  normalizedLabel = tbl.Title
  surfaceForms  = tbl.Headers
  tableIds      = [tbl.TableId]
  intentHint    = tbl.IntentHint
  allText       = Join(" ", tbl.Title, Join(" ", tbl.Headers))
```

#### D) Table Row Entity

```
For each entity in vocabulary.TableEntityIndex:
  id            = $"{docId}::entity::{slugify(entity.EntityText)}::{entity.TableId}"
  docId         = docId
  recordType    = "table_row_entity"
  canonicalTerm = slugify(entity.EntityText)
  normalizedLabel = entity.EntityText
  surfaceForms  = [entity.EntityText]
  tableIds      = [entity.TableId]
  sectionIds    = [entity.SectionId]
  intentHint    = entity.IntentHint
  allText       = entity.EntityText
```

#### E) Embedding Anchor

```
For each anchor in vocabulary.EmbeddingAnchors:
  id            = $"{docId}::anchor::{anchor.AnchorId}"
  docId         = docId
  recordType    = "embedding_anchor"
  canonicalTerm = slugify(anchor.AnchorText)
  normalizedLabel = anchor.AnchorText
  surfaceForms  = [anchor.AnchorText]
  sectionIds    = [anchor.SectionId]
  intentHint    = "benefit_schedule"
  allText       = anchor.AnchorText
```

#### F) Synonym

```
For each (key, values) in vocabulary.SynonymMap:
  For each synonym in values:
    id            = $"{docId}::syn::{slugify(key)}::{slugify(synonym)}"
    docId         = docId
    recordType    = "synonym"
    canonicalTerm = key
    normalizedLabel = synonym
    surfaceForms  = [synonym]
    allText       = $"{synonym} {key}"
```

### Embedding & Upload

Same pattern as Knowledge ETL:
1. Generate embeddings for all `allText` fields
2. Ensure `policy-vocab-v1` index exists
3. Delete existing docs for this `docId`
4. Upload in batches of 50

---

## 11. Step 7: Generate Embedding Anchor Vectors

This is handled **within the Vocabulary ETL** (Step 6). Embedding anchor records get their `allTextVector` populated just like all other vocab records.

The key distinction: at **query time**, when the Query Rewriter encounters an unknown term like "melanoma" that has no exact synonym match, it performs a **vector search** against `policy-vocab-v1` filtered to `recordType eq 'embedding_anchor'`. The closest match (e.g., "cancer") provides the routing target.

No separate step needed — the vectors are part of the Vocab ETL.

---

## 12. Step 8: Generate Chat System Prompt Template

### Purpose

Pre-build a system prompt that gives the LLM context about the specific PDS document. This avoids having to reconstruct it on every chat message.

### Interface

```csharp
public interface IChatPromptGenerator
{
    ChatPromptTemplate Generate(
        StructuralGrounding structural,
        VocabularyGrounding vocabulary,
        DocumentMetadata metadata);
}
```

### Output Structure

```csharp
public class ChatPromptTemplate
{
    public string SystemPrompt { get; set; }      // The full system prompt
    public string DocumentSummary { get; set; }    // 1-paragraph summary
    public List<string> BenefitNames { get; set; } // For quick reference
    public string SectionOutline { get; set; }     // Abbreviated TOC
}
```

### System Prompt Template

```text
You are an expert insurance policy assistant specializing in the "{metadata.Title}" 
Product Disclosure Statement (PDS) issued by {metadata.Issuer}.

Document overview:
- {metadata.Statistics.TotalSections} sections
- {metadata.Statistics.TotalDefinitions} defined terms
- {metadata.Statistics.TotalTables} tables
- {metadata.Statistics.TotalFormulas} formulas

Benefits covered: {Join(", ", vocabulary.BenefitNames)}

Section outline:
{sectionOutline}   // Abbreviated: "1. How this PDS works (p2) / 2. Applying for cover (p3-4) / ..."

Rules:
1. Answer ONLY based on retrieved context. Never invent policy terms or coverage details.
2. For every claim, cite the page number in square brackets, e.g., [p18].
3. If information is not found in the retrieved context, explicitly state "This information was not found in the retrieved PDS sections."
4. When referencing tables, present the relevant rows faithfully.
5. When referencing formulas, show the formula expression and explain each variable.
6. Use the document's defined terms precisely — do not paraphrase defined terms.
```

**Storage:** `grounding::{docId}::chat_prompt` in Cosmos.

---

## 13. AI Search Index Schemas

### 13.1 `policy-knowledge-v1` Index Schema

```json
{
  "name": "policy-knowledge-v1",
  "fields": [
    { "name": "id",                "type": "Edm.String",              "key": true, "filterable": true },
    { "name": "docId",             "type": "Edm.String",              "filterable": true, "facetable": true },
    { "name": "type",              "type": "Edm.String",              "filterable": true, "facetable": true },
    { "name": "title",             "type": "Edm.String",              "searchable": true },
    { "name": "sectionId",         "type": "Edm.String",              "filterable": true },
    { "name": "parentSectionId",   "type": "Edm.String",              "filterable": true },
    { "name": "sectionPath",       "type": "Edm.String",              "searchable": true },
    { "name": "level",             "type": "Edm.Int32",               "filterable": true },
    { "name": "order",             "type": "Edm.Int32",               "filterable": true, "sortable": true },
    
    { "name": "allText",           "type": "Edm.String",              "searchable": true },
    { "name": "content",           "type": "Edm.String",              "searchable": true },
    { "name": "keywords",          "type": "Collection(Edm.String)",  "searchable": true, "filterable": true, "facetable": true },
    { "name": "canonicalTerms",    "type": "Collection(Edm.String)",  "searchable": true, "filterable": true, "facetable": true },
    { "name": "guideHints",        "type": "Collection(Edm.String)",  "searchable": true },
    
    { "name": "tableId",           "type": "Edm.String",              "filterable": true },
    { "name": "tableHeaders",      "type": "Collection(Edm.String)",  "searchable": true },
    { "name": "tableRowsFlat",     "type": "Collection(Edm.String)",  "searchable": true },
    { "name": "tableMarkdown",     "type": "Edm.String",              "searchable": true },
    { "name": "tableRowCount",     "type": "Edm.Int32",               "filterable": true },
    
    { "name": "formulaId",         "type": "Edm.String",              "filterable": true },
    { "name": "formulaText",       "type": "Edm.String",              "searchable": true },
    { "name": "formulaContext",    "type": "Edm.String",              "searchable": true },
    { "name": "variablesText",     "type": "Collection(Edm.String)",  "searchable": true },
    
    { "name": "termId",            "type": "Edm.String",              "filterable": true },
    { "name": "term",              "type": "Edm.String",              "searchable": true, "filterable": true },
    { "name": "aliases",           "type": "Collection(Edm.String)",  "searchable": true },
    { "name": "definitionText",    "type": "Edm.String",              "searchable": true },
    
    { "name": "linkedTableIds",    "type": "Collection(Edm.String)",  "filterable": true },
    { "name": "linkedFormulaIds",  "type": "Collection(Edm.String)",  "filterable": true },
    { "name": "linkedTermIds",     "type": "Collection(Edm.String)",  "filterable": true },
    
    { "name": "pdfPages",          "type": "Collection(Edm.Int32)",   "filterable": true },
    { "name": "printedPages",      "type": "Collection(Edm.Int32)",   "filterable": true },
    { "name": "pageRangeStart",    "type": "Edm.Int32",               "filterable": true, "sortable": true },
    { "name": "pageRangeEnd",      "type": "Edm.Int32",               "filterable": true, "sortable": true },
    
    { "name": "allTextVector",     "type": "Collection(Edm.Single)",  "searchable": true, "dimensions": 3072, "vectorSearchProfile": "vector-profile" },
    
    { "name": "sourceFile",        "type": "Edm.String",              "filterable": true },
    { "name": "sourceHash",        "type": "Edm.String" },
    { "name": "indexedAt",         "type": "Edm.DateTimeOffset",      "filterable": true, "sortable": true }
  ],
  "vectorSearch": {
    "algorithms": [{ "name": "hnsw-config", "kind": "hnsw", "hnswParameters": { "m": 4, "efConstruction": 400, "efSearch": 500, "metric": "cosine" } }],
    "profiles": [{ "name": "vector-profile", "algorithmConfigurationName": "hnsw-config", "vectorizerName": "openai-vectorizer" }],
    "vectorizers": [{
      "name": "openai-vectorizer", "kind": "azureOpenAI",
      "azureOpenAIParameters": { "resourceUri": "{AzureOpenAI_Endpoint}", "deploymentId": "text-embedding-3-large", "modelName": "text-embedding-3-large" }
    }]
  },
  "semantic": {
    "configurations": [{
      "name": "pds-semantic-config",
      "prioritizedFields": {
        "titleField": { "fieldName": "title" },
        "contentFields": [
          { "fieldName": "allText" },
          { "fieldName": "content" },
          { "fieldName": "definitionText" },
          { "fieldName": "tableMarkdown" }
        ],
        "keywordsFields": [
          { "fieldName": "keywords" },
          { "fieldName": "canonicalTerms" }
        ]
      }
    }]
  }
}
```

### 13.2 `policy-vocab-v1` Index Schema

```json
{
  "name": "policy-vocab-v1",
  "fields": [
    { "name": "id",                "type": "Edm.String",              "key": true, "filterable": true },
    { "name": "docId",             "type": "Edm.String",              "filterable": true, "facetable": true },
    { "name": "recordType",        "type": "Edm.String",              "filterable": true, "facetable": true },
    { "name": "canonicalTerm",     "type": "Edm.String",              "searchable": true, "filterable": true },
    { "name": "normalizedLabel",   "type": "Edm.String",              "searchable": true },
    { "name": "surfaceForms",      "type": "Collection(Edm.String)",  "searchable": true },
    { "name": "allText",           "type": "Edm.String",              "searchable": true },
    { "name": "sectionIds",        "type": "Collection(Edm.String)",  "filterable": true },
    { "name": "tableIds",          "type": "Collection(Edm.String)",  "filterable": true },
    { "name": "termIds",           "type": "Collection(Edm.String)",  "filterable": true },
    { "name": "intentHint",        "type": "Edm.String",              "filterable": true, "facetable": true },
    { "name": "allTextVector",     "type": "Collection(Edm.Single)",  "searchable": true, "dimensions": 3072, "vectorSearchProfile": "vector-profile" }
  ],
  "vectorSearch": {
    "algorithms": [{ "name": "hnsw-config", "kind": "hnsw", "hnswParameters": { "m": 4, "efConstruction": 400, "efSearch": 500, "metric": "cosine" } }],
    "profiles": [{ "name": "vector-profile", "algorithmConfigurationName": "hnsw-config", "vectorizerName": "openai-vectorizer" }],
    "vectorizers": [{
      "name": "openai-vectorizer", "kind": "azureOpenAI",
      "azureOpenAIParameters": { "resourceUri": "{AzureOpenAI_Endpoint}", "deploymentId": "text-embedding-3-large", "modelName": "text-embedding-3-large" }
    }]
  },
  "semantic": {
    "configurations": [{
      "name": "vocab-semantic-config",
      "prioritizedFields": {
        "titleField": { "fieldName": "normalizedLabel" },
        "contentFields": [{ "fieldName": "allText" }],
        "keywordsFields": [{ "fieldName": "surfaceForms" }]
      }
    }]
  }
}
```

---

## 14. Storage Layout

### Cosmos DB Containers

| Container | Partition Key | Documents |
|-----------|--------------|-----------|
| `DocumentMetadata` | `/id` | One doc per PDS (status, metadata, groundingStatus) |
| `DocumentContent` | `/docId` | One doc per PDS (full parsed content) |
| `DocumentGrounding` | `/docId` | Multiple docs per PDS: `grounding::{docId}::structural`, `grounding::{docId}::vocabulary`, `grounding::{docId}::vocabulary_micro`, `grounding::{docId}::dependency_graph`, `grounding::{docId}::chat_prompt` |

### Azure AI Search Indexes

| Index | Documents per PDS | Typical total |
|-------|------------------|---------------|
| `policy-knowledge-v1` | ~120-200 (sections + definitions + tables + formulas + TOC) | Multi-PDS |
| `policy-vocab-v1` | ~200-400 (concepts + terms + entities + anchors + synonyms) | Multi-PDS |

### Azure Blob Storage

| Container | Content |
|-----------|---------|
| `policy-uploads` | Raw uploaded PDS JSON files (existing) |

---

## 15. Error Handling & Idempotency

### Idempotency

- **AI Search**: All documents use **deterministic IDs** (e.g., `sectionId`, `termId`, `tableId`). Re-indexing deletes existing docs by `docId` filter then re-uploads. This is a full replace, not incremental.
- **Cosmos DB grounding**: Uses upsert semantics (existing `SaveGroundingAsync` already handles this via `grounding::{docId}::{type}` composite IDs).

### Error Handling

| Phase | On Error |
|-------|---------|
| Structural Grounding generation | Mark `groundingStatus = "failed"`, store error, allow retry |
| Vocabulary Grounding generation | Same as above |
| AI Search index creation | If index create fails, surface error but don't fail grounding generation |
| Embedding generation | Retry with exponential backoff (3 retries). If persistent failure, skip vector field and upload text-only docs |
| AI Search batch upload | Retry 429/503 with backoff. Log failed document IDs. Partial success is acceptable — the status reflects partial upload |

### Retry Configuration

```csharp
// For Azure OpenAI (embeddings)
MaxRetries = 3;
RetryDelayMs = [1000, 2000, 4000];  // Exponential backoff
RetryOnStatusCodes = [429, 500, 503];

// For AI Search uploads
MaxRetries = 3;
RetryDelayMs = [500, 1000, 2000];
BatchSize = 50;  // Reduce to 25 on repeated 413 errors
```

---

## 16. Status Tracking & Progress Events

### Extended IndexingStatus Model

Add to existing `IndexingProgress`:

```csharp
public class FullIndexingProgress : IndexingProgress
{
    // Existing
    public bool StructuralCompleted { get; set; }
    public bool VocabularyCompleted { get; set; }
    
    // NEW
    public bool DependencyGraphCompleted { get; set; }
    public double DependencyGraphProcessingTime { get; set; }
    
    public bool VocabularyMicroCompleted { get; set; }
    public bool ChatPromptCompleted { get; set; }
    
    public bool KnowledgeIndexCompleted { get; set; }
    public int KnowledgeIndexDocCount { get; set; }
    public int KnowledgeIndexUploaded { get; set; }
    public double KnowledgeIndexProcessingTime { get; set; }
    
    public bool VocabIndexCompleted { get; set; }
    public int VocabIndexDocCount { get; set; }
    public int VocabIndexUploaded { get; set; }
    public double VocabIndexProcessingTime { get; set; }
}
```

### Status API

The existing `GET /api/index/status/{docId}` can be extended or a new `GET /api/index/{docId}/full-status` endpoint can be added that returns the extended progress model.

---

## 17. Existing Code Integration Points

| Existing File | What Changes |
|---------------|-------------|
| `backend/Program.cs` | Add DI registration for 6 new services |
| `backend/Indexing/Functions/IndexingFunctions.cs` | Add `FullIndexDocument` and `GetFullIndexingStatus` endpoints |
| `backend/Indexing/Services/IGroundingServices.cs` | Add 5 new interfaces |
| `backend/Indexing/Models/GroundingModels.cs` | Add `SectionDependencyGraph`, `VocabularyMicro`, `ChatPromptTemplate`, `FullIndexingProgress` models |
| `backend/local.settings.json` | Already has `AISearch_Endpoint` and `AISearch_Key` — no changes needed |
| `frontend/src/services/indexingApi.ts` | Add `fullIndexDocument()` and `getFullIndexingStatus()` |
| `frontend/src/features/indexing/components/` | Add `FullIndexButton.tsx` component |
| `frontend/src/pages/DocumentViewer.tsx` | Import and render `FullIndexButton` next to existing `IndexButton` |

### New Files to Create

| File | Purpose |
|------|---------|
| `backend/Indexing/Services/SectionDependencyGraphGenerator.cs` | Implements `ISectionDependencyGraphGenerator` |
| `backend/Indexing/Services/VocabularyMicroGenerator.cs` | Implements `IVocabularyMicroGenerator` |
| `backend/Indexing/Services/ChatPromptGenerator.cs` | Implements `IChatPromptGenerator` |
| `backend/Indexing/Services/KnowledgeIndexService.cs` | Implements `IKnowledgeIndexService` |
| `backend/Indexing/Services/VocabIndexService.cs` | Implements `IVocabIndexService` |
| `backend/Indexing/Services/AISearchClient.cs` | Implements `IAISearchClient` |
| `backend/Indexing/Services/AzureOpenAIEmbeddingService.cs` | Implements `IEmbeddingService` |
| `backend/Indexing/Models/SearchDocumentModels.cs` | Knowledge + Vocab search doc models |
| `backend/Indexing/Models/AISearchSchemas.cs` | Static schema definitions for index creation |
| `frontend/src/features/indexing/components/FullIndexButton.tsx` | Full index UI component |
| `frontend/src/types/indexing.ts` | `FullIndexingProgress` type |

---

## 18. Implementation Checklist

### Phase A: Backend Infrastructure
- [ ] Create `IAISearchClient` and `AISearchClient` (wraps Azure.Search.Documents SDK)
- [ ] Create `IEmbeddingService` and `AzureOpenAIEmbeddingService`
- [ ] Add NuGet packages: `Azure.Search.Documents`, `Azure.AI.OpenAI` (if not already present)

### Phase B: New Grounding Generators
- [ ] Create `ISectionDependencyGraphGenerator` and implementation
- [ ] Create `IVocabularyMicroGenerator` and implementation
- [ ] Create `IChatPromptGenerator` and implementation
- [ ] Add new model classes to `GroundingModels.cs`

### Phase C: AI Search ETL
- [ ] Create `IKnowledgeIndexService` and implementation (Section/Definition/Table/Formula/TOC transforms)
- [ ] Create `IVocabIndexService` and implementation (6 record types)
- [ ] Create `SearchDocumentModels.cs` with all search document classes
- [ ] Create `AISearchSchemas.cs` with static JSON index definitions
- [ ] Test embedding generation and AI Search upload end-to-end

### Phase D: Orchestration
- [ ] Add `FullIndexDocument` function to `IndexingFunctions.cs`
- [ ] Add `GetFullIndexingStatus` function
- [ ] Wire up DI in `Program.cs`
- [ ] Test full orchestration with a real PDS document

### Phase E: Frontend
- [ ] Create `FullIndexButton.tsx` component with progress panel
- [ ] Add `fullIndexDocument` and `getFullIndexingStatus` to `indexingApi.ts`
- [ ] Add `FullIndexingProgress` type to `types/indexing.ts`
- [ ] Integrate into `DocumentViewer.tsx`
- [ ] Test polling and progress rendering

### Phase F: Validation
- [ ] Run smoke queries against `policy-knowledge-v1`: definition lookup, table search, formula search
- [ ] Run smoke queries against `policy-vocab-v1`: synonym resolution, embedding anchor match
- [ ] Verify idempotent re-index (index same doc twice, confirm no duplicates)
- [ ] Verify error handling (simulate embedding API failure)
