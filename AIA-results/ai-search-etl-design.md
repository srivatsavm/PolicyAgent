# Design: ETL Pipeline (JSON → Transform → Azure AI Search)

> **Purpose**: This document specifies an end-to-end ETL design to ingest a structured insurance policy JSON (TOC, sections, definitions, tables, formulas) into a single Azure AI Search index optimized for **hybrid retrieval** (keyword/BM25 + vector) and **semantic ranking**.

---

## 1) Target Architecture (High Level)

**Goal**: Convert one source JSON into multiple **search documents** (one per artefact) so that retrieval is granular (better recall/precision) and supports agentic RAG.

### Components
1. **Source storage**: Azure Blob Storage (raw JSON) for versioned storage and reprocessing.
2. **ETL compute**: one of:
   - Azure Functions (timer/event triggered)
   - Container job (ACI/AKS), or
   - Batch job (Azure ML / Databricks)
3. **Embedding service**: Azure OpenAI embedding deployment (or equivalent) used to produce vectors.
4. **Search store**: Azure AI Search index `policy-knowledge-v1`.

### Why one index?
One index with a `type` discriminator (`section|definition|table|formula|toc`) simplifies retrieval because a single query can return cross-artefact evidence (e.g., definition + table + formula) without cross-index merging.

---

## 2) Azure AI Search Capabilities Assumed

This design assumes:
- The index contains **text fields** for BM25 + semantic reranking and **vector fields** for similarity search.
- Vector fields reference a **vector search profile** and specify **dimensions** matching the embedding model. Azure AI Search vector indexes require an explicit vector configuration, and vector fields include `dimensions` and `vectorSearchProfile`. citeturn5search8turn5search13
- Optional **vectorizers** can be configured so Azure AI Search can vectorize **queries** using Azure OpenAI; the vectorizer is attached via a vector profile. citeturn5search6turn5search13
- A **semantic configuration** specifies which fields feed semantic ranking (title/content/keywords). citeturn5search14turn5search13

---

## 3) Data Model: What Becomes a Search Document

### Document types (value of `type` field)
- `section` — one document per section
- `definition` — one document per term
- `table` — one document per table
- `formula` — one document per formula
- `toc` — one document per TOC entry

Each search document should carry:
- **Primary key**: deterministic `id`
- **Common metadata**: `docId`, `type`, `sectionId`, `pdfPages`, `printedPages`
- **Searchable text surface**: `allText` (single consolidated text field)
- **Vector**: `allTextVector` derived from `allText`

### Why an `allText` field?
A single text surface makes:
- semantic configuration easier (prioritize `allText` as a content field), and
- vectorization uniform (all documents embed the same field).

---

## 4) Extraction (E) – Parse Source JSON

### Inputs
- `updated-life-insurance-pds.json` (single JSON per policy document)

### Parse the following arrays
- `toc.toc[]`
- `sections.sections[]`
- `tables.tables[]`
- `definitions.definitions.terms[]`
- `formulas.formulas[]`

### Build lookups for enrichment
During extraction, build:
- `sectionById[sectionId]` → section metadata (title, sectionPath, pages, canonicalTerms, keywords)
- `tocBySectionId[sectionId]` → toc metadata (level, order)

This enrichment lets you add `sectionPath` and page mapping to definitions, formulas, and tables.

---

## 5) Transform (T) – Normalize + Create Search Documents

### 5.1 Normalization rules
Apply to all string fields:
- trim, normalize whitespace
- replace repeated newlines with single newline
- remove obvious JSON escape artefacts (`\t`, `\r`)

Apply to identifiers:
- preserve exact `sec::...`, `term::...`, `tbl::...`, `formula::...` forms
- also store normalized variants where you filter on them (e.g., `docId` lowercased)

### 5.2 Deterministic IDs (idempotency)
Use deterministic IDs so repeated loads overwrite the same docs:
- section: `id = sectionId`
- definition: `id = termId`
- table: `id = tableId`
- formula: `id = formulaId`
- toc: `id = tocId`

### 5.3 Document mapping by artefact type

#### A) Section → Search document
Source: `sections.sections[]`

Populate fields:
- `id`, `type="section"`, `docId`, `sectionId`, `parentSectionId`, `title`, `sectionPath`
- `keywords[]`, `canonicalTerms[]`, `guideHints[]`
- `pdfPages[]`, `printedPages[]`, `pageRangeStart`, `pageRangeEnd`
- `level` and `order` (optional) from TOC lookup

`allText` composition (recommended order):
1. `title`
2. `sectionPath`
3. keywords joined
4. canonical terms joined
5. guide hints joined
6. **optional**: section body text (if your JSON also contains extracted text; if not, omit)

#### B) Definition → Search document
Source: `definitions.definitions.terms[]`

Populate:
- `id=termId`, `type="definition"`, `docId`
- `term`, `aliases[]`, `definitionText`
- `sectionId = definitionsSectionId` (or the specific section if present)
- `sectionPath` from section lookup if resolvable
- `pdfPages/printedPages` from section lookup if resolvable

`allText` composition:
1. `term`
2. `aliases` joined
3. `definitionText`
4. `sectionPath` (if present)

#### C) Table → Search document
Source: `tables.tables[]`

Populate:
- `id=tableId`, `type="table"`, `docId`
- `tableHeaders[]`, `tableRowsText[]`
- `sectionId`, `pdfPages`/`printedPages` (use the table page fields)

Flatten rows:
- Convert each row array into a single string:
  - `"<cell1> — <cell2> — <cell3>"`
- Store as `tableRowsText[]`

`allText` composition:
1. `title` (if present) else `"Table"`
2. `sectionPath` (lookup)
3. headers joined
4. flattened rows joined

#### D) Formula → Search document
Source: `formulas.formulas[]`

Populate:
- `id=formulaId`, `type="formula"`, `docId`
- `title` (if present), `formulaText`, `formulaContext`
- `variablesText[]` created from variables: `"A: <description>"`
- `sectionId`, `pdfPages`/`printedPages`

`allText` composition:
1. `title` (if present)
2. `formulaText`
3. `formulaContext`
4. variables joined
5. `sectionPath` (lookup)

#### E) TOC entry → Search document
Source: `toc.toc[]`

Populate:
- `id=tocId`, `type="toc"`, `docId`
- `title`, `level`, `order`, `page`
- `sectionId`, `pdfPages[]`, `printedPages[]`

`allText` composition:
1. `title`
2. `sectionPath` (if resolvable)

---

## 6) Vectorization Strategy (Embeddings)

### 6.1 Where embeddings are used
Embed **only** the consolidated `allText` field and store in `allTextVector`.

Vector field requirements:
- `dimensions` must match the embedding model output.
- Vector field must reference a `vectorSearchProfile` defined in the index. citeturn5search8turn5search13

### 6.2 Chunking for embedding
If `allText` is too long for the embedding model token limit:
- Split into chunks (e.g., 1,000–1,500 tokens each)
- Embed each chunk
- Produce a single document vector by **mean pooling** (average each dimension)

### 6.3 Query-time vectorization (optional)
If you configure a vectorizer in the index, Azure AI Search can convert a **text query to a vector** during query execution using an Azure OpenAI deployment. citeturn5search6turn5search13

---

## 7) Load (L) – Indexing into Azure AI Search

### 7.1 API usage
Use the Azure AI Search indexing API:
- `POST /indexes/{indexName}/docs/index` with actions such as `upload`.

The index schema is created/updated via `indexes` APIs; index definition includes fields, analyzers, semantic config, and vectorSearch settings. citeturn5search13

### 7.2 Batch sizing
- Default: 50 docs per batch
- Reduce batch size if you hit payload size limits or frequent 413 responses.

### 7.3 Idempotency & update strategy
- Use `@search.action = "upload"` for upserts.
- Deterministic IDs ensure re-runs overwrite prior entries.

### 7.4 Failure handling
Implement:
- retry on 429 (throttling) and 503 (transient)
- exponential backoff with jitter
- dead-letter queue / file for documents that consistently fail

---

## 8) Semantic Ranking Configuration (Design Considerations)

Semantic ranking uses a **semantic configuration** that identifies:
- a title field
- one or more content fields
- optional keyword fields citeturn5search14turn5search13

Recommended semantic configuration inputs:
- Title: `title`
- Content: `allText`, plus type-specific content fields if desired (`content`, `definitionText`, `formulaContext`)
- Keywords: `keywords`, `canonicalTerms`

This improves reranking quality for natural language queries.

---

## 9) Quality Controls & Validation

### 9.1 Pre-load validation
For every document verify:
- `id`, `docId`, `type` present
- `allText` non-empty
- `allTextVector` dimension equals index `dimensions`

### 9.2 Post-load validation (smoke tests)
Execute representative queries:
- definition lookup: “Waiting Period definition”
- table lookup: “payment period paraplegia”
- formula lookup: “Annualised Monthly Benefit formula”
- navigation: “Policy conditions > Benefits”

Confirm that results return correct `pdfPages/printedPages` for citation.

---

## 10) Observability & Operations

### Logging
Log per run:
- input file name + hash
- counts per artefact type
- batches posted
- failures + retry counts

### Metrics
Track:
- docs ingested per minute
- embedding latency
- indexing latency
- error rates by status code

### Versioning
Store in each document:
- `sourceFile`
- `sourceHash`

This supports rollback and re-index workflows.

---

## 11) Security & Secrets

- Store Azure AI Search keys / Azure OpenAI keys in Key Vault.
- Prefer managed identity where possible.
- Never log secrets.

If using an Azure AI Search vectorizer with Azure OpenAI, the index schema contains connection parameters for the embedding deployment; in production prefer managed identity options where supported and minimize key exposure. citeturn5search6turn5search13

---

## 12) Implementation Checklist

1. **Create index** `policy-knowledge-v1` with:
   - text fields, analyzers
   - `semantic` configuration
   - `vectorSearch` with algorithms/profiles (+ optional compression) citeturn5search8turn5search13
2. Build ETL to parse JSON and emit documents by type.
3. Construct `allText` for each document.
4. Generate embeddings for `allText` into `allTextVector`.
5. Upload documents in batches via `/docs/index`.
6. Run smoke tests with hybrid + semantic queries.
7. Schedule periodic runs / trigger on blob update.

---

## 13) Notes Specific to Your Policy JSON

Your JSON already includes:
- section hierarchy via `parentSectionId` and `sectionPath`
- page mapping via `pdfPages`, `printedPages`, and `pageRange`
- curated retrieval hints via `keywords`, `canonicalTerms`, and `guideHints`

These are high-signal retrieval features—ensure they are **preserved verbatim** and included in `allText` so both lexical and vector retrieval benefit.
