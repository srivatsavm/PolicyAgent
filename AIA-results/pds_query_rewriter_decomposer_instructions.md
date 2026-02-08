# Query Layer Instructions: Rewriter + Decomposer for PDS Retrieval

## Objective
Given a user question, produce a **retrieval plan** that targets the right PDS artefacts (sections, definitions, tables, formulas) and applies appropriate filters for Azure AI Search.

## Inputs
- User question text
- `pds_structure_contract.json`
- `pds_canonical_terms_and_synonyms.json`
- Azure AI Search index name: `policy-knowledge-v1`

## Output (strict JSON)
Return a JSON object with:
- `intent`: definition_lookup | benefit_schedule | calculation | eligibility | exclusions | navigation
- `detectedConcepts`: list of canonicalTerms and/or definition termIds
- `artefactTargets`: ordered list of types to retrieve: section | definition | table | formula | toc
- `filters`: optional filters by docId, type, sectionId, tableId, formulaId, termId
- `queries`: list of sub-queries: {text, typeBias, filters}
- `expectedEvidence`: always include pdfPages and printedPages in result selection

## Rewriter rules (brief)
1) Normalize user text.
2) Use `synonymMap` to map phrases → canonicalTerms / definition termIds / sectionIds.
3) Produce focused sub-queries using canonical terms and section titles.

## Decomposer rules (brief)
Split into multiple sub-queries when:
- multiple concepts are detected
- question asks for both definition and calculation
- question asks for schedule/amounts and explanation

## Artefact targeting heuristics
- Contains “define/meaning/what is” → include definition
- Contains “formula/calculate/how is/%/x” → include formula
- Contains “schedule/table/refund/payment period/months/$” → include table
- Otherwise include section (+ toc for navigation)

## Retrieval guidance
- Use hybrid retrieval (text + vector) over `allText` / `allTextVector`.
- Apply `type` filters when confident.
- Apply `sectionId` filters when concepts map strongly to specific sections.
- Retrieve top-k per type and merge results by confidence.

## Example plan (shape)
{
  "intent": "definition_lookup",
  "detectedConcepts": [{"kind":"canonicalTerm","value":"waiting_period"}],
  "artefactTargets": ["definition","section"],
  "filters": {"docId": "cmla-income-care-plus-2011-11", "type": ["definition","section"]},
  "queries": [
    {"text": "Waiting Period definition", "typeBias": "definition", "filters": {"type": "definition"}},
    {"text": "Waiting Period rules", "typeBias": "section", "filters": {"type": "section"}}
  ],
  "expectedEvidence": ["pdfPages","printedPages"]
}
