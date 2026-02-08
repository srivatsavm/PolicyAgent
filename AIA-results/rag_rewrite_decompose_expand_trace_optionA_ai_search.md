# RAG Pipeline Trace (Option A: AI Search-only Vocab Lookup)

**Generated:** 2026-01-31T05:24:33Z

This trace shows a **fully chained** flow across **Rewrite → Decompose → Expand** when you use **Azure AI Search as the only vocabulary lookup layer** (atomic records). It also includes the latency mitigations you asked for.

## Artifacts
- **AI Search upload docs:** `aia_policy_vocab_ai_search_docs.v1.json`
- **Structural grounding:** `structural_grounding.aia.v2.json`

## Latency Mitigations (recommended)
1. **Batch all candidate spans** in one call (or 1 call per recordType) to avoid per-entity round-trips.
2. Use **topK=3..5** per span and drop low-confidence matches.
3. Prefer **filters by recordType** (e.g., `definition_term`, `canonical_concept`, `table_row_entity`, `embedding_anchor`, `synonym`) to reduce search space.
4. Optional later: cache hot mappings (span → resolved record) for common terms.

---

## Example User Query
> **User:** “Am I covered for melanoma and stroke, how much would be paid, and will benefit indexation increase my premium?”

---

## Phase 0 (Pre-step): Candidate Span Extraction

### Input
```text
Am I covered for melanoma and stroke, how much would be paid, and will benefit indexation increase my premium?
```

### Output
```json
{
  "candidateSpans": ["melanoma", "stroke", "benefit indexation", "premium", "how much", "paid"]
}
```

---

## Phase 1: Query Rewrite (AI Search-only vocab resolution)

### Phase 1 Input
```json
{
  "phase": "rewrite",
  "userQuery": "Am I covered for melanoma and stroke, how much would be paid, and will benefit indexation increase my premium?",
  "candidateSpans": ["melanoma", "stroke", "benefit indexation", "premium", "how much", "paid"],
  "vocabLookup": {
    "provider": "azure_ai_search",
    "index": "policy-vocab",
    "strategy": "hybrid+semantic+vector",
    "batching": "single request with multiple spans",
    "topKPerSpan": 5,
    "filters": ["recordType in (synonym, definition_term, canonical_concept, table_row_entity, table, embedding_anchor)"]
  }
}
```

### Phase 1 Output (→ becomes Phase 2 Input)
```json
{
  "phase": "rewrite_output",
  "normalizedQuery": "coverage (melanoma→cancer) and stroke; benefit payable; premium impact of benefit indexation",
  "resolvedEntities": [
    {"raw": "melanoma", "resolvedAs": "cancer", "recordType": "embedding_anchor", "termId": "term::cancer", "tableId": "tbl::trauma-events", "sectionId": "sec::trauma-cover"},
    {"raw": "stroke", "recordType": "definition_term/table_row_entity", "termId": "term::stroke", "tableId": "tbl::trauma-events", "sectionId": "sec::trauma-cover"},
    {"raw": "benefit indexation", "recordType": "canonical_concept", "canonicalTerm": "benefit_indexation", "sectionId": "sec::benefit-indexation"},
    {"raw": "premium", "recordType": "canonical_concept", "canonicalTerm": "premium", "sectionHints": ["sec::premiums-and-charges", "sec::how-your-premium-is-calculated", "sec::what-is-the-premium"]}
  ],
  "intentHints": ["benefit_schedule", "premiums"],
  "needsDecomposition": true
}
```

---

## Phase 2: Query Decomposition

### Phase 2 Input (exactly Phase 1 Output)
```json
{
  "phase": "decompose",
  "rewriteResult": {
    "phase": "rewrite_output",
    "normalizedQuery": "coverage (melanoma→cancer) and stroke; benefit payable; premium impact of benefit indexation",
    "resolvedEntities": [
      {"raw": "melanoma", "resolvedAs": "cancer", "recordType": "embedding_anchor", "termId": "term::cancer", "tableId": "tbl::trauma-events", "sectionId": "sec::trauma-cover"},
      {"raw": "stroke", "recordType": "definition_term/table_row_entity", "termId": "term::stroke", "tableId": "tbl::trauma-events", "sectionId": "sec::trauma-cover"},
      {"raw": "benefit indexation", "recordType": "canonical_concept", "canonicalTerm": "benefit_indexation", "sectionId": "sec::benefit-indexation"},
      {"raw": "premium", "recordType": "canonical_concept", "canonicalTerm": "premium", "sectionHints": ["sec::premiums-and-charges", "sec::how-your-premium-is-calculated", "sec::what-is-the-premium"]}
    ],
    "intentHints": ["benefit_schedule", "premiums"],
    "needsDecomposition": true
  }
}
```

### Phase 2 Output (→ becomes Phase 3 Input)
```json
{
  "phase": "decompose_output",
  "subQueries": [
    {
      "subQueryId": "SQ1",
      "intent": "benefit_schedule",
      "question": "Is Cancer (mapped from melanoma) and Stroke covered under Trauma cover and how much is payable?",
      "targets": [
        {"type": "definition", "termId": "term::cancer"},
        {"type": "definition", "termId": "term::stroke"},
        {"type": "table", "tableId": "tbl::trauma-events", "rowHints": ["Cancer", "Stroke"]},
        {"type": "section", "sectionId": "sec::trauma-cover"}
      ],
      "artifactTypes": ["definition", "table", "section"]
    },
    {
      "subQueryId": "SQ2",
      "intent": "premiums",
      "question": "Will Benefit Indexation increase my premium and how does it work?",
      "targets": [
        {"type": "section", "sectionId": "sec::benefit-indexation"},
        {"type": "section", "sectionIds": ["sec::premiums-and-charges", "sec::how-your-premium-is-calculated", "sec::what-is-the-premium"]}
      ],
      "artifactTypes": ["section"]
    }
  ]
}
```

---

## Phase 3: Expansion (Deterministic scope building)

### Phase 3 Input (exactly Phase 2 Output)
```json
{
  "phase": "expand",
  "subQueries": [
    {
      "subQueryId": "SQ1",
      "intent": "benefit_schedule",
      "targets": [
        {"type": "definition", "termId": "term::cancer"},
        {"type": "definition", "termId": "term::stroke"},
        {"type": "table", "tableId": "tbl::trauma-events", "rowHints": ["Cancer", "Stroke"]},
        {"type": "section", "sectionId": "sec::trauma-cover"}
      ]
    },
    {
      "subQueryId": "SQ2",
      "intent": "premiums",
      "targets": [
        {"type": "section", "sectionId": "sec::benefit-indexation"},
        {"type": "section", "sectionIds": ["sec::premiums-and-charges", "sec::how-your-premium-is-calculated", "sec::what-is-the-premium"]}
      ]
    }
  ],
  "structuralGroundingRef": "structural_grounding.aia.v2.json"
}
```

### Phase 3 Output (final retrieval plans)
```json
[
  {
    "subQueryId": "SQ1",
    "retrievalPlan": {
      "filters": {"sectionIds": ["sec::trauma-cover", "sec::definitions"], "tableIds": ["tbl::trauma-events"]},
      "rowSelection": {"tableId": "tbl::trauma-events", "rows": ["Cancer", "Stroke"]},
      "pageHints": {
        "sec::trauma-cover": {"printedPages": [18, 19]},
        "sec::definitions": {"printedPages": [39, 40, 41, 42, 43]}
      }
    }
  },
  {
    "subQueryId": "SQ2",
    "retrievalPlan": {
      "filters": {"sectionIds": ["sec::benefit-indexation", "sec::premiums-and-charges", "sec::how-your-premium-is-calculated", "sec::what-is-the-premium"]},
      "pageHints": {
        "sec::benefit-indexation": {"printedPages": [22, 23]},
        "sec::how-your-premium-is-calculated": {"printedPages": [28]}
      }
    }
  }
]
```
