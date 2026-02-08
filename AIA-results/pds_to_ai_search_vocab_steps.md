# Generate AI Search Vocab JSON from PDS JSON (Steps 1–9)

**Purpose**: Convert a PDS JSON (e.g., `AIA-life-insurance-pds.json`) into an **Azure AI Search upload JSON** that contains **atomic vocabulary records** for Option A (AI Search-only vocabulary resolution).

This document explains each step, the inputs/outputs, and how the output is used in the RAG pipeline.

---

## Overview

**Input:** `AIA-life-insurance-pds.json` (contains sections, tables, definitions)

**Output:** `policy_vocab_ai_search_docs.json` (AI Search upload payload)

**Atomic record types produced:**
- `canonical_concept` (policy concepts derived from section titles + keywords)
- `definition_term` (glossary/defined terms)
- `table` (table-level metadata)
- `table_row_entity` (row/entity routing to tables)
- `embedding_anchor` (policy-defined parent anchors, derived from trauma events)
- `synonym` (optional; lightweight cross-reference records)

---

## Step 1 — Extract Definitions

**Source in PDS JSON:** `definitions.definitions.terms[]`

**Extract fields:**
- `term` (display label)
- `termId` (use provided `termId` or generate `term::<snake_case(term)>`)
- `aliases[]` (if present)
- `definitionText` (if present)
- `sectionId` for definitions (usually `sec::definitions`)

**Output records:** `recordType = definition_term`

**Why:** Enables deterministic routing for “what does X mean?” queries.

---

## Step 2 — Extract Canonical Concepts

**Source in PDS JSON:** `sections.sections[]`

For each section:
- Convert `title` → `canonicalTerm` (snake_case)
- Assign `sectionIds = [sectionId]`
- Derive `intentHint` from the title (premiums/claims/exclusions/benefit_schedule/definition_lookup/general)
- Build `surfaceForms` from:
  - section title
  - canonicalTerm (and spaced form)
  - up to 12 section `keywords` (examples)

**Output records:** `recordType = canonical_concept`

**Why:** Provides stable “concept IDs” used in rewrite/decomposition and as retrieval filters.

---

## Step 3 — Extract Table Catalog

**Source in PDS JSON:** `tables.tables[]`

For each table:
- `tableId` (use provided)
- `title`, `headers[]`, `sectionId`, page metadata
- Build `surfaceForms` from title + headers

**Output records:** `recordType = table`

**Why:** Helps route questions that refer to tables and supports explainability.

---

## Step 4 — Extract Table Row Entities

**Source:** `tables.tables[].rows[]`

For each row:
- Use the first cell (`row[0]`) as the row entity label
- Create a `table_row_entity` record containing:
  - `tableId`, `sectionId`, `display`, `surfaceForms=[normalized(entity)]`
  - `payload.row` preserving the original row values

**Output records:** `recordType = table_row_entity`

**Why:** Deterministically maps user mentions like “Stroke” → the Trauma Events table.

---

## Step 5 — Generate Embedding Anchors

**Source:** Trauma Events table (found by `tableId` ending `trauma-events` or title “Trauma Events”).

For each trauma event row label:
- Create an `embedding_anchor` record
- Populate routing fields: `termId`, `tableId`, `sectionId`

**Output records:** `recordType = embedding_anchor`

**Why:** Enables long-tail mapping (e.g., unknown “melanoma” → closest trauma event “cancer”) using vector similarity in AI Search.

---

## Step 6 — Generate Synonym Records (Optional)

If enabled:
- For each `canonical_concept`, create synonym docs mapping each surface form → the canonical term.
- For each `definition_term`, create synonym docs mapping each alias → the definition termId.

**Output records:** `recordType = synonym`

**Why:** Improves lexical recall and supports explainability. Can be disabled to reduce index size.

---

## Step 7 — Normalize Text

Normalization rules used:
- lowercase
- remove parenthetical text
- remove punctuation
- collapse whitespace

Applied consistently to:
- `surfaceForms`
- `searchText`
- keys

---

## Step 8 — Build `searchText`

Each record stores a `searchText` field used by AI Search for BM25 + semantic ranking:

- `definition_term`: `term + aliases`
- `canonical_concept`: `display + surfaceForms`
- `table_row_entity`: `table title + row label`
- `table`: `title + headers`
- `embedding_anchor`: anchor label
- `synonym`: synonym key

---

## Step 9 — Emit AI Search Upload JSON

The final output JSON is:

```json
{
  "value": [{...doc1}, {...doc2}, ...],
  "meta": {
    "docId": "...",
    "sourceFile": "...",
    "indexName": "policy-vocab",
    "generatedAt": "...",
    "counts": {"totalDocs": 0, "definition_term": 0, ...}
  }
}
```

This can be uploaded to Azure AI Search via the **Index Documents** API.

---