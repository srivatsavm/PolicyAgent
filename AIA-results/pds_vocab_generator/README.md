
# AI Search Vocabulary Generator (PDS → Policy Vocab)

This toolkit produces an **AI Search Policy Vocabulary JSON** from a **PDS JSON** file. Even though the PDS and vocab files are large, this generator is designed to:

✔ Parse ANY PDS JSON format (flat, nested, hierarchical)
✔ Extract concepts using an LLM
✔ Generate synonyms using an LLM
✔ Infer section mappings
✔ Produce vocabulary aligned to `aia_policy_vocab_ai_search_docs.v1.json`

## Usage
```
python generator.py AIA-life-insurance-pds.json output_vocab.json
```
