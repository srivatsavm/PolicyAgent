# Post-ETL Enhancement Screens — Design & Library Recommendations

> **Scope:** Detailed design for every screen the user should see after the indexing (ETL) pipeline completes for a PDS document. These screens enable reviewing, exploring, and editing the grounding artefacts that power document chat.

---

## Table of Contents

1. [Screen Overview & Navigation](#1-screen-overview--navigation)
2. [Screen 1: Post-Index Summary Dashboard](#2-screen-1-post-index-summary-dashboard)
3. [Screen 2: System Prompt Editor](#3-screen-2-system-prompt-editor)
4. [Screen 3: Section Dependency Graph](#4-screen-3-section-dependency-graph)
5. [Screen 4: Structural Grounding Explorer](#5-screen-4-structural-grounding-explorer)
6. [Screen 5: Vocabulary Grounding Explorer](#6-screen-5-vocabulary-grounding-explorer)
7. [Screen 6: AI Search Index Inspector](#7-screen-6-ai-search-index-inspector)
8. [Screen 7: Embedding Anchor Visualiser](#8-screen-7-embedding-anchor-visualiser)
9. [Screen 8: Synonym Map Manager](#9-screen-8-synonym-map-manager)
10. [Screen 9: Chat Prompt Template Gallery](#10-screen-9-chat-prompt-template-gallery)
11. [React Library Recommendations (Summary Table)](#11-react-library-recommendations-summary-table)
12. [New Routes & Navigation Structure](#12-new-routes--navigation-structure)
13. [Backend API Endpoints Needed](#13-backend-api-endpoints-needed)
14. [New Frontend Files](#14-new-frontend-files)
15. [NPM Packages to Install](#15-npm-packages-to-install)
16. [Implementation Checklist](#16-implementation-checklist)

---

## 1. Screen Overview & Navigation

After the ETL pipeline completes, the user can navigate to any of these screens from the document's detail page. Each screen focuses on one artefact or concern:

```
┌────────────────────────────────────────────────────────────────────────────┐
│  Document: "AIA Life Insurance PDS"                                        │
│  Status: ✅ Indexed | Last indexed: 2026-02-08 10:34 AM                    │
├────────────────────────────────────────────────────────────────────────────┤
│  TABS / NAV:                                                               │
│  [📋 Summary] [✏️ System Prompt] [🔗 Dependencies] [🏗️ Structural]         │
│  [📖 Vocabulary] [🔍 Search Index] [📍 Embeddings] [🔄 Synonyms]           │
├────────────────────────────────────────────────────────────────────────────┤
│                                                                            │
│                     (Selected tab content renders here)                     │
│                                                                            │
└────────────────────────────────────────────────────────────────────────────┘
```

### Entry Point

From `DocumentViewer.tsx`, after indexing completes, show a "View Grounding" dropdown button that links to these tabs:

```tsx
// DocumentViewer.tsx — after IndexButton
<DropdownMenu>
  <DropdownTrigger>
    <button className="btn-secondary">
      <Eye size={16} /> View Grounding ▾
    </button>
  </DropdownTrigger>
  <DropdownContent>
    <DropdownItem to={`/grounding/${docId}/summary`}>📋 Summary</DropdownItem>
    <DropdownItem to={`/grounding/${docId}/prompt`}>✏️ System Prompt</DropdownItem>
    <DropdownItem to={`/grounding/${docId}/dependencies`}>🔗 Dependencies</DropdownItem>
    <DropdownItem to={`/grounding/${docId}/structural`}>🏗️ Structural</DropdownItem>
    <DropdownItem to={`/grounding/${docId}/vocabulary`}>📖 Vocabulary</DropdownItem>
    <DropdownItem to={`/grounding/${docId}/search-index`}>🔍 Search Index</DropdownItem>
    <DropdownItem to={`/grounding/${docId}/embeddings`}>📍 Embeddings</DropdownItem>
    <DropdownItem to={`/grounding/${docId}/synonyms`}>🔄 Synonyms</DropdownItem>
  </DropdownContent>
</DropdownMenu>
```

---

## 2. Screen 1: Post-Index Summary Dashboard

### Purpose

A single-page overview of everything the ETL pipeline produced for this PDS. Shows stats, health checks, and links to each artefact screen.

### Layout

```
┌──────────────────────────────────────────────────────────────────────────┐
│  📋 Indexing Summary — AIA Life Insurance PDS                             │
├──────────────────────────────────────────────────────────────────────────┤
│                                                                          │
│  ┌─── Artefact Stats ───┐  ┌─── Index Stats ──────────┐                 │
│  │ Sections:     58      │  │ Knowledge docs:   142     │                │
│  │ Tables:        4      │  │ Vocab docs:        182    │                │
│  │ Definitions:  38      │  │ Embedding anchors:  47    │                │
│  │ Formulas:      2      │  │ Index date: 2026-02-08    │                │
│  │ Toc entries:  58      │  │ Latency: 34.2s            │                │
│  └───────────────────────┘  └───────────────────────────┘                │
│                                                                          │
│  ┌─── Artefact Health ──────────────────────────────────────────┐        │
│  │                                                               │       │
│  │  ✅ Structural Grounding  (58 sections, 4 tables)     [View]  │       │
│  │  ✅ Vocabulary Grounding  (88 terms, 38 definitions)  [View]  │       │
│  │  ✅ Vocabulary Micro      (57 synonyms, 35 entities)  [View]  │       │
│  │  ✅ Section Dependency Graph  (58 nodes, 72 edges)    [View]  │       │
│  │  ✅ Chat System Prompt    (2,340 tokens)              [Edit]  │       │
│  │  ✅ Knowledge Index       (142 docs in AI Search)     [View]  │       │
│  │  ✅ Vocab Index           (182 docs in AI Search)     [View]  │       │
│  │  ✅ Embedding Anchors     (47 vectors generated)      [View]  │       │
│  │                                                               │       │
│  └───────────────────────────────────────────────────────────────┘        │
│                                                                          │
│  ┌─── Quick Actions ────────────────────────────────────────────┐        │
│  │  [🔄 Re-Index]  [✏️ Edit Prompt]  [💬 Open Chat]             │        │
│  └───────────────────────────────────────────────────────────────┘        │
└──────────────────────────────────────────────────────────────────────────┘
```

### Libraries

| Concern | Library | Why |
|---------|---------|-----|
| Stat cards | **Tailwind CSS** + custom components | Already using utility CSS approach, no extra lib needed |
| Progress bars | `lucide-react` icons + HTML `<progress>` | Keep it lightweight |

---

## 3. Screen 2: System Prompt Editor

### Purpose

View and **edit** the auto-generated system prompt (chat prompt template) for this PDS. The system prompt is generated during ETL and stored in Cosmos DB. Users should be able to tweak it per PDS.

### Library Recommendation: `@monaco-editor/react`

**Why Monaco over alternatives:**

| Library | Weekly Downloads | Best For | Recommendation |
|---------|-----------------|----------|----------------|
| **`@monaco-editor/react`** | ~3M | Rich text/code editing, multi-language, VS Code UX | **Recommended** — richest feature set, great for structured text editing |
| `@uiw/react-codemirror` | ~1.7M | Lightweight code editing, many themes | Good alternative if Monaco is too heavy |
| `react-textarea-autosize` | ~2M | Simple text areas | Too simple for structured prompt editing |
| `lexical` (Meta) | ~300K | Rich text, CMS-style editing | Overkill — prompt is plain text, not rich text |
| `tiptap` | ~200K | Collaborative rich text editing | Overkill for this use case |

**Verdict: `@monaco-editor/react`** — provides syntax highlighting for the template variables, word wrap, minimap for long prompts, diff view for showing changes vs. the auto-generated version, and a familiar VS Code editing experience.

### Layout

```
┌──────────────────────────────────────────────────────────────────────────────┐
│  ✏️ System Prompt Editor — AIA Life Insurance PDS                             │
├──────────────────────────────────────────────────────────────────────────────┤
│                                                                              │
│  ┌─── Metadata ─────────────────────────────────────────────────┐            │
│  │  Generated: 2026-02-08 10:34 AM                               │           │
│  │  Token count: 2,340 (estimated)                               │           │
│  │  Last edited: Never (auto-generated)                          │           │
│  │  Model target: gpt-4.1                                        │           │
│  └───────────────────────────────────────────────────────────────┘            │
│                                                                              │
│  ┌─── Toolbar ──────────────────────────────────────────────────┐            │
│  │ [💾 Save] [↩️ Reset to Generated] [📊 Compare (Diff)] [📋 Copy] │        │
│  │ Theme: [Light ▾] │ Word Wrap: [On ▾] │ Font: [14px ▾]        │           │
│  └───────────────────────────────────────────────────────────────┘            │
│                                                                              │
│  ┌───────────────────────────────────────────────────────────────────────┐   │
│  │                                                                       │   │
│  │  You are an expert insurance policy assistant for the                  │   │
│  │  "AIA Life Insurance" Product Disclosure Statement (PDS).             │   │
│  │                                                                       │   │
│  │  DOCUMENT CONTEXT:                                                    │   │
│  │  - Product: AIA Life Insurance                                        │   │
│  │  - Issuer: AIA Australia Limited (ABN 79 004 837 861)                 │   │
│  │  - Covers: Life Cover, TPD Cover, Trauma Cover                       │   │
│  │  - Total sections: 58                                                 │   │
│  │  - Total definitions: 38                                              │   │
│  │  - Total tables: 4                                                    │   │
│  │                                                                       │   │
│  │  INSTRUCTIONS:                                                        │   │
│  │  1. Answer questions ONLY from the retrieved PDS context              │   │
│  │  2. Cite page numbers in [p##] format for every factual claim         │   │
│  │  3. When tables are relevant, present the specific rows               │   │
│  │  4. When definitions apply, quote them precisely                      │   │
│  │  5. If information is not found in context, say so explicitly         │   │
│  │  ...                                                                  │   │
│  │                                                                       │   │
│  │  ░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░ minimap     │   │
│  │                                                                       │   │
│  └───────────────────────────────────────────────────────────────────────┘   │
│                                                                              │
│  ┌─── Token Estimate ───┐  ┌─── Template Variables ──────────────────┐      │
│  │ Current: 2,340 tokens │  │ {{PRODUCT_NAME}}  {{ISSUER}}           │      │
│  │ Max recommended: 4000 │  │ {{SECTION_COUNT}}  {{TABLE_COUNT}}     │      │
│  │ ██████████░░░ 58.5%   │  │ {{DEFINITION_COUNT}} {{BENEFIT_NAMES}} │      │
│  └───────────────────────┘  └────────────────────────────────────────┘      │
│                                                                              │
└──────────────────────────────────────────────────────────────────────────────┘
```

### Key Features

1. **Monaco Editor** with `defaultLanguage="markdown"` and custom token highlighting for `{{TEMPLATE_VARS}}`
2. **Diff Mode** using Monaco's `DiffEditor` — shows current (edited) vs auto-generated version
3. **Token Counter** — real-time estimate using `tiktoken` (or a simpler ~4 chars/token heuristic)
4. **Save** — calls `PUT /api/grounding/{docId}/chat_prompt` to update in Cosmos
5. **Reset** — reverts to the auto-generated version stored during ETL

### Monaco Configuration

```tsx
import Editor, { DiffEditor } from '@monaco-editor/react';

function SystemPromptEditor({ docId }: { docId: string }) {
  const [prompt, setPrompt] = useState('');
  const [originalPrompt, setOriginalPrompt] = useState('');
  const [showDiff, setShowDiff] = useState(false);
  const [isDirty, setIsDirty] = useState(false);

  // Load prompt from API
  useEffect(() => {
    fetchChatPrompt(docId).then(data => {
      setPrompt(data.userEdited || data.autoGenerated);
      setOriginalPrompt(data.autoGenerated);
    });
  }, [docId]);

  const tokenEstimate = Math.ceil(prompt.length / 4);

  return (
    <div className="prompt-editor-container">
      <div className="prompt-toolbar">
        <button onClick={handleSave} disabled={!isDirty}>💾 Save</button>
        <button onClick={() => setPrompt(originalPrompt)}>↩️ Reset</button>
        <button onClick={() => setShowDiff(!showDiff)}>
          📊 {showDiff ? 'Editor' : 'Compare'}
        </button>
      </div>

      {showDiff ? (
        <DiffEditor
          height="600px"
          language="markdown"
          original={originalPrompt}
          modified={prompt}
          theme="vs-dark"
          options={{
            readOnly: false,
            renderSideBySide: true,
            wordWrap: 'on'
          }}
        />
      ) : (
        <Editor
          height="600px"
          defaultLanguage="markdown"
          value={prompt}
          onChange={(value) => {
            setPrompt(value || '');
            setIsDirty(value !== originalPrompt);
          }}
          theme="vs-dark"
          options={{
            minimap: { enabled: true },
            wordWrap: 'on',
            fontSize: 14,
            lineNumbers: 'on',
            scrollBeyondLastLine: false,
            automaticLayout: true,
          }}
        />
      )}

      <div className="prompt-footer">
        <span className={tokenEstimate > 4000 ? 'warning' : ''}>
          Tokens: {tokenEstimate.toLocaleString()} / 4,000 recommended max
        </span>
      </div>
    </div>
  );
}
```

---

## 4. Screen 3: Section Dependency Graph

### Purpose

Visualise the **Section Dependency Graph** artefact — showing how sections, tables, formulas, and definitions are connected. This helps users understand the document structure and verify cross-references.

### Library Recommendation: `@xyflow/react` (React Flow v12)

**Why React Flow:**

| Library | Weekly Downloads | Rendering | Interactive | Custom Nodes | Recommendation |
|---------|-----------------|-----------|------------|--------------|----------------|
| **`@xyflow/react`** (React Flow v12) | ~1.4M | SVG/HTML | Zoom, Pan, Select | Full custom | **Recommended** — richest graph editor, custom node types for sections/tables/defs |
| `react-force-graph-2d` | ~145K | Canvas | Force-directed | Limited | Good for large free-form graphs, but less structured |
| `d3-force` + custom React | — | SVG | Manual | Full | Maximum control but heavy implementation |
| `vis-network` | ~100K | Canvas | Force-directed | Moderate | Decent but less React-native |
| `@antv/g6` | ~50K | Canvas | Various layouts | Full | Powerful but complex API |

**Verdict: `@xyflow/react`** — the gold standard for React graph visualisation. Supports custom nodes (different shapes for sections, tables, formulas, definitions), edge labels, minimap, controls, auto-layout, and is actively maintained (v12 is the latest under `@xyflow/react`).

### Graph Data Model

Transform the `SectionDependencyGraph` into React Flow nodes and edges:

```typescript
// Transform SectionDependencyGraph → React Flow data

interface DependencyNode {
  id: string;
  type: 'section' | 'table' | 'formula' | 'definition';
  data: {
    label: string;
    sectionId?: string;
    pages?: number[];
    level?: number;         // For hierarchy layout
    childCount?: number;
    linkedTableCount?: number;
    linkedFormulaCount?: number;
    linkedTermCount?: number;
  };
  position: { x: number; y: number };
}

interface DependencyEdge {
  id: string;
  source: string;
  target: string;
  type: 'parent-child' | 'references-table' | 'references-formula' | 'references-term';
  animated?: boolean;
  style?: { stroke: string };
  label?: string;
}

function transformToReactFlow(depGraph: SectionDependencyGraph): { nodes: Node[]; edges: Edge[] } {
  const nodes: Node[] = [];
  const edges: Edge[] = [];

  // Add section nodes
  depGraph.sections.forEach(section => {
    nodes.push({
      id: section.sectionId,
      type: 'sectionNode',  // Custom node type
      data: { label: section.title, level: section.level, pages: section.pages },
      position: { x: 0, y: 0 },  // dagre will auto-layout
    });

    // Parent-child edges
    if (section.parentSectionId) {
      edges.push({
        id: `e-${section.parentSectionId}-${section.sectionId}`,
        source: section.parentSectionId,
        target: section.sectionId,
        type: 'smoothstep',
        style: { stroke: '#6366f1' },
      });
    }

    // Section → Table edges
    section.linkedTableIds?.forEach(tableId => {
      if (!nodes.find(n => n.id === tableId)) {
        nodes.push({
          id: tableId,
          type: 'tableNode',
          data: { label: tableId.replace('tbl::', ''), type: 'table' },
          position: { x: 0, y: 0 },
        });
      }
      edges.push({
        id: `e-${section.sectionId}-${tableId}`,
        source: section.sectionId,
        target: tableId,
        type: 'default',
        animated: true,
        style: { stroke: '#f59e0b' },
        label: 'table',
      });
    });

    // Section → Formula edges
    section.linkedFormulaIds?.forEach(formulaId => {
      if (!nodes.find(n => n.id === formulaId)) {
        nodes.push({
          id: formulaId,
          type: 'formulaNode',
          data: { label: formulaId.replace('fml::', ''), type: 'formula' },
          position: { x: 0, y: 0 },
        });
      }
      edges.push({
        id: `e-${section.sectionId}-${formulaId}`,
        source: section.sectionId,
        target: formulaId,
        type: 'default',
        animated: true,
        style: { stroke: '#10b981' },
        label: 'formula',
      });
    });

    // Section → Definition edges
    section.linkedTermIds?.forEach(termId => {
      if (!nodes.find(n => n.id === termId)) {
        nodes.push({
          id: termId,
          type: 'definitionNode',
          data: { label: termId.replace('term::', ''), type: 'definition' },
          position: { x: 0, y: 0 },
        });
      }
      edges.push({
        id: `e-${section.sectionId}-${termId}`,
        source: section.sectionId,
        target: termId,
        type: 'default',
        style: { stroke: '#8b5cf6', strokeDasharray: '5,5' },
        label: 'def',
      });
    });
  });

  // Auto-layout with dagre
  return applyDagreLayout(nodes, edges);
}
```

### Auto-Layout with Dagre

Use `@dagrejs/dagre` for hierarchical layout:

```typescript
import Dagre from '@dagrejs/dagre';

function applyDagreLayout(nodes: Node[], edges: Edge[]) {
  const g = new Dagre.graphlib.Graph().setDefaultEdgeLabel(() => ({}));
  g.setGraph({ rankdir: 'TB', nodesep: 80, ranksep: 100, edgesep: 20 });

  nodes.forEach(node => {
    const width = node.type === 'sectionNode' ? 280 : 180;
    const height = node.type === 'sectionNode' ? 80 : 60;
    g.setNode(node.id, { width, height });
  });

  edges.forEach(edge => g.setEdge(edge.source, edge.target));
  Dagre.layout(g);

  return {
    nodes: nodes.map(node => {
      const { x, y } = g.node(node.id);
      return { ...node, position: { x, y } };
    }),
    edges,
  };
}
```

### Custom Node Components

```tsx
// SectionNode — larger, coloured by level
function SectionNode({ data }: { data: any }) {
  const levelColors = ['#3b82f6', '#6366f1', '#8b5cf6', '#a78bfa'];
  return (
    <div className="section-node" style={{ borderColor: levelColors[data.level - 1] || '#94a3b8' }}>
      <div className="node-header">
        <FileText size={14} /> Section (L{data.level})
      </div>
      <div className="node-title">{data.label}</div>
      {data.pages && <div className="node-pages">p{data.pages.join(',')}</div>}
      <Handle type="target" position={Position.Top} />
      <Handle type="source" position={Position.Bottom} />
    </div>
  );
}

// TableNode — amber coloured
function TableNode({ data }: { data: any }) {
  return (
    <div className="table-node">
      <div className="node-header"><Table2 size={14} /> Table</div>
      <div className="node-title">{data.label}</div>
      <Handle type="target" position={Position.Top} />
    </div>
  );
}

// FormulaNode — green
function FormulaNode({ data }: { data: any }) {
  return (
    <div className="formula-node">
      <div className="node-header"><Calculator size={14} /> Formula</div>
      <div className="node-title">{data.label}</div>
      <Handle type="target" position={Position.Top} />
    </div>
  );
}

// DefinitionNode — purple, dashed border
function DefinitionNode({ data }: { data: any }) {
  return (
    <div className="definition-node">
      <div className="node-header"><BookOpen size={14} /> Definition</div>
      <div className="node-title">{data.label}</div>
      <Handle type="target" position={Position.Top} />
    </div>
  );
}
```

### Layout

```
┌──────────────────────────────────────────────────────────────────────────┐
│  🔗 Section Dependency Graph — AIA Life Insurance PDS                     │
├──────────────────────────────────────────────────────────────────────────┤
│                                                                          │
│  ┌─── Toolbar ───────────────────────────────────────────────────────┐   │
│  │ Layout: [Hierarchical ▾] [Horizontal ▾]  Filter: [All ▾]         │   │
│  │ [🔍 Search node...] [📥 Export PNG] [↻ Reset View]               │   │
│  └───────────────────────────────────────────────────────────────────┘   │
│                                                                          │
│  ┌───────────────────────────────────────────────────────────────────┐   │
│  │                                                                   │   │
│  │   ┌─────────────────┐                                             │   │
│  │   │ Life Insurance   │ (L1 section)                               │   │
│  │   │ Overview    p7-9 │                                            │   │
│  │   └───────┬──────────┘                                            │   │
│  │       ┌───┴───────────┐                                           │   │
│  │   ┌───▼───────┐  ┌───▼──────────┐                                │   │
│  │   │ Life Cover │  │ Trauma Cover  │ (L2 sections)                 │   │
│  │   │ p10-11     │  │ p18-21        │                               │   │
│  │   └────────────┘  └──────┬────────┘                               │   │
│  │                      ┌───┴───┐                                    │   │
│  │                  ┌───▼───┐ ┌─▼──────────┐                         │   │
│  │                  │ 📊     │ │ 📗 Cancer   │                        │   │
│  │                  │ Trauma │ │ (definition) │                       │   │
│  │                  │ Events │ └─────────────┘                        │   │
│  │                  │ table  │                                        │   │
│  │                  └────────┘                                        │   │
│  │                                                                   │   │
│  │  ┌──────────┐  Legend:                                            │   │
│  │  │ MiniMap  │  ━━ parent-child  ═══ table  --- definition        │   │
│  │  └──────────┘                                                     │   │
│  └───────────────────────────────────────────────────────────────────┘   │
│                                                                          │
│  ┌─── Node Detail Panel (click node to show) ────────────────────────┐  │
│  │ Section: Trauma cover                                              │  │
│  │ ID: sec::trauma-cover                                              │  │
│  │ Level: 2 | Pages: 18-21 | Children: 3                             │  │
│  │ Linked tables: tbl::trauma-events                                  │  │
│  │ Linked definitions: term::cancer, term::stroke, term::paraplegia   │  │
│  │ [View in Document] [View in Structural Grounding]                  │  │
│  └────────────────────────────────────────────────────────────────────┘  │
└──────────────────────────────────────────────────────────────────────────┘
```

---

## 5. Screen 4: Structural Grounding Explorer

### Purpose

Browse and inspect the **Structural Grounding** artefact — the hierarchy of sections, their routing signals (canonical terms, keywords, guide hints), and cross-references.

### Library Recommendation: Tree view with expandable rows

| Library | Best For | Recommendation |
|---------|----------|----------------|
| **`@tanstack/react-table`** | Expandable table with sub-rows | **Recommended** — already using TanStack in the project (React Query) |
| Custom tree component + `lucide-react` | Lightweight tree | Good fallback |
| `react-arborist` | Full tree widget | Good for file-tree style but may be overkill |

**Verdict:** Use `@tanstack/react-table` (v8) for a table-tree hybrid — sections as expandable rows with children nested underneath. Each row shows routing signals in a detail popup.

### Layout

```
┌──────────────────────────────────────────────────────────────────────────────┐
│  🏗️ Structural Grounding — AIA Life Insurance PDS                            │
├──────────────────────────────────────────────────────────────────────────────┤
│                                                                              │
│  ┌─── Stats ─────────────────────────────────────────────────────┐           │
│  │ Sections: 58 │ Tables: 4 │ Definitions: 38 │ Max depth: 3     │          │
│  └───────────────────────────────────────────────────────────────┘           │
│                                                                              │
│  ┌─── Filter ────────────────────────────────────────────────────┐           │
│  │ [🔍 Search sections...] Level: [All ▾] Has tables: [Any ▾]   │           │
│  └───────────────────────────────────────────────────────────────┘           │
│                                                                              │
│  ┌─── Section Tree ──────────────────────────────────────────────────────┐   │
│  │                                                                       │   │
│  │ ▸ How this PDS works                    L1  p2    0 tables  0 terms   │   │
│  │ ▸ Who issues your policy?               L1  p2    0 tables  2 terms   │   │
│  │ ▸ Issuing cover                         L1  p3    0 tables  5 terms   │   │
│  │ ▾ What you're covered for               L1  p10   2 tables  12 terms  │   │
│  │   ├─ Main benefit - Life cover          L2  p10   0 tables  4 terms   │   │
│  │   ├─ Life Events Increases benefit      L2  p12   1 table   3 terms   │   │
│  │   ├─ TPD cover                          L2  p14   1 table   6 terms   │   │
│  │   └─ Trauma cover                       L2  p18   1 table   8 terms   │   │
│  │     ├─ Trauma events                    L3  p20   1 table   15 terms  │   │
│  │     └─ When we won't pay                L3  p22   0 tables  3 terms   │   │
│  │ ▸ Additional cover options              L1  p24   0 tables  4 terms   │   │
│  │ ...                                                                   │   │
│  └───────────────────────────────────────────────────────────────────────┘   │
│                                                                              │
│  ┌─── Section Detail (selected: Trauma cover) ──────────────────────────┐   │
│  │                                                                       │   │
│  │  Section ID: sec::trauma-cover                                        │   │
│  │  Path: What you're covered for > Trauma cover                         │   │
│  │  Pages: 18-21 (printed)                                               │   │
│  │                                                                       │   │
│  │  Routing Signals:                                                     │   │
│  │  ┌─── Canonical Terms ────┐  ┌─── Keywords ──────────────────────┐   │   │
│  │  │ trauma_cover            │  │ trauma, injury, covered event,    │   │   │
│  │  │ trauma_benefit          │  │ insured event, partial benefit,   │   │   │
│  │  │ specific_injuries       │  │ lump sum, sum insured             │   │   │
│  │  └─────────────────────────┘  └───────────────────────────────────┘   │   │
│  │                                                                       │   │
│  │  Guide Hints:                                                         │   │
│  │  • "Use for questions about what events are covered under trauma"     │   │
│  │  • "Use for questions about partial benefit payments"                 │   │
│  │                                                                       │   │
│  │  Cross-references:                                                    │   │
│  │  • Table: tbl::trauma-events (Trauma Events table)                    │   │
│  │  • Definitions: term::cancer, term::stroke, term::paraplegia, ...     │   │
│  │                                                                       │   │
│  └───────────────────────────────────────────────────────────────────────┘   │
│                                                                              │
└──────────────────────────────────────────────────────────────────────────────┘
```

---

## 6. Screen 5: Vocabulary Grounding Explorer

### Purpose

Browse the full **Vocabulary Grounding** artefact — canonical terms, definition terms, table catalogue, embedding anchors, and synonym mappings. Includes both the full vocabulary and the micro (compact) version.

### Library Recommendation

| Concern | Library | Why |
|---------|---------|-----|
| Term list / filtering | `@tanstack/react-table` | Sortable, filterable tables for term lists |
| JSON tree viewer (raw mode) | **`react-json-view-lite`** | Lightweight read-only JSON tree — 3KB gzipped, for viewing raw artefact JSON |
| Tab navigation | Custom tabs (or `headlessui`) | Already using custom components |

**For raw JSON inspection:** `react-json-view-lite` is the lightweight choice (~3KB). For richer interactive exploration, consider `@microlink/react-json-view` or the original `react-json-view`.

### Layout

```
┌──────────────────────────────────────────────────────────────────────────────┐
│  📖 Vocabulary Grounding — AIA Life Insurance PDS                             │
├──────────────────────────────────────────────────────────────────────────────┤
│                                                                              │
│  Tabs: [Canonical Terms] [Definitions] [Table Catalogue] [Synonyms] [Raw]    │
│                                                                              │
│  ══════════════════════════════════════════════════════════════════════════   │
│  TAB: Canonical Terms  (88 terms)                                            │
│  ──────────────────────────────────────────────────────────────────────────   │
│                                                                              │
│  [🔍 Search terms...]   Sort: [A-Z ▾]   Group by: [Section ▾]               │
│                                                                              │
│  ┌──────────────────────────────────────────────────────────────────────┐    │
│  │ Term                    │ Mapped Sections                  │ Count   │    │
│  │─────────────────────────│────────────────────────────────  │─────────│    │
│  │ application_form        │ sec::application-process, ...    │ 2       │    │
│  │ benefit_indexation      │ sec::benefit-indexation           │ 1       │    │
│  │ commission              │ sec::disclosure-of-remuneration  │ 2       │    │
│  │ cooling_off_period      │ sec::cooling-off-period           │ 2       │    │
│  │ funeral_advance_benefit │ sec::main-benefit-life-cover     │ 2       │    │
│  │ life_cover              │ sec::life-insurance-overview, .. │ 4       │    │
│  │ ...                                                                  │    │
│  └──────────────────────────────────────────────────────────────────────┘    │
│                                                                              │
│  ══════════════════════════════════════════════════════════════════════════   │
│  TAB: Definitions  (38 terms)                                                │
│  ──────────────────────────────────────────────────────────────────────────   │
│                                                                              │
│  ┌──────────────────────────────────────────────────────────────────────┐    │
│  │ Term        │ Aliases                │ Section              │ Pages   │   │
│  │─────────────│────────────────────────│──────────────────────│─────────│   │
│  │ Cancer      │ melanoma, carcinoma    │ sec::definitions     │ 39      │   │
│  │ Stroke      │ CVA                    │ sec::definitions     │ 40      │   │
│  │ Paraplegia  │ —                      │ sec::definitions     │ 40      │   │
│  │ ...                                                                  │   │
│  └──────────────────────────────────────────────────────────────────────┘    │
│                                                                              │
│  ══════════════════════════════════════════════════════════════════════════   │
│  TAB: Table Catalogue  (4 tables)                                            │
│  ──────────────────────────────────────────────────────────────────────────   │
│                                                                              │
│  ┌──────────────────────────────────────────────────────────────────────┐    │
│  │ Table ID                          │ Title                  │ Rows    │   │
│  │───────────────────────────────────│────────────────────────│─────────│   │
│  │ tbl::trauma-events                │ Trauma Events          │ 35      │   │
│  │ tbl::specific-injuries            │ Specific Injuries      │ 8       │   │
│  │ tbl::premium-rates                │ Premium Rate Factors   │ 12      │   │
│  │ tbl::life-events                  │ Life Events Increases  │ 6       │   │
│  │                                                                      │   │
│  │ ▾ tbl::trauma-events (expand to see entities)                        │   │
│  │   Cancer | Heart Attack | Stroke | Paraplegia | Blindness | ...      │   │
│  └──────────────────────────────────────────────────────────────────────┘    │
│                                                                              │
│  ══════════════════════════════════════════════════════════════════════════   │
│  TAB: Raw JSON                                                               │
│  ──────────────────────────────────────────────────────────────────────────   │
│                                                                              │
│  ┌──────────────────────────────────────────────────────────────────────┐    │
│  │ {                                                                    │    │
│  │   "type": "vocabulary_grounding_micro",                              │    │
│  │   "meta": { ... },                                                   │    │
│  │ ▸ "data": {                                                          │    │
│  │     "benefit_names": [...],                                          │    │
│  │   ▸ "canonical_terms": [...],                                        │    │
│  │   ▸ "definition_terms": [...],                                       │    │
│  │   ▸ "tables": [...],                                                 │    │
│  │   ▸ "synonym_map": {...},                                            │    │
│  │   }                                                                  │    │
│  │ }                                                                    │    │
│  └──────────────────────────────────────────────────────────────────────┘    │
│                                                                              │
└──────────────────────────────────────────────────────────────────────────────┘
```

---

## 7. Screen 6: AI Search Index Inspector

### Purpose

View the documents that were pushed to `policy-knowledge-v1` and `policy-vocab-v1` during ETL. Lets users verify the index contents, run sample queries, and see document counts by type.

### Layout

```
┌──────────────────────────────────────────────────────────────────────────────┐
│  🔍 AI Search Index Inspector — AIA Life Insurance PDS                        │
├──────────────────────────────────────────────────────────────────────────────┤
│                                                                              │
│  Index: [policy-knowledge-v1 ▾]                                              │
│                                                                              │
│  ┌─── Document Count by Type ──────────────────────────────────────────┐    │
│  │                                                                      │    │
│  │  section ████████████████████████████████████████  58  (40.8%)       │    │
│  │  definition ██████████████████████████  38  (26.8%)                  │    │
│  │  table ██████████████████████████████  35  (24.6%)                   │    │
│  │  formula ██  2  (1.4%)                                               │    │
│  │  toc ████████  9  (6.3%)                                             │    │
│  │                                                     Total: 142       │    │
│  └──────────────────────────────────────────────────────────────────────┘    │
│                                                                              │
│  ┌─── Sample Documents ─────────────────────────────────────────────────┐   │
│  │ Filter: [All types ▾] [🔍 Search within index...]                    │   │
│  │                                                                       │   │
│  │ ID                           │ Type       │ Title             │ Pages │   │
│  │──────────────────────────────│────────────│───────────────────│───────│   │
│  │ cmla..::sec::trauma-cover    │ section    │ Trauma cover      │ 18-21 │   │
│  │ cmla..::tbl::trauma-events   │ table      │ Trauma Events     │ 20    │   │
│  │ cmla..::term::cancer         │ definition │ Cancer            │ 39    │   │
│  │ cmla..::fml::premium-calc    │ formula    │ Premium Calc      │ 30    │   │
│  │ ...                                                                   │   │
│  └───────────────────────────────────────────────────────────────────────┘   │
│                                                                              │
│  ┌─── Test Query ───────────────────────────────────────────────────────┐   │
│  │ [Type a test query to search this index...]                [Search]  │   │
│  │                                                                       │   │
│  │ Results:                                                              │   │
│  │  1. section: "Trauma cover" (score: 0.94)                             │   │
│  │  2. table: "Trauma Events" (score: 0.91)                              │   │
│  │  3. definition: "Cancer" (score: 0.88)                                │   │
│  │  ...                                                                  │   │
│  └───────────────────────────────────────────────────────────────────────┘   │
│                                                                              │
└──────────────────────────────────────────────────────────────────────────────┘
```

### Backend Required

New endpoint: `GET /api/search/{indexName}/browse?docId={docId}&type={type}&top=50`
New endpoint: `POST /api/search/{indexName}/query` — pass-through to AI Search for test queries.

---

## 8. Screen 7: Embedding Anchor Visualiser

### Purpose

Visualise the **embedding anchors** from the vocabulary grounding — showing the policy-specific concepts that have pre-computed vector embeddings for semantic matching.

### Library Recommendation: `react-force-graph-2d`

**Why:** Embedding anchors are best visualised as a force-directed cluster graph where semantically similar anchors cluster together. `react-force-graph-2d` renders this efficiently even with hundreds of nodes.

**Alternative:** For 3D, use `react-force-graph-3d` from the same family.

### Layout

```
┌──────────────────────────────────────────────────────────────────────────────┐
│  📍 Embedding Anchors — AIA Life Insurance PDS                                │
├──────────────────────────────────────────────────────────────────────────────┤
│                                                                              │
│  47 embedding anchors │ Dimensions: 3072 (text-embedding-3-large)            │
│                                                                              │
│  ┌─── Cluster Visualisation (2D projection via UMAP/t-SNE on server) ───┐   │
│  │                                                                       │   │
│  │           ● Cancer                                                    │   │
│  │         ● Heart Attack    ● Stroke                                    │   │
│  │       ● Paraplegia                                                    │   │
│  │                      ● Blindness                                      │   │
│  │    (trauma cluster)                                                   │   │
│  │                                                                       │   │
│  │                           ● Waiting Period                            │   │
│  │                         ● Premium     ● Policy Schedule               │   │
│  │                      ● Sum Insured                                    │   │
│  │                    (policy terms cluster)                              │   │
│  │                                                                       │   │
│  │              ● TPD  ● Life Cover                                      │   │
│  │           ● Trauma Cover                                              │   │
│  │        (benefit cluster)                                              │   │
│  │                                                                       │   │
│  └───────────────────────────────────────────────────────────────────────┘   │
│                                                                              │
│  ┌─── Anchor List ──────────────────────────────────────────────────────┐   │
│  │ [🔍 Search...]                                                        │   │
│  │                                                                       │   │
│  │ Label              │ Canonical Term    │ Type              │ Sections  │   │
│  │────────────────────│───────────────────│───────────────────│──────────│   │
│  │ Cancer             │ cancer            │ definition_term   │ 2        │   │
│  │ Heart Attack       │ heart_attack      │ definition_term   │ 2        │   │
│  │ Waiting Period     │ waiting_period    │ canonical_concept │ 3        │   │
│  │ Life Cover         │ life_cover        │ benefit_name      │ 4        │   │
│  │ ...                                                                   │   │
│  └───────────────────────────────────────────────────────────────────────┘   │
│                                                                              │
│  ┌─── Similarity Test ──────────────────────────────────────────────────┐   │
│  │ Enter a term and find the nearest embedding anchors:                  │   │
│  │ [melanoma________________]                              [Find Nearest] │   │
│  │                                                                       │   │
│  │ Nearest anchors:                                                      │   │
│  │  1. Cancer (similarity: 0.89)                                         │   │
│  │  2. Heart Attack (similarity: 0.42)                                   │   │
│  │  3. Stroke (similarity: 0.38)                                         │   │
│  └───────────────────────────────────────────────────────────────────────┘   │
│                                                                              │
└──────────────────────────────────────────────────────────────────────────────┘
```

### Implementation Notes

- **2D projection:** The backend should compute a 2D projection (UMAP or t-SNE) of the 3072-dim vectors and store the `[x, y]` coords alongside each anchor in Cosmos during ETL.
- **Force graph:** Use `react-force-graph-2d` with nodes coloured by type (definition=purple, canonical=blue, benefit=green) and edges between anchors that share a section.
- **Similarity test:** Frontend calls `POST /api/embeddings/nearest?docId={docId}&query={term}&top=5` — backend generates embedding for the query term and does cosine similarity against stored anchors.

---

## 9. Screen 8: Synonym Map Manager

### Purpose

View and **edit** the synonym mappings — the user→canonical term dictionary that powers Tier 1 exact-match resolution in the Query Rewriter. Users should be able to add custom synonyms.

### Library Recommendation

| Concern | Library | Why |
|---------|---------|-----|
| Editable table | **`@tanstack/react-table`** + inline editing | Already in the project, rich sorting/filtering |
| Inline edit cells | Custom `<input>` on click | Simple, no extra dep needed |
| Tag input for aliases | **`react-tag-input-component`** | Lightweight tag input for adding multiple synonyms per key |

### Layout

```
┌──────────────────────────────────────────────────────────────────────────────┐
│  🔄 Synonym Map Manager — AIA Life Insurance PDS                              │
├──────────────────────────────────────────────────────────────────────────────┤
│                                                                              │
│  57 synonym mappings │ Source: auto-generated + user edits                    │
│                                                                              │
│  ┌─── Toolbar ───────────────────────────────────────────────────────────┐  │
│  │ [🔍 Search synonyms...]  [➕ Add New]  [💾 Save Changes]  [↩️ Reset]  │  │
│  └───────────────────────────────────────────────────────────────────────┘  │
│                                                                              │
│  ┌──────────────────────────────────────────────────────────────────────┐   │
│  │ Synonym (user term)     │ Maps To (canonical)    │ Source    │ Edit  │   │
│  │─────────────────────────│────────────────────────│──────────│───────│    │
│  │ cancer                  │ cancer                 │ auto     │ ✏️    │    │
│  │ melanoma                │ cancer                 │ auto     │ ✏️    │    │
│  │ carcinoma               │ cancer                 │ auto     │ ✏️    │    │
│  │ skin cancer             │ cancer                 │ 👤 user  │ ✏️ 🗑️│    │
│  │ cva                     │ stroke                 │ auto     │ ✏️    │    │
│  │ cerebrovascular accident│ stroke                 │ auto     │ ✏️    │    │
│  │ brain attack            │ stroke                 │ 👤 user  │ ✏️ 🗑️│    │
│  │ waiting period          │ waiting_period         │ auto     │ ✏️    │    │
│  │ stand-down period       │ waiting_period         │ 👤 user  │ ✏️ 🗑️│    │
│  │ ...                                                                  │   │
│  └──────────────────────────────────────────────────────────────────────┘   │
│                                                                              │
│  ┌─── Add New Synonym ──────────────────────────────────────────────────┐   │
│  │ User term: [___________________]                                      │   │
│  │ Maps to:   [cancer            ▾]  (autocomplete from canonical terms) │   │
│  │ [Add Synonym]                                                         │   │
│  └───────────────────────────────────────────────────────────────────────┘   │
│                                                                              │
│  ┌─── Test Resolution ──────────────────────────────────────────────────┐   │
│  │ Enter a user term to test synonym resolution:                         │   │
│  │ [heart disease__________]                        [Test]               │   │
│  │                                                                       │   │
│  │ Result: No exact match found.                                         │   │
│  │ Suggestion: Add "heart disease" → "heart_attack" ?  [Add ▶]          │   │
│  └───────────────────────────────────────────────────────────────────────┘   │
│                                                                              │
└──────────────────────────────────────────────────────────────────────────────┘
```

### Persistence

- User-added synonyms are stored in Cosmos as a `synonym_overrides` sub-document within `VocabularyMicro`
- During chat, the Query Rewriter merges auto-generated + user synonyms, with user overrides taking priority

---

## 10. Screen 9: Chat Prompt Template Gallery

### Purpose

A gallery of prompt templates for different query types (general, table lookup, definition, formula, comparison). Users can view, duplicate, and customise templates.

### Layout

```
┌──────────────────────────────────────────────────────────────────────────────┐
│  📋 Chat Prompt Templates — AIA Life Insurance PDS                            │
├──────────────────────────────────────────────────────────────────────────────┤
│                                                                              │
│  The system prompt is composed of a base template + optional modules.         │
│  Toggle modules on/off and preview the assembled prompt.                     │
│                                                                              │
│  ┌─── Base Template ────────────────────────────────────────────────────┐   │
│  │ ✅ Core Instructions (always included)                   [Edit ✏️]   │   │
│  │    "You are an expert insurance policy assistant..."                  │   │
│  │    Tokens: ~800                                                      │   │
│  └───────────────────────────────────────────────────────────────────────┘   │
│                                                                              │
│  ┌─── Optional Modules ─────────────────────────────────────────────────┐   │
│  │                                                                       │   │
│  │ ✅ Table Handling Module                                 [Edit ✏️]   │   │
│  │    "When tables are relevant, present specific rows..."               │   │
│  │    Tokens: ~300                                                       │   │
│  │                                                                       │   │
│  │ ✅ Formula Handling Module                               [Edit ✏️]   │   │
│  │    "When formulas appear, show the full formula..."                   │   │
│  │    Tokens: ~250                                                       │   │
│  │                                                                       │   │
│  │ ✅ Definition Handling Module                            [Edit ✏️]   │   │
│  │    "When defined terms are referenced, quote the definition..."       │   │
│  │    Tokens: ~200                                                       │   │
│  │                                                                       │   │
│  │ ☐ Comparison Mode Module (disabled)                      [Edit ✏️]   │   │
│  │    "When comparing across sections or products..."                    │   │
│  │    Tokens: ~350                                                       │   │
│  │                                                                       │   │
│  │ ☐ Strict Citation Mode (disabled)                        [Edit ✏️]   │   │
│  │    "Every single sentence must have a page citation..."               │   │
│  │    Tokens: ~150                                                       │   │
│  │                                                                       │   │
│  └───────────────────────────────────────────────────────────────────────┘   │
│                                                                              │
│  ┌─── Assembled Preview ────────────────────────────────────────────────┐   │
│  │ Total tokens: 1,550 (4 modules active)                                │   │
│  │                                                                       │   │
│  │ [📊 Preview Full Prompt]  [💾 Save Configuration]                     │   │
│  │                                                                       │   │
│  │ Click "Preview" to see the fully assembled system prompt              │   │
│  │ with all active modules merged.                                       │   │
│  └───────────────────────────────────────────────────────────────────────┘   │
│                                                                              │
└──────────────────────────────────────────────────────────────────────────────┘
```

When user clicks "Edit" on any module, open the **Monaco Editor** (Screen 2) for that specific module text.

---

## 11. React Library Recommendations (Summary Table)

| Screen | Primary Library | Package Name | Weekly Downloads | Purpose |
|--------|----------------|-------------|-----------------|---------|
| **System Prompt Editor** | Monaco Editor for React | `@monaco-editor/react` | ~3M | Rich text/code editing with diff view, minimap, word wrap |
| **Dependency Graph** | React Flow (v12) | `@xyflow/react` | ~1.4M | Interactive node-edge graph with custom nodes, auto-layout, minimap |
| **Graph Layout** | Dagre (auto-layout) | `@dagrejs/dagre` | ~800K | Hierarchical auto-layout for dependency graph nodes |
| **Structural Grounding** | TanStack Table | `@tanstack/react-table` | ~2.5M | Expandable tree-table for section hierarchy |
| **Vocabulary Grounding** | TanStack Table + JSON viewer | `@tanstack/react-table` + `react-json-view-lite` | — | Tables for term lists, JSON tree for raw view |
| **Embedding Visualiser** | Force Graph 2D | `react-force-graph-2d` | ~145K | Force-directed cluster visualisation for embedding anchors |
| **Synonym Manager** | TanStack Table (inline edit) | `@tanstack/react-table` | ~2.5M | Editable table with add/delete rows |
| **JSON Viewer** | React JSON View Lite | `react-json-view-lite` | ~800K | Lightweight collapsible JSON tree for raw artefact inspection |
| **Markdown in Chat** | React Markdown | `react-markdown` + `remark-gfm` | ~3M | Markdown rendering in chat messages (from chat design) |
| **Chart bars** | Recharts | `recharts` | ~4M | Bar/pie charts for index stats on summary page |

### Package Install Command

```bash
npm install @monaco-editor/react @xyflow/react @dagrejs/dagre @tanstack/react-table \
  react-json-view-lite react-force-graph-2d react-markdown remark-gfm recharts \
  react-tag-input-component
```

---

## 12. New Routes & Navigation Structure

### Updated `App.tsx` Routes

```tsx
// New routes to add to App.tsx
<Route path="grounding/:documentId" element={<GroundingLayout />}>
  <Route path="summary" element={<GroundingSummary />} />
  <Route path="prompt" element={<SystemPromptEditor />} />
  <Route path="dependencies" element={<DependencyGraphPage />} />
  <Route path="structural" element={<StructuralGroundingPage />} />    {/* existing */}
  <Route path="vocabulary" element={<VocabularyGroundingPage />} />     {/* existing */}
  <Route path="search-index" element={<SearchIndexInspector />} />
  <Route path="embeddings" element={<EmbeddingVisualiser />} />
  <Route path="synonyms" element={<SynonymManager />} />
  <Route path="templates" element={<PromptTemplateGallery />} />
</Route>
```

### `GroundingLayout` — Shared Tab Container

```tsx
// frontend/src/pages/GroundingLayout.tsx
function GroundingLayout() {
  const { documentId } = useParams();
  const location = useLocation();

  const tabs = [
    { path: 'summary', label: '📋 Summary', icon: LayoutDashboard },
    { path: 'prompt', label: '✏️ Prompt', icon: FileEdit },
    { path: 'dependencies', label: '🔗 Dependencies', icon: GitBranch },
    { path: 'structural', label: '🏗️ Structural', icon: Network },
    { path: 'vocabulary', label: '📖 Vocabulary', icon: BookOpen },
    { path: 'search-index', label: '🔍 Index', icon: Search },
    { path: 'embeddings', label: '📍 Embeddings', icon: MapPin },
    { path: 'synonyms', label: '🔄 Synonyms', icon: RefreshCw },
    { path: 'templates', label: '📋 Templates', icon: FileStack },
  ];

  return (
    <div className="grounding-layout">
      <nav className="grounding-tabs">
        {tabs.map(tab => (
          <NavLink
            key={tab.path}
            to={`/grounding/${documentId}/${tab.path}`}
            className={({ isActive }) => `tab ${isActive ? 'active' : ''}`}
          >
            <tab.icon size={16} />
            {tab.label}
          </NavLink>
        ))}
      </nav>
      <main className="grounding-content">
        <Outlet />
      </main>
    </div>
  );
}
```

---

## 13. Backend API Endpoints Needed

### New Endpoints for Enhancement Screens

| Endpoint | Method | Purpose | Screen |
|----------|--------|---------|--------|
| `GET /api/grounding/{docId}/summary` | GET | Returns all artefact stats and health checks | Summary Dashboard |
| `GET /api/grounding/{docId}/chat_prompt` | GET | Returns the chat prompt template | System Prompt Editor |
| `PUT /api/grounding/{docId}/chat_prompt` | PUT | Updates the chat prompt template | System Prompt Editor |
| `GET /api/grounding/{docId}/dependency_graph` | GET | Returns the section dependency graph | Dependency Graph |
| `GET /api/grounding/{docId}/vocabulary_micro` | GET | Returns the vocabulary micro artefact | Vocabulary Explorer |
| `GET /api/search/{indexName}/browse` | GET | Browse index documents with filters | Search Index Inspector |
| `POST /api/search/{indexName}/query` | POST | Execute a test query against AI Search | Search Index Inspector |
| `GET /api/grounding/{docId}/embeddings` | GET | Returns embedding anchors with 2D projections | Embedding Visualiser |
| `POST /api/embeddings/nearest` | POST | Find nearest anchors to a query term | Embedding Visualiser |
| `GET /api/grounding/{docId}/synonyms` | GET | Returns synonym map (auto + user) | Synonym Manager |
| `PUT /api/grounding/{docId}/synonyms` | PUT | Updates user synonym overrides | Synonym Manager |
| `GET /api/grounding/{docId}/prompt_templates` | GET | Returns all prompt modules | Prompt Gallery |
| `PUT /api/grounding/{docId}/prompt_templates` | PUT | Updates prompt module config | Prompt Gallery |

### Backend File: `GroundingExplorerFunctions.cs`

```csharp
// backend/Grounding/Functions/GroundingExplorerFunctions.cs

public class GroundingExplorerFunctions
{
    [Function("GetGroundingSummary")]
    public async Task<HttpResponseData> GetSummary(
        [HttpTrigger(AuthorizationLevel.Function, "get", Route = "grounding/{docId}/summary")]
        HttpRequestData req, string docId) { ... }

    [Function("GetChatPrompt")]
    public async Task<HttpResponseData> GetChatPrompt(
        [HttpTrigger(AuthorizationLevel.Function, "get", Route = "grounding/{docId}/chat_prompt")]
        HttpRequestData req, string docId) { ... }

    [Function("UpdateChatPrompt")]
    public async Task<HttpResponseData> UpdateChatPrompt(
        [HttpTrigger(AuthorizationLevel.Function, "put", Route = "grounding/{docId}/chat_prompt")]
        HttpRequestData req, string docId) { ... }

    [Function("GetDependencyGraph")]
    public async Task<HttpResponseData> GetDependencyGraph(
        [HttpTrigger(AuthorizationLevel.Function, "get", Route = "grounding/{docId}/dependency_graph")]
        HttpRequestData req, string docId) { ... }

    [Function("GetEmbeddingAnchors")]
    public async Task<HttpResponseData> GetEmbeddingAnchors(
        [HttpTrigger(AuthorizationLevel.Function, "get", Route = "grounding/{docId}/embeddings")]
        HttpRequestData req, string docId) { ... }

    [Function("FindNearestAnchors")]
    public async Task<HttpResponseData> FindNearestAnchors(
        [HttpTrigger(AuthorizationLevel.Function, "post", Route = "embeddings/nearest")]
        HttpRequestData req) { ... }

    [Function("GetSynonymMap")]
    public async Task<HttpResponseData> GetSynonymMap(
        [HttpTrigger(AuthorizationLevel.Function, "get", Route = "grounding/{docId}/synonyms")]
        HttpRequestData req, string docId) { ... }

    [Function("UpdateSynonymOverrides")]
    public async Task<HttpResponseData> UpdateSynonymOverrides(
        [HttpTrigger(AuthorizationLevel.Function, "put", Route = "grounding/{docId}/synonyms")]
        HttpRequestData req, string docId) { ... }

    [Function("BrowseSearchIndex")]
    public async Task<HttpResponseData> BrowseSearchIndex(
        [HttpTrigger(AuthorizationLevel.Function, "get", Route = "search/{indexName}/browse")]
        HttpRequestData req, string indexName) { ... }

    [Function("TestSearchQuery")]
    public async Task<HttpResponseData> TestSearchQuery(
        [HttpTrigger(AuthorizationLevel.Function, "post", Route = "search/{indexName}/query")]
        HttpRequestData req, string indexName) { ... }
}
```

---

## 14. New Frontend Files

| File Path | Purpose |
|-----------|---------|
| **Layout & Navigation** | |
| `frontend/src/pages/GroundingLayout.tsx` | Shared tab container for all grounding screens |
| `frontend/src/pages/GroundingLayout.css` | Tab navigation styles |
| **Screen 1: Summary** | |
| `frontend/src/pages/GroundingSummary.tsx` | Post-index summary dashboard |
| **Screen 2: System Prompt** | |
| `frontend/src/features/prompt/SystemPromptEditor.tsx` | Monaco-based prompt editor with diff |
| `frontend/src/features/prompt/PromptTemplateGallery.tsx` | Module-based prompt assembly |
| `frontend/src/features/prompt/promptApi.ts` | API client for prompt CRUD |
| **Screen 3: Dependency Graph** | |
| `frontend/src/features/dependencies/DependencyGraphPage.tsx` | React Flow graph container |
| `frontend/src/features/dependencies/nodes/SectionNode.tsx` | Custom section node component |
| `frontend/src/features/dependencies/nodes/TableNode.tsx` | Custom table node component |
| `frontend/src/features/dependencies/nodes/FormulaNode.tsx` | Custom formula node component |
| `frontend/src/features/dependencies/nodes/DefinitionNode.tsx` | Custom definition node component |
| `frontend/src/features/dependencies/useGraphData.ts` | Hook: transforms dependency graph → React Flow data |
| `frontend/src/features/dependencies/dependencyApi.ts` | API client for dependency graph |
| **Screen 4: Structural (enhanced)** | |
| `frontend/src/features/structural/` | Enhance existing `StructuralGroundingPage` |
| **Screen 5: Vocabulary (enhanced)** | |
| `frontend/src/features/vocabulary/` | Enhance existing `VocabularyGroundingPage` |
| **Screen 6: Search Index** | |
| `frontend/src/features/search-index/SearchIndexInspector.tsx` | Index browser and test query UI |
| `frontend/src/features/search-index/searchApi.ts` | API client for index browsing |
| **Screen 7: Embeddings** | |
| `frontend/src/features/embeddings/EmbeddingVisualiser.tsx` | Force graph + anchor table + similarity test |
| `frontend/src/features/embeddings/embeddingApi.ts` | API client for embedding operations |
| **Screen 8: Synonyms** | |
| `frontend/src/features/synonyms/SynonymManager.tsx` | Editable synonym table |
| `frontend/src/features/synonyms/synonymApi.ts` | API client for synonym CRUD |
| **Shared** | |
| `frontend/src/components/StatCard.tsx` | Reusable stat card component |
| `frontend/src/components/JsonViewer.tsx` | Wrapper around `react-json-view-lite` |

---

## 15. NPM Packages to Install

| Package | Version | Purpose | Screens |
|---------|---------|---------|---------|
| `@monaco-editor/react` | ^4.7.0 | Rich text editor for prompts | Prompt Editor, Templates |
| `@xyflow/react` | ^12.x | Interactive graph visualisation | Dependency Graph |
| `@dagrejs/dagre` | ^1.x | Auto-layout for graph | Dependency Graph |
| `@tanstack/react-table` | ^8.x | Sortable, filterable tables | Structural, Vocabulary, Synonyms, Index |
| `react-json-view-lite` | ^2.x | Lightweight JSON tree viewer | Vocabulary (Raw tab), any debug views |
| `react-force-graph-2d` | ^1.29 | Force-directed graph (Canvas) | Embedding Visualiser |
| `recharts` | ^2.x | Charts for stats | Summary Dashboard, Index Inspector |
| `react-markdown` | ^9.x | Markdown rendering | Chat messages (from Chat Design) |
| `remark-gfm` | ^4.x | GFM tables in markdown | Chat messages |
| `react-tag-input-component` | ^2.x | Tag input for synonyms | Synonym Manager |

```bash
cd frontend
npm install @monaco-editor/react @xyflow/react @dagrejs/dagre \
  @tanstack/react-table react-json-view-lite react-force-graph-2d \
  recharts react-markdown remark-gfm react-tag-input-component
```

---

## 16. Implementation Checklist

### Phase A: Infrastructure
- [ ] Create `GroundingLayout.tsx` with tab navigation
- [ ] Update `App.tsx` with new nested routes under `/grounding/:documentId/`
- [ ] Install all NPM packages listed in Section 15
- [ ] Create shared components (`StatCard`, `JsonViewer`)
- [ ] Add backend `GroundingExplorerFunctions.cs` with all endpoints (stubs)

### Phase B: Summary Dashboard (Screen 1)
- [ ] Implement `GroundingSummary.tsx` with artefact stats
- [ ] Add `recharts` bar chart for document type distribution
- [ ] Wire up `GET /api/grounding/{docId}/summary` endpoint
- [ ] Add health check indicators (green/amber/red per artefact)
- [ ] Add quick action buttons (Re-Index, Edit Prompt, Open Chat)

### Phase C: System Prompt Editor (Screen 2)
- [ ] Implement `SystemPromptEditor.tsx` with `@monaco-editor/react`
- [ ] Add diff mode using Monaco `DiffEditor`
- [ ] Implement token counter (estimated)
- [ ] Wire up `GET/PUT /api/grounding/{docId}/chat_prompt`
- [ ] Add template variable highlighting
- [ ] Add "Reset to generated" functionality

### Phase D: Dependency Graph (Screen 3)
- [ ] Implement `DependencyGraphPage.tsx` with `@xyflow/react`
- [ ] Create 4 custom node types: `SectionNode`, `TableNode`, `FormulaNode`, `DefinitionNode`
- [ ] Implement `useGraphData` hook with Dagre auto-layout
- [ ] Add node detail panel (click to show info)
- [ ] Add search/filter by node type
- [ ] Add export to PNG
- [ ] Wire up `GET /api/grounding/{docId}/dependency_graph`

### Phase E: Structural & Vocabulary Explorers (Screens 4-5)
- [ ] Enhance existing `StructuralGroundingPage` with tree-table view
- [ ] Add section detail panel with routing signals
- [ ] Enhance existing `VocabularyGroundingPage` with tabbed view
- [ ] Add "Raw JSON" tab with `react-json-view-lite`
- [ ] Add table catalogue with expandable entity rows

### Phase F: Search Index Inspector (Screen 6)
- [ ] Implement `SearchIndexInspector.tsx`
- [ ] Add document type distribution chart
- [ ] Add document browser with filtering
- [ ] Add test query interface
- [ ] Wire up `GET /api/search/{indexName}/browse` and `POST /api/search/{indexName}/query`

### Phase G: Embedding Visualiser (Screen 7)
- [ ] Add UMAP/t-SNE 2D projection to ETL pipeline output
- [ ] Implement `EmbeddingVisualiser.tsx` with `react-force-graph-2d`
- [ ] Add anchor list table
- [ ] Add similarity test interface
- [ ] Wire up `GET /api/grounding/{docId}/embeddings` and `POST /api/embeddings/nearest`

### Phase H: Synonym Manager (Screen 8)
- [ ] Implement `SynonymManager.tsx` with editable table
- [ ] Add inline editing for existing synonyms
- [ ] Add "Add New Synonym" form with canonical term autocomplete
- [ ] Add test resolution interface
- [ ] Wire up `GET/PUT /api/grounding/{docId}/synonyms`
- [ ] Implement user override merge logic in backend

### Phase I: Prompt Template Gallery (Screen 9)
- [ ] Implement `PromptTemplateGallery.tsx`
- [ ] Add toggle modules on/off
- [ ] Add preview of assembled prompt
- [ ] Each module opens Monaco Editor on "Edit"
- [ ] Wire up `GET/PUT /api/grounding/{docId}/prompt_templates`
