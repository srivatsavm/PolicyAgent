
import json, sys, openai
openai.api_key = "YOUR_KEY"
MODEL = "gpt-4.1"

# ----------------------------------
def ask(prompt):
    r = openai.ChatCompletion.create(model=MODEL, messages=[{"role":"user","content":prompt}])
    return r["choices"][0]["message"]["content"]

# ----------------------------------
def flatten_sections(node, out):
    if isinstance(node, dict):
        sec_id = node.get("sectionId")
        text = " ".join(str(v) for v in node.values() if isinstance(v, str))
        if sec_id:
            out.append((sec_id, text))
        for v in node.values(): flatten_sections(v, out)
    elif isinstance(node, list):
        for i in node: flatten_sections(i, out)

# ----------------------------------
def extract_concepts(pds):
    all_text = json.dumps(pds)
    prompt = f"Extract 20-40 insurance concepts from this PDS text. Return only JSON array.
{all_text[:6000]}"
    try: return json.loads(ask(prompt))
    except: return []

# ----------------------------------
def synonyms(term):
    prompt = f"Generate synonyms for '{term}', JSON array only."
    try: return json.loads(ask(prompt))
    except: return []

# ----------------------------------
def map_section(term, sections):
    joined = "
".join([f"[{s}] {t}" for s,t in sections])
    prompt = f"Match concept '{term}' to the best section. Return {{'sectionId':'x'}} only.
{joined[:6000]}"
    try: return json.loads(ask(prompt)).get("sectionId")
    except: return None

# ----------------------------------
def build(term, syns, sid):
    key = term.lower().replace(" ", "_")
    return {
        "recordType": "canonical_concept",
        "key": key,
        "display": term,
        "surfaceForms": syns,
        "canonicalTerm": key,
        "intentHint": "general",
        "sectionIds": [sid] if sid else [],
        "payload": {
            "canonicalTerm": key,
            "normalized": term.lower(),
            "sectionIds": [sid] if sid else [],
            "examples": syns
        },
        "searchText": " ".join([term] + syns)
    }

# ----------------------------------
def main():
    if len(sys.argv) < 3:
        print("Usage: python generator.py pds.json output.json"); return

    pds = json.load(open(sys.argv[1]))
    sections = []
    flatten_sections(pds, sections)

    concepts = extract_concepts(pds)
    vocab = []
    for c in concepts:
        syn = synonyms(c)
        sid = map_section(c, sections)
        vocab.append(build(c, syn, sid))

    out = {"value": vocab, "meta": {"sourcePDS": sys.argv[1]}}
    json.dump(out, open(sys.argv[2],"w"), indent=2)

if __name__ == "__main__": main()
