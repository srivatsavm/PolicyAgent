import React, { useState, useMemo, useCallback, useRef, useEffect } from 'react';
import { useParams, Link, useNavigate } from 'react-router-dom';
import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query';
import { documentsApi } from '../services/api';
import {
  ArrowLeft, FileText, ChevronRight, ChevronDown,
  Table2, Calculator, BookOpen, Tag, Hash, Lightbulb,
  Pencil, Network, Search, X, Info, Layers, Eye, Link2,
  Plus, Trash2, Save
} from 'lucide-react';
import { IndexButton } from '../features/indexing/components/IndexButton';
import { FullIndexButton } from '../features/indexing/components/FullIndexButton';
import { ChatPanel } from '../features/chat/components/ChatPanel';
import { MessageCircle } from 'lucide-react';
import type { Section, TocItem, Table, Formula, DefinitionTerm } from '../types';
import katex from 'katex';
import 'katex/dist/katex.min.css';
import './DocumentViewer.css';

/**
 * Strip pipe-delimited table text from sectionText to avoid duplication
 * with rendered HTML tables. Also removes [TABLE ...] markers.
 */
function stripTableText(text: string, tables: Table[]): string {
  if (!tables.length) return text;

  // Build a set of normalised signatures from table rows (header + data)
  const sigs = new Set<string>();
  tables.forEach(t => {
    if (t.headers.length > 1)
      sigs.add(t.headers.map(h => h.trim().toLowerCase()).join('|'));
    t.rows.forEach(row => {
      const sig = row.map(c => c.trim().toLowerCase()).join('|');
      if (sig) sigs.add(sig);
    });
  });

  return text
    .split('\n\n')
    .filter(para => {
      const trimmed = para.trim();
      // Remove [TABLE ...] markers
      if (/^\[TABLE[^\]]*\]$/i.test(trimmed)) return false;

      const lines = trimmed.split('\n').filter(l => l.trim());
      if (!lines.length) return true;

      // Count lines that look like table rows (contain " | " and match a signature)
      let pipeMatchCount = 0;
      for (const line of lines) {
        if (line.includes('|')) {
          const norm = line.split('|').map(p => p.trim().toLowerCase()).join('|');
          if (sigs.has(norm)) { pipeMatchCount++; continue; }
          // Fallback: also count lines that just have the pipe pattern
          if (/\S+\s*\|\s*\S+/.test(line)) pipeMatchCount++;
        }
      }
      // If ≥ 50 % of lines look table-like, drop the whole paragraph
      if (pipeMatchCount > 0 && pipeMatchCount >= lines.length * 0.5) return false;
      return true;
    })
    .join('\n\n');
}

/**
 * Convert plain-text formula to KaTeX-renderable LaTeX.
 * Handles insurance formula patterns: "12 x [Monthly Amount] x (A - B) / C"
 */
function formulaToLatex(text: string): string {
  if (!text) return '';
  let result = '';
  let i = 0;
  while (i < text.length) {
    if (text[i] === ' ' || text[i] === '\t') { result += ' '; i++; continue; }
    if (text[i] === '[') {
      const end = text.indexOf(']', i);
      if (end !== -1) { result += `\\textbf{${text.slice(i + 1, end)}}`; i = end + 1; continue; }
    }
    if (text[i] === '(') { result += '\\left('; i++; continue; }
    if (text[i] === ')') { result += '\\right)'; i++; continue; }
    if (text[i] === '+') { result += ' + '; i++; continue; }
    if (text[i] === '-') { result += ' - '; i++; continue; }
    if (text[i] === '=') { result += ' = '; i++; continue; }
    if (text[i] === '×' || text[i] === '*') { result += ' \\times '; i++; continue; }
    if (text[i] === '÷') { result += ' \\div '; i++; continue; }
    const numFrac = text.slice(i).match(/^(\d+)\/(\d+)/);
    if (numFrac) { result += `\\frac{${numFrac[1]}}{${numFrac[2]}}`; i += numFrac[0].length; continue; }
    const num = text.slice(i).match(/^(\d+(?:\.\d+)?%?)/);
    if (num) { result += num[1].endsWith('%') ? num[1].slice(0, -1) + '\\%' : num[1]; i += num[0].length; continue; }
    if (text[i] === '/') { result += ' \\div '; i++; continue; }
    const word = text.slice(i).match(/^[a-zA-Z]+/);
    if (word) {
      if (word[0].toLowerCase() === 'x' && (result.endsWith(' ') || result.endsWith('}') || i === 0)) {
        result += ' \\times ';
      } else {
        result += `\\text{${word[0]}}`;
      }
      i += word[0].length; continue;
    }
    result += text[i]; i++;
  }
  return result;
}

function renderKatexHtml(text: string): string {
  try {
    const latex = formulaToLatex(text);
    return katex.renderToString(latex, { throwOnError: false, displayMode: true });
  } catch {
    return '';
  }
}

type ViewMode = 'read' | 'overview' | 'grounding' | 'definitions';

export default function DocumentViewer() {
  const { documentId } = useParams<{ documentId: string }>();
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const [activeSectionId, setActiveSectionId] = useState<string | null>(null);
  const [viewMode, setViewMode] = useState<ViewMode>('read');
  const [tocExpanded, setTocExpanded] = useState<Set<string>>(new Set());
  const [tocSearch, setTocSearch] = useState('');
  const [contextTab, setContextTab] = useState<'definitions' | 'info'>('definitions');
  const [chatOpen, setChatOpen] = useState(false);
  const contentRef = useRef<HTMLDivElement>(null);

  // Resizable panels
  const [leftWidth, setLeftWidth] = useState(260);
  const [rightWidth, setRightWidth] = useState(280);
  const [dragging, setDragging] = useState<'left' | 'right' | null>(null);
  const dragStartX = useRef(0);
  const dragStartWidth = useRef(0);

  // Definitions editing
  const [editingDefs, setEditingDefs] = useState<DefinitionTerm[]>([]);
  const [defsChanged, setDefsChanged] = useState(false);

  const { data: metadata } = useQuery({
    queryKey: ['metadata', documentId],
    queryFn: () => documentsApi.getMetadata(documentId!),
    enabled: !!documentId,
  });

  const { data: doc } = useQuery({
    queryKey: ['document', documentId],
    queryFn: () => documentsApi.getDocument(documentId!),
    enabled: !!documentId && metadata?.status === 'processed',
  });

  // Build section lookup
  const sectionMap = useMemo(() => {
    const m = new Map<string, Section>();
    doc?.sections.forEach(s => m.set(s.sectionId, s));
    return m;
  }, [doc]);

  // Build tables/formulas by section
  const tablesBySec = useMemo(() => {
    const m = new Map<string, Table[]>();
    doc?.tables.forEach(t => {
      const arr = m.get(t.sectionId) || [];
      arr.push(t);
      m.set(t.sectionId, arr);
    });
    return m;
  }, [doc]);

  const formulasBySec = useMemo(() => {
    const m = new Map<string, Formula[]>();
    doc?.formulas.forEach(f => {
      const arr = m.get(f.sectionId) || [];
      arr.push(f);
      m.set(f.sectionId, arr);
    });
    return m;
  }, [doc]);

  // Get definitions relevant to a section
  const getRelatedDefs = useCallback((section: Section): DefinitionTerm[] => {
    if (!doc?.definitions?.terms) return [];
    return doc.definitions.terms.filter(d =>
      d.sectionId === section.sectionId ||
      section.canonicalTerms.some(ct => ct.toLowerCase() === d.term.toLowerCase()) ||
      section.keywords.some(kw => d.term.toLowerCase().includes(kw.toLowerCase()))
    );
  }, [doc]);

  // Expand all parent TOC items on initial load
  useEffect(() => {
    if (doc?.toc) {
      const allIds = new Set<string>();
      const collectIds = (items: TocItem[]) => {
        items.forEach(item => {
          if (item.children && item.children.length > 0) {
            allIds.add(item.tocId);
            collectIds(item.children);
          }
        });
      };
      collectIds(doc.toc);
      setTocExpanded(allIds);
    }
  }, [doc]);

  // Auto-select first section
  useEffect(() => {
    if (doc?.sections?.length && !activeSectionId) {
      setActiveSectionId(doc.sections[0].sectionId);
    }
  }, [doc, activeSectionId]);

  // Drag-to-resize panels
  useEffect(() => {
    if (!dragging) return;
    const handleMouseMove = (e: MouseEvent) => {
      const delta = e.clientX - dragStartX.current;
      if (dragging === 'left') {
        setLeftWidth(Math.max(180, Math.min(450, dragStartWidth.current + delta)));
      } else {
        setRightWidth(Math.max(200, Math.min(500, dragStartWidth.current - delta)));
      }
    };
    const handleMouseUp = () => setDragging(null);
    document.addEventListener('mousemove', handleMouseMove);
    document.addEventListener('mouseup', handleMouseUp);
    document.body.style.cursor = 'col-resize';
    document.body.style.userSelect = 'none';
    return () => {
      document.removeEventListener('mousemove', handleMouseMove);
      document.removeEventListener('mouseup', handleMouseUp);
      document.body.style.cursor = '';
      document.body.style.userSelect = '';
    };
  }, [dragging]);

  const startDrag = (side: 'left' | 'right') => (e: React.MouseEvent) => {
    setDragging(side);
    dragStartX.current = e.clientX;
    dragStartWidth.current = side === 'left' ? leftWidth : rightWidth;
    e.preventDefault();
  };

  // Initialize definitions editing when entering definitions mode
  useEffect(() => {
    if (viewMode === 'definitions' && doc?.definitions?.terms) {
      setEditingDefs(doc.definitions.terms.map(t => ({ ...t })));
      setDefsChanged(false);
    }
  }, [viewMode, doc]);

  // Definitions mutation
  const updateDefsMutation = useMutation({
    mutationFn: (terms: DefinitionTerm[]) => documentsApi.updateDefinitions(documentId!, terms),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['document', documentId] });
      queryClient.invalidateQueries({ queryKey: ['metadata', documentId] });
      setDefsChanged(false);
    },
  });

  const toggleToc = (tocId: string) => {
    setTocExpanded(prev => {
      const next = new Set(prev);
      next.has(tocId) ? next.delete(tocId) : next.add(tocId);
      return next;
    });
  };

  const scrollToSection = (sectionId: string) => {
    setActiveSectionId(sectionId);
    const el = document.getElementById(`section-${sectionId}`);
    if (el) el.scrollIntoView({ behavior: 'smooth', block: 'start' });
  };

  const activeSection = activeSectionId ? sectionMap.get(activeSectionId) : null;
  const activeDefs = activeSection ? getRelatedDefs(activeSection) : [];

  if (!documentId) return <div className="loading-container"><p>Invalid document ID</p></div>;
  if (!metadata) return <div className="loading-container"><div className="spinner"></div><p>Loading document...</p></div>;

  // Filter TOC by search
  const filterToc = (items: TocItem[]): TocItem[] => {
    if (!tocSearch.trim()) return items;
    const q = tocSearch.toLowerCase();
    return items.reduce<TocItem[]>((acc, item) => {
      const match = item.title.toLowerCase().includes(q);
      const filteredChildren = filterToc(item.children || []);
      if (match || filteredChildren.length > 0) {
        acc.push({ ...item, children: filteredChildren });
      }
      return acc;
    }, []);
  };

  const filteredToc = doc ? filterToc(doc.toc) : [];

  const renderTocItem = (item: TocItem) => {
    const hasChildren = item.children && item.children.length > 0;
    const isExpanded = tocExpanded.has(item.tocId);
    const isActive = activeSectionId === item.sectionId;

    return (
      <div key={item.tocId}>
        <button
          className={`dv-toc-item dv-toc-level-${item.level} ${isActive ? 'dv-toc-active' : ''}`}
          onClick={() => scrollToSection(item.sectionId)}
        >
          {hasChildren ? (
            <span className="dv-toc-chevron" onClick={(e) => { e.stopPropagation(); toggleToc(item.tocId); }}>
              {isExpanded ? <ChevronDown size={14} /> : <ChevronRight size={14} />}
            </span>
          ) : (
            <span className="dv-toc-dot" />
          )}
          <span className="dv-toc-title">{item.title}</span>
        </button>
        {hasChildren && isExpanded && (
          <div className="dv-toc-children">
            {item.children.map(renderTocItem)}
          </div>
        )}
      </div>
    );
  };

  /* ---- NOT PROCESSED ---- */
  if (metadata.status !== 'processed') {
    return (
      <div className="dv-shell">
        <header className="dv-topbar">
          <Link to="/documents" className="dv-back"><ArrowLeft size={18} /> Back</Link>
          <span className="dv-topbar-title">{metadata.title}</span>
          <span className={`status-badge ${metadata.status}`}>{metadata.status}</span>
        </header>
        <div className="loading-container">
          {metadata.status === 'uploaded' && (
            <div style={{ textAlign: 'center' }}>
              <FileText size={48} style={{ color: 'var(--gray-400)', marginBottom: 16 }} />
              <h2 style={{ marginBottom: 8 }}>Document Not Yet Processed</h2>
              <p style={{ color: 'var(--gray-500)', marginBottom: 24 }}>Click below to begin extracting structured content.</p>
              <button className="btn btn-primary" onClick={async () => { await documentsApi.processDocument(documentId); window.location.reload(); }}>
                Start Processing
              </button>
            </div>
          )}
          {metadata.status === 'processing' && <>
            <div className="spinner"></div>
            <p>Processing document...</p>
          </>}
          {metadata.status === 'failed' && <p style={{ color: 'var(--error)' }}>{metadata.errorMessage || 'Processing failed.'}</p>}
        </div>
      </div>
    );
  }

  /* ---- MAIN VIEWER ---- */
  return (
    <div className="dv-shell">
      {/* Top bar */}
      <header className="dv-topbar">
        <Link to="/documents" className="dv-back"><ArrowLeft size={18} /> Back</Link>
        <div className="dv-topbar-center">
          <span className="dv-topbar-title">{metadata.title}</span>
          <span className="dv-topbar-meta">{metadata.issuer} &middot; v{metadata.version}</span>
        </div>
        <div className="dv-topbar-actions">
          <button className={`btn btn-sm ${viewMode === 'read' ? 'btn-primary' : 'btn-secondary'}`} onClick={() => setViewMode('read')}>
            <Eye size={14} /> Read
          </button>
          <button className={`btn btn-sm ${viewMode === 'overview' ? 'btn-primary' : 'btn-secondary'}`} onClick={() => setViewMode('overview')}>
            <Info size={14} /> Overview
          </button>
          <button className={`btn btn-sm ${viewMode === 'definitions' ? 'btn-primary' : 'btn-secondary'}`} onClick={() => setViewMode('definitions')}>
            <BookOpen size={14} /> Definitions
          </button>
          {metadata.hasGrounding && (
            <button className={`btn btn-sm ${viewMode === 'grounding' ? 'btn-primary' : 'btn-secondary'}`} onClick={() => setViewMode('grounding')}>
              <Network size={14} /> Grounding
            </button>
          )}
          <div style={{ width: 1, height: 24, background: '#e5e7eb', margin: '0 4px' }} />
          <button
            className={`btn btn-sm ${chatOpen ? 'btn-primary' : 'btn-secondary'}`}
            onClick={() => setChatOpen(prev => !prev)}
            title="Ask questions about this document"
          >
            <MessageCircle size={14} /> Chat
          </button>
        </div>
      </header>

      {/* OVERVIEW MODE */}
      {viewMode === 'overview' && (
        <div className="dv-overview-body">
          <div className="dv-stats-row">
            <div className="dv-stat"><Layers size={18} /><div><span className="dv-stat-val">{metadata.statistics.totalSections}</span><span className="dv-stat-label">Sections</span></div></div>
            <div className="dv-stat"><Table2 size={18} /><div><span className="dv-stat-val">{metadata.statistics.totalTables}</span><span className="dv-stat-label">Tables</span></div></div>
            <div className="dv-stat"><Calculator size={18} /><div><span className="dv-stat-val">{metadata.statistics.totalFormulas}</span><span className="dv-stat-label">Formulas</span></div></div>
            <div className="dv-stat"><BookOpen size={18} /><div><span className="dv-stat-val">{metadata.statistics.totalDefinitions}</span><span className="dv-stat-label">Definitions</span></div></div>
          </div>
          <div className="dv-info-grid">
            <div className="dv-info-card">
              <h3>Document Information</h3>
              <div className="dv-info-rows">
                <div className="dv-info-row"><span>Type</span><span>{metadata.documentType}</span></div>
                <div className="dv-info-row"><span>Issuer</span><span>{metadata.issuer}</span></div>
                <div className="dv-info-row"><span>Version</span><span>{metadata.version}</span></div>
                {metadata.contractName && <div className="dv-info-row"><span>Contract</span><span>{metadata.contractName}</span></div>}
                {metadata.lineOfBusiness && <div className="dv-info-row"><span>Line of Business</span><span>{metadata.lineOfBusiness}</span></div>}
                <div className="dv-info-row"><span>Uploaded</span><span>{new Date(metadata.uploadedDate).toLocaleDateString()}</span></div>
                <div className="dv-info-row"><span>Processed</span><span>{metadata.processedDate ? new Date(metadata.processedDate).toLocaleDateString() : '-'}</span></div>
                <div className="dv-info-row"><span>File Size</span><span>{(metadata.fileSize / 1024).toFixed(1)} KB</span></div>
              </div>
            </div>
            <div className="dv-info-card">
              <h3>Indexing</h3>
              <IndexButton docId={documentId} groundingStatus={metadata.groundingStatus} onIndexComplete={() => window.location.reload()} />
              <div style={{ marginTop: 12, borderTop: '1px solid #e5e7eb', paddingTop: 12 }}>
                <FullIndexButton docId={documentId} onIndexComplete={() => window.location.reload()} />
              </div>
            </div>
          </div>
        </div>
      )}

      {/* GROUNDING MODE */}
      {viewMode === 'grounding' && (
        <div className="dv-overview-body">
          {/* Quick link to full grounding explorer */}
          <div style={{ marginBottom: 16, padding: '12px 16px', background: '#F5F3FF', borderRadius: 8, display: 'flex', alignItems: 'center', justifyContent: 'space-between' }}>
            <div>
              <strong style={{ color: '#4F46E5' }}>Grounding Explorer</strong>
              <span style={{ color: '#6B7280', marginLeft: 8, fontSize: '0.88rem' }}>
                Full dashboard with summary, dependency graph, embeddings, search index and more.
              </span>
            </div>
            <Link to={`/grounding/${documentId}/summary`} className="btn btn-primary btn-sm">
              Open Explorer
            </Link>
          </div>
          <div className="dv-grounding-grid">
            <div className="dv-grounding-card">
              <div className="dv-grounding-icon" style={{ background: '#EDE9FE' }}><Layers size={24} color="#7C3AED" /></div>
              <h3>Structural Grounding</h3>
              <p>Section hierarchy, navigation maps, and cross-references.</p>
              <Link to={`/grounding/${documentId}/structural`} className="btn btn-primary" style={{ marginTop: 12 }}>Open Editor</Link>
            </div>
            <div className="dv-grounding-card">
              <div className="dv-grounding-icon" style={{ background: '#FCE7F3' }}><BookOpen size={24} color="#DB2777" /></div>
              <h3>Vocabulary Grounding</h3>
              <p>Canonical terms, definitions, synonyms, and embedding anchors.</p>
              <Link to={`/grounding/${documentId}/vocabulary`} className="btn btn-primary" style={{ marginTop: 12 }}>Open Editor</Link>
            </div>
          </div>
        </div>
      )}

      {/* DEFINITIONS EDITOR MODE */}
      {viewMode === 'definitions' && doc && (
        <div className="dv-defs-body">
          <div className="dv-defs-toolbar">
            <h2 className="dv-defs-title">Manage Definitions ({editingDefs.length})</h2>
            <div className="dv-defs-actions">
              <button className="btn btn-secondary btn-sm" onClick={() => {
                setEditingDefs([...editingDefs, { term: '', definition: '', sectionId: doc.definitions?.definitionsSectionId || '', aliases: [], category: 'general' }]);
                setDefsChanged(true);
              }}>
                <Plus size={14} /> Add Definition
              </button>
              <button
                className="btn btn-primary btn-sm"
                onClick={() => updateDefsMutation.mutate(editingDefs)}
                disabled={!defsChanged || updateDefsMutation.isPending}
              >
                <Save size={14} /> {updateDefsMutation.isPending ? 'Saving...' : 'Save All'}
              </button>
            </div>
          </div>
          <div className="dv-defs-list">
            {editingDefs.map((def, idx) => (
              <div key={idx} className="dv-def-edit-card">
                <div className="dv-def-edit-header">
                  <span className="dv-def-edit-num">#{idx + 1}</span>
                  {def.category && <span className="dv-def-edit-cat">{def.category}</span>}
                  <button className="dv-def-edit-del" onClick={() => {
                    setEditingDefs(prev => prev.filter((_, i) => i !== idx));
                    setDefsChanged(true);
                  }} title="Remove definition"><Trash2 size={14} /></button>
                </div>
                <div className="dv-def-edit-fields">
                  <div className="dv-def-edit-field">
                    <label>Term</label>
                    <input
                      type="text"
                      value={def.term}
                      onChange={e => {
                        setEditingDefs(prev => prev.map((d, i) => i === idx ? { ...d, term: e.target.value } : d));
                        setDefsChanged(true);
                      }}
                      className="dv-def-edit-input"
                      placeholder="e.g. Total and Permanent Disability"
                    />
                  </div>
                  <div className="dv-def-edit-field">
                    <label>Section</label>
                    <select
                      value={def.sectionId}
                      onChange={e => {
                        setEditingDefs(prev => prev.map((d, i) => i === idx ? { ...d, sectionId: e.target.value } : d));
                        setDefsChanged(true);
                      }}
                      className="dv-def-edit-select"
                    >
                      <option value="">— Select section —</option>
                      {doc.sections.map(s => (
                        <option key={s.sectionId} value={s.sectionId}>{s.title}</option>
                      ))}
                    </select>
                  </div>
                  <div className="dv-def-edit-field dv-def-edit-field-full">
                    <label>Definition Text</label>
                    <textarea
                      value={def.definition}
                      onChange={e => {
                        setEditingDefs(prev => prev.map((d, i) => i === idx ? { ...d, definition: e.target.value } : d));
                        setDefsChanged(true);
                      }}
                      className="dv-def-edit-textarea"
                      rows={3}
                      placeholder="Definition text..."
                    />
                  </div>
                  <div className="dv-def-edit-field dv-def-edit-field-full">
                    <label>Aliases (comma-separated)</label>
                    <input
                      type="text"
                      value={def.aliases.join(', ')}
                      onChange={e => {
                        const aliases = e.target.value.split(',').map(a => a.trim()).filter(Boolean);
                        setEditingDefs(prev => prev.map((d, i) => i === idx ? { ...d, aliases } : d));
                        setDefsChanged(true);
                      }}
                      className="dv-def-edit-input"
                      placeholder="e.g. TPD, Permanent Disability"
                    />
                  </div>
                </div>
              </div>
            ))}
            {editingDefs.length === 0 && (
              <p className="dv-ctx-empty">No definitions yet. Click "Add Definition" to create one.</p>
            )}
          </div>
        </div>
      )}

      {/* Chat sidebar — shown in any view mode when chatOpen */}
      {chatOpen && (
        <div className="dv-chat-sidebar">
          <ChatPanel documentId={documentId!} onClose={() => setChatOpen(false)} />
        </div>
      )}

      {/* READ MODE (3-panel) */}
      {viewMode === 'read' && doc && (
        <div className={`dv-read-layout${chatOpen ? ' dv-read-layout-with-chat' : ''}`} style={{ gridTemplateColumns: `${leftWidth}px 5px 1fr 5px ${rightWidth}px` }}>
          {/* LEFT: TOC Sidebar */}
          <aside className="dv-toc-sidebar">
            <div className="dv-toc-header">
              <span>Contents</span>
              <span className="dv-toc-count">{doc.toc.length}</span>
            </div>
            <div className="dv-toc-search">
              <Search size={14} />
              <input type="text" placeholder="Search sections..." value={tocSearch} onChange={e => setTocSearch(e.target.value)} />
              {tocSearch && <button className="dv-toc-clear" onClick={() => setTocSearch('')}><X size={12} /></button>}
            </div>
            <div className="dv-toc-list">
              {filteredToc.map(renderTocItem)}
            </div>
          </aside>

          {/* Drag handle: left */}
          <div className="dv-drag-handle" onMouseDown={startDrag('left')} />

          {/* CENTER: Content with tables & formulas */}
          <main className="dv-content-area" ref={contentRef}>
            <div className="dv-document-page">
              {doc.sections.map(section => {
                const secTables = tablesBySec.get(section.sectionId) || [];
                const secFormulas = formulasBySec.get(section.sectionId) || [];
                const isActive = activeSectionId === section.sectionId;

                return (
                  <div
                    key={section.sectionId}
                    id={`section-${section.sectionId}`}
                    className={`dv-section ${isActive ? 'dv-section-active' : ''}`}
                    onClick={() => setActiveSectionId(section.sectionId)}
                  >
                    {/* Title row */}
                    <div className="dv-section-head">
                      {section.level === 1 && <h2 className="dv-h1">{section.title}</h2>}
                      {section.level === 2 && <h3 className="dv-h2">{section.title}</h3>}
                      {section.level >= 3 && <h4 className="dv-h3">{section.title}</h4>}
                      <button
                        className="dv-edit-btn"
                        onClick={(e) => { e.stopPropagation(); navigate(`/documents/${documentId}/sections/${section.sectionId}/edit`); }}
                        title="Edit section"
                      >
                        <Pencil size={14} />
                      </button>
                    </div>

                    {/* Section text (table-like lines stripped when tables present) */}
                    {(section.sectionText || section.content) && (() => {
                      const cleaned = stripTableText(section.sectionText || section.content || '', secTables);
                      if (!cleaned.trim()) return null;
                      return (
                        <div className="dv-section-content">
                          {cleaned.split('\n\n').filter(Boolean).map((para, i) => {
                            // Render bullet lines properly
                            const parts = para.split('\n');
                            if (parts.length <= 1) return <p key={i}>{para}</p>;
                            return (
                              <div key={i} className="dv-para-block">
                                {parts.map((line, li) => {
                                  const trimLine = line.trim();
                                  if (trimLine.startsWith('•') || trimLine.startsWith('- ')) {
                                    return <div key={li} className="dv-bullet">{trimLine}</div>;
                                  }
                                  return <React.Fragment key={li}>{line}{li < parts.length - 1 && <br />}</React.Fragment>;
                                })}
                              </div>
                            );
                          })}
                        </div>
                      );
                    })()}

                    {/* Tables */}
                    {secTables.map(table => (
                      <div key={table.tableId} className="dv-inline-table">
                        <div className="dv-inline-table-head"><Table2 size={14} /> {table.title || 'Table'}</div>
                        <div className="dv-table-scroll">
                          <table>
                            <thead><tr>{table.headers.map((h, i) => <th key={i}>{h}</th>)}</tr></thead>
                            <tbody>{table.rows.map((row, ri) => <tr key={ri}>{row.map((c, ci) => <td key={ci}>{c}</td>)}</tr>)}</tbody>
                          </table>
                        </div>
                      </div>
                    ))}

                    {/* Formulas — rendered with KaTeX */}
                    {secFormulas.map(formula => {
                      const expr = formula.expression || formula.formulaText || '';
                      const desc = formula.description || formula.context || '';
                      const vars = formula.variables ?? [];
                      const katexHtml = renderKatexHtml(expr);
                      return (
                        <div key={formula.formulaId} className="dv-inline-formula">
                          <div className="dv-formula-head">
                            <Calculator size={14} />
                            <span>{formula.title || 'Formula'}</span>
                          </div>
                          {katexHtml ? (
                            <div className="dv-formula-katex" dangerouslySetInnerHTML={{ __html: katexHtml }} />
                          ) : (
                            expr && <code className="dv-formula-expr">{expr}</code>
                          )}
                          {desc && <p className="dv-formula-desc">{desc}</p>}
                          {vars.length > 0 && (
                            <div className="dv-formula-vars">
                              <div className="dv-formula-vars-header">Variables</div>
                              {vars.map((v, i) => (
                                <div key={i} className="dv-formula-var">
                                  <span className="dv-var-name">{v.name || v.variable || `Var ${i + 1}`}</span>
                                  <span className="dv-var-desc">{v.description}</span>
                                </div>
                              ))}
                            </div>
                          )}
                        </div>
                      );
                    })}
                  </div>
                );
              })}
            </div>
          </main>

          {/* Drag handle: right */}
          <div className="dv-drag-handle" onMouseDown={startDrag('right')} />

          {/* RIGHT: Context / Details Panel */}
          <aside className="dv-context-panel">
            <div className="dv-ctx-tabs">
              <button className={`dv-ctx-tab ${contextTab === 'definitions' ? 'active' : ''}`} onClick={() => setContextTab('definitions')}>
                <BookOpen size={14} /> Definitions
              </button>
              <button className={`dv-ctx-tab ${contextTab === 'info' ? 'active' : ''}`} onClick={() => setContextTab('info')}>
                <Info size={14} /> Details
              </button>
            </div>

            {/* Definitions tab */}
            {contextTab === 'definitions' && (
              <div className="dv-ctx-body">
                {activeSection ? (
                  <>
                    <div className="dv-ctx-section-name">{activeSection.title}</div>
                    {activeDefs.length > 0 ? activeDefs.map((d, i) => (
                      <div key={i} className="dv-ctx-def-card">
                        <div className="dv-ctx-def-term">{d.term}</div>
                        <div className="dv-ctx-def-text">{d.definition}</div>
                        {d.aliases.length > 0 && (
                          <div className="dv-ctx-def-aliases">
                            {d.aliases.map((a, j) => <span key={j}>{a}</span>)}
                          </div>
                        )}
                      </div>
                    )) : (
                      <p className="dv-ctx-empty">No definitions linked to this section.</p>
                    )}
                  </>
                ) : (
                  <p className="dv-ctx-empty">Click a section to see related definitions.</p>
                )}
              </div>
            )}

            {/* Details tab — keywords, canonical terms, hints, tables, formulas, pages, references */}
            {contextTab === 'info' && (
              <div className="dv-ctx-body">
                {activeSection ? (
                  <>
                    <div className="dv-ctx-section-name">{activeSection.title}</div>

                    {/* Basic info */}
                    <div className="dv-ctx-detail"><span>Level</span><span className="badge badge-primary">Level {activeSection.level}</span></div>
                    <div className="dv-ctx-detail"><span>Pages</span><span>{activeSection.printedPages.join(', ') || `${activeSection.pageRange.start}–${activeSection.pageRange.end}`}</span></div>
                    {activeSection.childSectionIds.length > 0 && (
                      <div className="dv-ctx-detail"><span>Sub-sections</span><span>{activeSection.childSectionIds.length}</span></div>
                    )}

                    {/* Keywords */}
                    {activeSection.keywords.length > 0 && (
                      <div className="dv-ctx-tags-section">
                        <span className="dv-ctx-tags-label"><Hash size={12} /> Keywords</span>
                        <div className="dv-ctx-tags">
                          {activeSection.keywords.map((k, i) => <span key={i} className="dv-tag dv-tag-keyword">{k}</span>)}
                        </div>
                      </div>
                    )}

                    {/* Canonical Terms */}
                    {activeSection.canonicalTerms.length > 0 && (
                      <div className="dv-ctx-tags-section">
                        <span className="dv-ctx-tags-label"><Tag size={12} /> Canonical Terms</span>
                        <div className="dv-ctx-tags">
                          {activeSection.canonicalTerms.map((t, i) => <span key={i} className="dv-tag dv-tag-canonical">{t}</span>)}
                        </div>
                      </div>
                    )}

                    {/* Guide Hints */}
                    {activeSection.guideHints.length > 0 && (
                      <div className="dv-ctx-tags-section">
                        <span className="dv-ctx-tags-label"><Lightbulb size={12} /> Guide Hints</span>
                        <div className="dv-ctx-hints-list">
                          {activeSection.guideHints.map((h, i) => (
                            <div key={i} className="dv-ctx-hint-item"><Lightbulb size={11} /> {h}</div>
                          ))}
                        </div>
                      </div>
                    )}

                    {/* References */}
                    {activeSection.references && activeSection.references.length > 0 && (
                      <div className="dv-ctx-tags-section">
                        <span className="dv-ctx-tags-label"><Link2 size={12} /> Cross-References ({activeSection.references.length})</span>
                        {activeSection.references.map((ref, i) => {
                          const targetSection = sectionMap.get(ref.section_ref_id);
                          const typeColors: Record<string, string> = {
                            'section': '#3B82F6',
                            'definition-section': '#8B5CF6',
                            'definition-term': '#EC4899',
                          };
                          const typeLabels: Record<string, string> = {
                            'section': 'Section',
                            'definition-section': 'Definitions',
                            'definition-term': 'Term',
                          };
                          return (
                            <div key={i} className="dv-ctx-ref-card" style={{ borderLeft: `3px solid ${typeColors[ref.reference_type] || '#6B7280'}` }}>
                              <div style={{ display: 'flex', alignItems: 'center', gap: 6, marginBottom: 4 }}>
                                <span className="badge" style={{ background: typeColors[ref.reference_type] || '#6B7280', color: '#fff', fontSize: 10, padding: '1px 6px', borderRadius: 4 }}>
                                  {typeLabels[ref.reference_type] || ref.reference_type}
                                </span>
                                {ref.explicit_page_mentions.length > 0 && (
                                  <span style={{ fontSize: 11, color: 'var(--gray-500)' }}>p. {ref.explicit_page_mentions.join(', ')}</span>
                                )}
                              </div>
                              {targetSection ? (
                                <button
                                  className="dv-ctx-ref-link"
                                  onClick={() => scrollToSection(ref.section_ref_id)}
                                  title={`Go to: ${targetSection.title}`}
                                >
                                  {targetSection.title}
                                </button>
                              ) : (
                                <span style={{ fontSize: 12, color: 'var(--gray-500)' }}>{ref.section_ref_id}</span>
                              )}
                              {ref.definition_term && (
                                <div style={{ fontSize: 11, color: '#8B5CF6', marginTop: 2 }}>Term: {ref.definition_term}</div>
                              )}
                              {ref.reference_quotes.length > 0 && (
                                <div style={{ fontSize: 11, color: 'var(--gray-400)', marginTop: 4, fontStyle: 'italic', lineHeight: 1.4 }}>
                                  "{ref.reference_quotes[0].slice(0, 120)}{ref.reference_quotes[0].length > 120 ? '...' : ''}"
                                </div>
                              )}
                            </div>
                          );
                        })}
                      </div>
                    )}

                    <button className="btn btn-primary btn-sm" style={{ marginTop: 16, width: '100%', justifyContent: 'center' }}
                      onClick={() => navigate(`/documents/${documentId}/sections/${activeSection.sectionId}/edit`)}>
                      <Pencil size={14} /> Edit Section
                    </button>
                  </>
                ) : (
                  <p className="dv-ctx-empty">Click a section to see details.</p>
                )}
              </div>
            )}
          </aside>
        </div>
      )}
    </div>
  );
}
