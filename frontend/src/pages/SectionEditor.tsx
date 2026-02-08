import { useState, useEffect } from 'react';
import { useParams, useNavigate, Link } from 'react-router-dom';
import { useQuery, useMutation } from '@tanstack/react-query';
import { documentsApi } from '../services/api';
import {
  ArrowLeft, Save, Plus, X, Tag, Hash, Lightbulb,
  FileText, ChevronDown, ChevronRight, Table2, Calculator, Trash2, Link2
} from 'lucide-react';
import type { Section, Table, Formula, FormulaVariable, SectionReference } from '../types';
import './SectionEditor.css';

export default function SectionEditor() {
  const { documentId, sectionId } = useParams<{ documentId: string; sectionId: string }>();
  const navigate = useNavigate();

  const { data: section } = useQuery({
    queryKey: ['section', documentId, sectionId],
    queryFn: () => documentsApi.getSection(documentId!, sectionId!),
    enabled: !!documentId && !!sectionId,
  });

  const { data: doc } = useQuery({
    queryKey: ['document', documentId],
    queryFn: () => documentsApi.getDocument(documentId!),
    enabled: !!documentId,
  });

  const [title, setTitle] = useState('');
  const [content, setContent] = useState('');
  const [keywords, setKeywords] = useState<string[]>([]);
  const [canonicalTerms, setCanonicalTerms] = useState<string[]>([]);
  const [guideHints, setGuideHints] = useState<string[]>([]);
  const [newKeyword, setNewKeyword] = useState('');
  const [newCanonicalTerm, setNewCanonicalTerm] = useState('');
  const [newGuideHint, setNewGuideHint] = useState('');
  const [expandedPanels, setExpandedPanels] = useState<Set<string>>(new Set(['content', 'keywords', 'canonical', 'hints', 'tables', 'formulas', 'references']));
  const [isSaved, setIsSaved] = useState(false);

  // Table editing state
  const [sectionTables, setSectionTables] = useState<Table[]>([]);
  // Formula editing state
  const [sectionFormulas, setSectionFormulas] = useState<Formula[]>([]);
  // References editing state
  const [sectionReferences, setSectionReferences] = useState<SectionReference[]>([]);

  useEffect(() => {
    if (section) {
      setTitle(section.title);
      setContent(section.content || section.sectionText || '');
      setKeywords(section.keywords || []);
      setCanonicalTerms(section.canonicalTerms || []);
      setGuideHints(section.guideHints || []);
      setSectionReferences(section.references || []);
    }
  }, [section]);

  // Load tables and formulas for this section
  useEffect(() => {
    if (doc && sectionId) {
      const secTables = doc.tables.filter(t => t.sectionId === sectionId);
      const secFormulas = doc.formulas.filter(f => f.sectionId === sectionId);
      setSectionTables(secTables);
      setSectionFormulas(secFormulas);
    }
  }, [doc, sectionId]);

  const updateMutation = useMutation({
    mutationFn: (data: Section) => documentsApi.updateSection(documentId!, sectionId!, data),
    onSuccess: () => {
      setIsSaved(true);
      setTimeout(() => setIsSaved(false), 2000);
    },
  });

  const updateTableMutation = useMutation({
    mutationFn: (table: Table) => documentsApi.updateTable(documentId!, table.tableId, table),
  });

  const togglePanel = (panel: string) => {
    setExpandedPanels(prev => {
      const next = new Set(prev);
      next.has(panel) ? next.delete(panel) : next.add(panel);
      return next;
    });
  };

  if (!section) {
    return <div className="loading-container"><div className="spinner"></div><p>Loading section...</p></div>;
  }

  const handleSave = async () => {
    // Save section content
    updateMutation.mutate({
      ...section,
      title,
      content,
      keywords,
      canonicalTerms,
      guideHints,
      references: sectionReferences,
    } as Section);

    // Save each modified table
    for (const table of sectionTables) {
      try {
        await updateTableMutation.mutateAsync(table);
      } catch (e) {
        console.error('Failed to save table', table.tableId, e);
      }
    }
  };

  const addItem = (list: string[], setList: (v: string[]) => void, value: string, setValue: (v: string) => void) => {
    if (value.trim()) {
      setList([...list, value.trim()]);
      setValue('');
    }
  };

  const removeItem = (list: string[], setList: (v: string[]) => void, index: number) => {
    setList(list.filter((_, i) => i !== index));
  };

  // ── Table helpers ──
  const updateTableHeader = (tableIdx: number, colIdx: number, value: string) => {
    setSectionTables(prev => {
      const updated = [...prev];
      const t = { ...updated[tableIdx], headers: [...updated[tableIdx].headers] };
      t.headers[colIdx] = value;
      updated[tableIdx] = t;
      return updated;
    });
  };

  const updateTableCell = (tableIdx: number, rowIdx: number, colIdx: number, value: string) => {
    setSectionTables(prev => {
      const updated = [...prev];
      const t = { ...updated[tableIdx], rows: updated[tableIdx].rows.map(r => [...r]) };
      t.rows[rowIdx][colIdx] = value;
      updated[tableIdx] = t;
      return updated;
    });
  };

  const addTableRow = (tableIdx: number) => {
    setSectionTables(prev => {
      const updated = [...prev];
      const t = { ...updated[tableIdx], rows: [...updated[tableIdx].rows, new Array(updated[tableIdx].headers.length).fill('')] };
      updated[tableIdx] = t;
      return updated;
    });
  };

  const deleteTableRow = (tableIdx: number, rowIdx: number) => {
    setSectionTables(prev => {
      const updated = [...prev];
      const t = { ...updated[tableIdx], rows: updated[tableIdx].rows.filter((_, i) => i !== rowIdx) };
      updated[tableIdx] = t;
      return updated;
    });
  };

  const addTableColumn = (tableIdx: number) => {
    setSectionTables(prev => {
      const updated = [...prev];
      const t = {
        ...updated[tableIdx],
        headers: [...updated[tableIdx].headers, `Column ${updated[tableIdx].headers.length + 1}`],
        rows: updated[tableIdx].rows.map(r => [...r, '']),
      };
      updated[tableIdx] = t;
      return updated;
    });
  };

  const deleteTableColumn = (tableIdx: number, colIdx: number) => {
    setSectionTables(prev => {
      const updated = [...prev];
      const t = {
        ...updated[tableIdx],
        headers: updated[tableIdx].headers.filter((_, i) => i !== colIdx),
        rows: updated[tableIdx].rows.map(r => r.filter((_, i) => i !== colIdx)),
      };
      updated[tableIdx] = t;
      return updated;
    });
  };

  const updateTableTitle = (tableIdx: number, value: string) => {
    setSectionTables(prev => {
      const updated = [...prev];
      updated[tableIdx] = { ...updated[tableIdx], title: value };
      return updated;
    });
  };

  // ── Formula helpers ──
  const updateFormulaField = (fIdx: number, field: keyof Formula, value: string) => {
    setSectionFormulas(prev => {
      const updated = [...prev];
      updated[fIdx] = { ...updated[fIdx], [field]: value };
      return updated;
    });
  };

  const addFormulaVariable = (fIdx: number) => {
    setSectionFormulas(prev => {
      const updated = [...prev];
      const f = { ...updated[fIdx], variables: [...updated[fIdx].variables, { name: '', description: '', type: 'number', defaultValue: '' }] };
      updated[fIdx] = f;
      return updated;
    });
  };

  const updateFormulaVariable = (fIdx: number, vIdx: number, field: keyof FormulaVariable, value: string) => {
    setSectionFormulas(prev => {
      const updated = [...prev];
      const f = { ...updated[fIdx], variables: updated[fIdx].variables.map((v, i) => i === vIdx ? { ...v, [field]: value } : v) };
      updated[fIdx] = f;
      return updated;
    });
  };

  const deleteFormulaVariable = (fIdx: number, vIdx: number) => {
    setSectionFormulas(prev => {
      const updated = [...prev];
      const f = { ...updated[fIdx], variables: updated[fIdx].variables.filter((_, i) => i !== vIdx) };
      updated[fIdx] = f;
      return updated;
    });
  };

  return (
    <div className="se-shell">
      {/* Header */}
      <header className="se-header">
        <Link to={`/documents/${documentId}`} className="se-back">
          <ArrowLeft size={16} /> Back
        </Link>
        <div className="se-header-center">
          <span className="se-header-label">Editing Section</span>
          <span className="se-header-title">{section.title}</span>
        </div>
        <div className="se-header-actions">
          {isSaved && <span className="se-saved-badge">Saved!</span>}
          <button className="btn btn-secondary btn-sm" onClick={() => navigate(`/documents/${documentId}`)}>Cancel</button>
          <button className="btn btn-primary btn-sm" onClick={handleSave} disabled={updateMutation.isPending}>
            <Save size={14} /> {updateMutation.isPending ? 'Saving...' : 'Save'}
          </button>
        </div>
      </header>

      {/* Body */}
      <div className="se-body">
        {/* Sidebar Info */}
        <aside className="se-sidebar">
          <div className="se-info-card">
            <div className="se-info-label">Level</div>
            <span className="badge badge-primary">Level {section.level}</span>
          </div>
          <div className="se-info-card">
            <div className="se-info-label">Path</div>
            <div className="se-info-path">{section.sectionPath}</div>
          </div>
          <div className="se-info-card">
            <div className="se-info-label">Pages</div>
            <div className="se-info-value">{section.printedPages.join(', ') || `${section.pageRange.start}–${section.pageRange.end}`}</div>
          </div>
          {section.childSectionIds.length > 0 && (
            <div className="se-info-card">
              <div className="se-info-label">Sub-sections</div>
              <div className="se-info-value">{section.childSectionIds.length}</div>
            </div>
          )}
          <div className="se-info-card">
            <div className="se-info-label">Tables</div>
            <div className="se-info-value">{sectionTables.length}</div>
          </div>
          <div className="se-info-card">
            <div className="se-info-label">Formulas</div>
            <div className="se-info-value">{sectionFormulas.length}</div>
          </div>
          <div className="se-info-card">
            <div className="se-info-label">References</div>
            <div className="se-info-value">{sectionReferences.length}</div>
          </div>
        </aside>

        {/* Main editor */}
        <main className="se-main">
          {/* Title */}
          <div className="se-field">
            <label className="se-field-label">Section Title</label>
            <input
              type="text"
              className="se-input"
              value={title}
              onChange={(e) => setTitle(e.target.value)}
            />
          </div>

          {/* Content Block */}
          <div className="se-panel">
            <button className="se-panel-head" onClick={() => togglePanel('content')}>
              {expandedPanels.has('content') ? <ChevronDown size={16} /> : <ChevronRight size={16} />}
              <FileText size={16} />
              <span>Content</span>
            </button>
            {expandedPanels.has('content') && (
              <div className="se-panel-body">
                <textarea
                  className="se-textarea"
                  value={content}
                  onChange={(e) => setContent(e.target.value)}
                  rows={12}
                  placeholder="Section content..."
                />
              </div>
            )}
          </div>

          {/* ── Tables Block ── */}
          <div className="se-panel">
            <button className="se-panel-head" onClick={() => togglePanel('tables')}>
              {expandedPanels.has('tables') ? <ChevronDown size={16} /> : <ChevronRight size={16} />}
              <Table2 size={16} />
              <span>Tables</span>
              <span className="se-panel-count">{sectionTables.length}</span>
            </button>
            {expandedPanels.has('tables') && (
              <div className="se-panel-body">
                {sectionTables.length === 0 && (
                  <p className="se-empty-msg">No tables in this section.</p>
                )}
                {sectionTables.map((table, tIdx) => (
                  <div key={table.tableId} className="se-table-editor">
                    {/* Table title */}
                    <div className="se-table-title-row">
                      <input
                        type="text"
                        className="se-table-title-input"
                        value={table.title || ''}
                        onChange={(e) => updateTableTitle(tIdx, e.target.value)}
                        placeholder="Table title..."
                      />
                      <div className="se-table-actions">
                        <button className="btn btn-ghost btn-sm" onClick={() => addTableColumn(tIdx)} title="Add column">
                          <Plus size={12} /> Col
                        </button>
                        <button className="btn btn-ghost btn-sm" onClick={() => addTableRow(tIdx)} title="Add row">
                          <Plus size={12} /> Row
                        </button>
                      </div>
                    </div>

                    {/* Table grid */}
                    <div className="se-table-scroll">
                      <table className="se-editable-table">
                        <thead>
                          <tr>
                            <th className="se-row-num">#</th>
                            {table.headers.map((h, cIdx) => (
                              <th key={cIdx}>
                                <div className="se-th-cell">
                                  <input
                                    type="text"
                                    value={h}
                                    onChange={(e) => updateTableHeader(tIdx, cIdx, e.target.value)}
                                    className="se-th-input"
                                  />
                                  {table.headers.length > 1 && (
                                    <button className="se-col-del" onClick={() => deleteTableColumn(tIdx, cIdx)} title="Delete column">
                                      <X size={10} />
                                    </button>
                                  )}
                                </div>
                              </th>
                            ))}
                            <th className="se-row-actions-head"></th>
                          </tr>
                        </thead>
                        <tbody>
                          {table.rows.map((row, rIdx) => (
                            <tr key={rIdx}>
                              <td className="se-row-num">{rIdx + 1}</td>
                              {row.map((cell, cIdx) => (
                                <td key={cIdx}>
                                  <input
                                    type="text"
                                    value={cell}
                                    onChange={(e) => updateTableCell(tIdx, rIdx, cIdx, e.target.value)}
                                    className="se-cell-input"
                                  />
                                </td>
                              ))}
                              <td className="se-row-actions">
                                <button className="se-row-del" onClick={() => deleteTableRow(tIdx, rIdx)} title="Delete row">
                                  <Trash2 size={12} />
                                </button>
                              </td>
                            </tr>
                          ))}
                        </tbody>
                      </table>
                    </div>
                    {table.rows.length === 0 && (
                      <div className="se-table-empty">
                        <button className="btn btn-ghost btn-sm" onClick={() => addTableRow(tIdx)}>
                          <Plus size={14} /> Add first row
                        </button>
                      </div>
                    )}
                  </div>
                ))}
              </div>
            )}
          </div>

          {/* ── Formulas Block ── */}
          <div className="se-panel">
            <button className="se-panel-head" onClick={() => togglePanel('formulas')}>
              {expandedPanels.has('formulas') ? <ChevronDown size={16} /> : <ChevronRight size={16} />}
              <Calculator size={16} />
              <span>Formulas</span>
              <span className="se-panel-count">{sectionFormulas.length}</span>
            </button>
            {expandedPanels.has('formulas') && (
              <div className="se-panel-body">
                {sectionFormulas.length === 0 && (
                  <p className="se-empty-msg">No formulas in this section.</p>
                )}
                {sectionFormulas.map((formula, fIdx) => {
                  const exprValue = formula.expression || formula.formulaText || '';
                  const descValue = formula.description || formula.context || '';
                  return (
                  <div key={formula.formulaId} className="se-formula-editor">
                    <div className="se-formula-header">
                      <Calculator size={14} />
                      <input
                        type="text"
                        className="se-formula-title-input"
                        value={formula.title || ''}
                        onChange={(e) => updateFormulaField(fIdx, 'title', e.target.value)}
                        placeholder="Formula title..."
                      />
                    </div>

                    <div className="se-formula-field">
                      <label className="se-formula-label">Expression</label>
                      <input
                        type="text"
                        className="se-formula-expr-input"
                        value={exprValue}
                        onChange={(e) => {
                          updateFormulaField(fIdx, 'expression', e.target.value);
                          // Also update formulaText for raw-format compat
                          if (formula.formulaText !== undefined) updateFormulaField(fIdx, 'formulaText' as any, e.target.value);
                        }}
                        placeholder="e.g. premium = base_rate * age_factor * sum_insured"
                      />
                    </div>

                    <div className="se-formula-field">
                      <label className="se-formula-label">Description</label>
                      <textarea
                        className="se-formula-desc-input"
                        value={descValue}
                        onChange={(e) => {
                          updateFormulaField(fIdx, 'description', e.target.value);
                          if (formula.context !== undefined) updateFormulaField(fIdx, 'context' as any, e.target.value);
                        }}
                        rows={2}
                        placeholder="What this formula calculates..."
                      />
                    </div>

                    {/* Variables */}
                    <div className="se-formula-vars-section">
                      <div className="se-formula-vars-head">
                        <span>Variables ({(formula.variables ?? []).length})</span>
                        <button className="btn btn-ghost btn-sm" onClick={() => addFormulaVariable(fIdx)}>
                          <Plus size={12} /> Add
                        </button>
                      </div>
                      {(formula.variables ?? []).length > 0 && (
                        <table className="se-formula-vars-table">
                          <thead>
                            <tr>
                              <th>Name</th>
                              <th>Type</th>
                              <th>Description</th>
                              <th>Default</th>
                              <th></th>
                            </tr>
                          </thead>
                          <tbody>
                            {(formula.variables ?? []).map((v, vIdx) => (
                              <tr key={vIdx}>
                                <td>
                                  <input type="text" value={v.name || v.variable || ''} onChange={(e) => updateFormulaVariable(fIdx, vIdx, 'name', e.target.value)}
                                    className="se-var-input" placeholder="name" />
                                </td>
                                <td>
                                  <select value={v.type || 'number'} onChange={(e) => updateFormulaVariable(fIdx, vIdx, 'type', e.target.value)} className="se-var-select">
                                    <option value="number">number</option>
                                    <option value="string">string</option>
                                    <option value="percentage">percentage</option>
                                    <option value="currency">currency</option>
                                    <option value="boolean">boolean</option>
                                  </select>
                                </td>
                                <td>
                                  <input type="text" value={v.description || ''} onChange={(e) => updateFormulaVariable(fIdx, vIdx, 'description', e.target.value)}
                                    className="se-var-input" placeholder="description" />
                                </td>
                                <td>
                                  <input type="text" value={v.defaultValue || ''} onChange={(e) => updateFormulaVariable(fIdx, vIdx, 'defaultValue', e.target.value)}
                                    className="se-var-input" placeholder="default" />
                                </td>
                                <td>
                                  <button className="se-var-del" onClick={() => deleteFormulaVariable(fIdx, vIdx)}><X size={12} /></button>
                                </td>
                              </tr>
                            ))}
                          </tbody>
                        </table>
                      )}
                    </div>
                  </div>
                  );
                })}
              </div>
            )}
          </div>

          {/* Keywords Block */}
          <div className="se-panel">
            <button className="se-panel-head" onClick={() => togglePanel('keywords')}>
              {expandedPanels.has('keywords') ? <ChevronDown size={16} /> : <ChevronRight size={16} />}
              <Hash size={16} />
              <span>Keywords</span>
              <span className="se-panel-count">{keywords.length}</span>
            </button>
            {expandedPanels.has('keywords') && (
              <div className="se-panel-body">
                <div className="se-tags">
                  {keywords.map((kw, i) => (
                    <span key={i} className="se-tag se-tag-keyword">
                      {kw}
                      <button onClick={() => removeItem(keywords, setKeywords, i)}><X size={12} /></button>
                    </span>
                  ))}
                </div>
                <div className="se-tag-input">
                  <input
                    type="text"
                    placeholder="Add keyword..."
                    value={newKeyword}
                    onChange={(e) => setNewKeyword(e.target.value)}
                    onKeyDown={(e) => e.key === 'Enter' && addItem(keywords, setKeywords, newKeyword, setNewKeyword)}
                  />
                  <button className="btn btn-ghost btn-sm" onClick={() => addItem(keywords, setKeywords, newKeyword, setNewKeyword)}>
                    <Plus size={14} /> Add
                  </button>
                </div>
              </div>
            )}
          </div>

          {/* Canonical Terms Block */}
          <div className="se-panel">
            <button className="se-panel-head" onClick={() => togglePanel('canonical')}>
              {expandedPanels.has('canonical') ? <ChevronDown size={16} /> : <ChevronRight size={16} />}
              <Tag size={16} />
              <span>Canonical Terms</span>
              <span className="se-panel-count">{canonicalTerms.length}</span>
            </button>
            {expandedPanels.has('canonical') && (
              <div className="se-panel-body">
                <div className="se-tags">
                  {canonicalTerms.map((ct, i) => (
                    <span key={i} className="se-tag se-tag-canonical">
                      {ct}
                      <button onClick={() => removeItem(canonicalTerms, setCanonicalTerms, i)}><X size={12} /></button>
                    </span>
                  ))}
                </div>
                <div className="se-tag-input">
                  <input
                    type="text"
                    placeholder="Add canonical term..."
                    value={newCanonicalTerm}
                    onChange={(e) => setNewCanonicalTerm(e.target.value)}
                    onKeyDown={(e) => e.key === 'Enter' && addItem(canonicalTerms, setCanonicalTerms, newCanonicalTerm, setNewCanonicalTerm)}
                  />
                  <button className="btn btn-ghost btn-sm" onClick={() => addItem(canonicalTerms, setCanonicalTerms, newCanonicalTerm, setNewCanonicalTerm)}>
                    <Plus size={14} /> Add
                  </button>
                </div>
              </div>
            )}
          </div>

          {/* Guide Hints Block */}
          <div className="se-panel">
            <button className="se-panel-head" onClick={() => togglePanel('hints')}>
              {expandedPanels.has('hints') ? <ChevronDown size={16} /> : <ChevronRight size={16} />}
              <Lightbulb size={16} />
              <span>Guide Hints</span>
              <span className="se-panel-count">{guideHints.length}</span>
            </button>
            {expandedPanels.has('hints') && (
              <div className="se-panel-body">
                <div className="se-hints">
                  {guideHints.map((hint, i) => (
                    <div key={i} className="se-hint-item">
                      <Lightbulb size={14} />
                      <span>{hint}</span>
                      <button onClick={() => removeItem(guideHints, setGuideHints, i)}><X size={14} /></button>
                    </div>
                  ))}
                </div>
                <div className="se-tag-input">
                  <textarea
                    placeholder="Add guide hint..."
                    value={newGuideHint}
                    onChange={(e) => setNewGuideHint(e.target.value)}
                    rows={2}
                  />
                  <button className="btn btn-ghost btn-sm" onClick={() => addItem(guideHints, setGuideHints, newGuideHint, setNewGuideHint)}>
                    <Plus size={14} /> Add
                  </button>
                </div>
              </div>
            )}
          </div>

          {/* ── References Block ── */}
          <div className="se-panel">
            <button className="se-panel-head" onClick={() => togglePanel('references')}>
              {expandedPanels.has('references') ? <ChevronDown size={16} /> : <ChevronRight size={16} />}
              <Link2 size={16} />
              <span>Cross-References</span>
              <span className="se-panel-count">{sectionReferences.length}</span>
            </button>
            {expandedPanels.has('references') && (
              <div className="se-panel-body">
                {sectionReferences.length === 0 && (
                  <p className="se-empty-msg">No cross-references in this section.</p>
                )}
                {sectionReferences.map((ref, rIdx) => {
                  const typeColors: Record<string, string> = {
                    'section': '#3B82F6',
                    'definition-section': '#8B5CF6',
                    'definition-term': '#EC4899',
                  };
                  return (
                    <div key={rIdx} className="se-ref-card" style={{ borderLeft: `3px solid ${typeColors[ref.reference_type] || '#6B7280'}` }}>
                      <div className="se-ref-header">
                        <span className="se-ref-number">#{rIdx + 1}</span>
                        <button className="se-ref-del" onClick={() => {
                          setSectionReferences(prev => prev.filter((_, i) => i !== rIdx));
                        }} title="Remove reference"><Trash2 size={14} /></button>
                      </div>

                      <div className="se-ref-fields">
                        {/* Reference Type — shown first */}
                        <div className="se-ref-field">
                          <label>Reference Type</label>
                          <select
                            value={ref.reference_type}
                            onChange={e => {
                              const newType = e.target.value as SectionReference['reference_type'];
                              setSectionReferences(prev =>
                                prev.map((r, i) => {
                                  if (i !== rIdx) return r;
                                  const updated = { ...r, reference_type: newType };
                                  if (newType === 'definition-section') {
                                    updated.section_ref_id = doc?.definitions?.definitionsSectionId || '';
                                    updated.definition_term = null;
                                  } else if (newType === 'definition-term') {
                                    updated.section_ref_id = doc?.definitions?.definitionsSectionId || '';
                                  } else {
                                    updated.definition_term = null;
                                  }
                                  return updated;
                                })
                              );
                            }}
                            className="se-ref-select"
                          >
                            <option value="section">Section</option>
                            <option value="definition-section">Definition Section</option>
                            <option value="definition-term">Definition Term</option>
                          </select>
                        </div>

                        {/* Context-dependent target */}
                        {ref.reference_type === 'section' && (
                          <div className="se-ref-field">
                            <label>Referenced Section</label>
                            <select
                              value={ref.section_ref_id}
                              onChange={e => {
                                setSectionReferences(prev =>
                                  prev.map((r, i) => i === rIdx ? { ...r, section_ref_id: e.target.value } : r)
                                );
                              }}
                              className="se-ref-select"
                            >
                              <option value="">— Select a section —</option>
                              {(doc?.sections || []).map(s => (
                                <option key={s.sectionId} value={s.sectionId}>{s.title}</option>
                              ))}
                            </select>
                          </div>
                        )}

                        {ref.reference_type === 'definition-term' && (
                          <div className="se-ref-field">
                            <label>Definition Term</label>
                            <select
                              value={ref.definition_term || ''}
                              onChange={e => {
                                setSectionReferences(prev =>
                                  prev.map((r, i) => i === rIdx ? { ...r, definition_term: e.target.value || null } : r)
                                );
                              }}
                              className="se-ref-select"
                            >
                              <option value="">— Select a definition —</option>
                              {(doc?.definitions?.terms || []).map((d, di) => (
                                <option key={di} value={d.term}>{d.term}</option>
                              ))}
                            </select>
                          </div>
                        )}

                        {ref.reference_type === 'definition-section' && (
                          <div className="se-ref-field">
                            <label>Definitions Section</label>
                            <input
                              type="text"
                              value={(() => {
                                const defSecId = doc?.definitions?.definitionsSectionId || '';
                                const defSec = doc?.sections.find(s => s.sectionId === defSecId);
                                return defSec ? defSec.title : defSecId;
                              })()}
                              readOnly
                              className="se-ref-input"
                              style={{ background: '#f1f5f9', cursor: 'default' }}
                            />
                          </div>
                        )}

                        <div className="se-ref-field">
                          <label>Page Mentions</label>
                          <input
                            type="text"
                            value={ref.explicit_page_mentions.join(', ')}
                            onChange={e => {
                              const pages = e.target.value
                                .split(/[,\s]+/)
                                .map(s => parseInt(s.trim(), 10))
                                .filter(n => !isNaN(n));
                              setSectionReferences(prev =>
                                prev.map((r, i) => i === rIdx ? { ...r, explicit_page_mentions: pages } : r)
                              );
                            }}
                            className="se-ref-input"
                            placeholder="e.g. 19, 20, 21"
                          />
                        </div>

                        <div className="se-ref-field se-ref-field-full">
                          <label>Quote / Context</label>
                          <textarea
                            value={ref.reference_quotes.join('\n')}
                            onChange={e => {
                              const text = e.target.value;
                              setSectionReferences(prev =>
                                prev.map((r, i) =>
                                  i === rIdx
                                    ? { ...r, reference_quotes: text ? [text] : [] }
                                    : r
                                )
                              );
                            }}
                            className="se-ref-quote-input"
                            rows={3}
                            placeholder="Relevant quote or context from the document..."
                          />
                        </div>
                      </div>
                    </div>
                  );
                })}

                <button
                  className="btn btn-ghost btn-sm se-ref-add-btn"
                  onClick={() => {
                    setSectionReferences(prev => [
                      ...prev,
                      {
                        section_ref_id: '',
                        reference_type: 'section',
                        explicit_page_mentions: [],
                        definition_term: null,
                        reference_quotes: [],
                      },
                    ]);
                  }}
                >
                  <Plus size={14} /> Add Cross-Reference
                </button>
              </div>
            )}
          </div>
        </main>
      </div>
    </div>
  );
}
