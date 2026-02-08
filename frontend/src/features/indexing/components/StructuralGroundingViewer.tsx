import React, { useState, useEffect, useMemo } from 'react';
import {
  Network, ChevronRight, Layers, Hash, Link2, Table2,
  ChevronDown, ChevronUp, Download, Eye, Pencil,
  ArrowRight, Compass, Zap, Search,
} from 'lucide-react';
import { indexingApi } from '../../../services/indexingApi';
import type { StructuralGrounding, HierarchyNode } from '../../../types/grounding';
import './StructuralGroundingViewer.css';

interface StructuralGroundingViewerProps {
  docId: string;
}

export const StructuralGroundingViewer: React.FC<StructuralGroundingViewerProps> = ({ docId }) => {
  const [grounding, setGrounding] = useState<StructuralGrounding | null>(null);
  const [isLoading, setIsLoading] = useState(true);
  const [isEditMode, setIsEditMode] = useState(false);
  const [hasChanges, setHasChanges] = useState(false);
  const [expandedNodes, setExpandedNodes] = useState<Set<string>>(new Set());
  const [treeFilter, setTreeFilter] = useState('');
  const [xrefLimit, setXrefLimit] = useState(8);

  useEffect(() => { loadGrounding(); }, [docId]);

  const loadGrounding = async () => {
    try {
      setIsLoading(true);
      const response = await indexingApi.getStructuralGrounding(docId);
      setGrounding(response.data as StructuralGrounding);
    } catch (error) {
      console.error('Error loading structural grounding:', error);
    } finally {
      setIsLoading(false);
    }
  };

  const handleSave = async () => {
    if (!grounding) return;
    try {
      await indexingApi.updateStructuralGrounding(docId, grounding);
      setHasChanges(false);
    } catch (error) {
      console.error('Error saving grounding:', error);
    }
  };

  const handleDiscard = () => {
    if (confirm('Discard all changes?')) {
      loadGrounding();
      setHasChanges(false);
      setIsEditMode(false);
    }
  };

  const handleExport = () => {
    if (!grounding) return;
    const blob = new Blob([JSON.stringify(grounding, null, 2)], { type: 'application/json' });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = `structural-grounding-${docId}.json`;
    a.click();
    URL.revokeObjectURL(url);
  };

  const hierarchy = grounding?.section_hierarchy ?? [];
  const rootNodes = useMemo(() => hierarchy.filter(n => !n.parentId), [hierarchy]);

  // Filtered cross-references
  const crossRefs = grounding?.cross_references ?? [];

  const toggleNode = (nodeId: string) => {
    setExpandedNodes(prev => {
      const next = new Set(prev);
      next.has(nodeId) ? next.delete(nodeId) : next.add(nodeId);
      return next;
    });
  };

  const expandAll = () => setExpandedNodes(new Set(hierarchy.map(n => n.sectionId)));
  const collapseAll = () => setExpandedNodes(new Set());

  /* ─── Tree Node ─── */
  const renderNode = (node: HierarchyNode, allNodes: HierarchyNode[], keyPrefix: string) => {
    const uniqueKey = `${keyPrefix}${node.sectionId}`;
    const isExpanded = expandedNodes.has(node.sectionId);
    const hasChildren = (node.children?.length ?? 0) > 0;
    const levelCls = node.level === 1 ? 'l1' : node.level === 2 ? 'l2' : 'l3';

    // Filter: hide nodes that don't match (unless they have matching descendants)
    if (treeFilter) {
      const q = treeFilter.toLowerCase();
      const matches = node.title.toLowerCase().includes(q);
      const childMatches = hasChildren && (node.children ?? []).some(childId => {
        const c = allNodes.find(n => n.sectionId === childId);
        return c && c.title.toLowerCase().includes(q);
      });
      if (!matches && !childMatches) return null;
    }

    return (
      <div key={uniqueKey} className="sgv-tree-node">
        <div className="sgv-tree-row" onClick={() => hasChildren && toggleNode(node.sectionId)}>
          <span className={`sgv-tree-toggle ${hasChildren ? (isExpanded ? 'expanded' : '') : 'placeholder'}`}>
            <ChevronRight size={14} />
          </span>
          <span className={`sgv-tree-level ${levelCls}`}>L{node.level}</span>
          <span className={`sgv-tree-title level-${node.level}`}>{node.title}</span>
          {hasChildren && (
            <span className="sgv-tree-badge">{node.children?.length ?? 0}</span>
          )}
        </div>
        {isExpanded && hasChildren && (
          <div className="sgv-tree-children">
            {(node.children ?? []).map((childId, ci) => {
              const child = allNodes.find(n => n.sectionId === childId);
              return child ? renderNode(child, allNodes, `${uniqueKey}::${ci}::`) : null;
            })}
          </div>
        )}
      </div>
    );
  };

  /* ─── Cross-Reference type → colour ─── */
  const xrefBadgeClass = (type: string) => {
    switch (type) {
      case 'parent_child': return 'badge badge-info';
      case 'definition_reference': return 'badge badge-primary';
      case 'exclusion_reference': return 'badge badge-error';
      case 'process_reference': return 'badge badge-success';
      default: return 'badge';
    }
  };

  /* ─── Loading ─── */
  if (isLoading) {
    return (
      <div className="loading-container">
        <div className="spinner" />
        <p>Loading structural grounding&hellip;</p>
      </div>
    );
  }

  if (!grounding) {
    return (
      <div className="sgv-empty">
        <div className="sgv-empty-icon"><Network size={48} /></div>
        <div className="sgv-empty-text">No structural grounding found for this document.</div>
      </div>
    );
  }

  const counts = grounding.meta?.counts;
  const intents = Object.entries(grounding.navigation_map?.by_intent ?? {});
  const quickAccess = grounding.navigation_map?.quick_access ?? [];

  return (
    <div className="sgv">
      {/* Title */}
      <h2 className="sgv-title"><Network size={22} /> Structural Grounding</h2>
      <p className="sgv-subtitle">
        Version {grounding.meta?.version ?? '—'} &middot; Generated {grounding.meta?.generated ? new Date(grounding.meta.generated).toLocaleString() : 'N/A'}
      </p>

      {/* Toolbar */}
      <div className="sgv-toolbar">
        <div className="sgv-toolbar-group">
          <button className={`btn btn-sm ${isEditMode ? 'btn-primary' : 'btn-secondary'}`} onClick={() => setIsEditMode(!isEditMode)}>
            {isEditMode ? <><Eye size={14} /> View</> : <><Pencil size={14} /> Edit</>}
          </button>
          <button className="btn btn-secondary btn-sm" onClick={handleExport}><Download size={14} /> Export</button>
          {isEditMode && hasChanges && (
            <>
              <button className="btn btn-primary btn-sm" onClick={handleSave}>Save</button>
              <button className="btn btn-ghost btn-sm" onClick={handleDiscard}>Discard</button>
            </>
          )}
        </div>
      </div>

      {/* Stats */}
      <div className="sgv-stats">
        <div className="sgv-stat">
          <div className="sgv-stat-icon purple"><Layers size={16} /></div>
          <span className="sgv-stat-value">{counts?.level_1 ?? 0}</span> Level 1
        </div>
        <div className="sgv-stat">
          <div className="sgv-stat-icon blue"><Layers size={16} /></div>
          <span className="sgv-stat-value">{counts?.level_2 ?? 0}</span> Level 2
        </div>
        <div className="sgv-stat">
          <div className="sgv-stat-icon green"><Layers size={16} /></div>
          <span className="sgv-stat-value">{counts?.level_3 ?? 0}</span> Level 3
        </div>
        <div className="sgv-stat">
          <div className="sgv-stat-icon amber"><Hash size={16} /></div>
          <span className="sgv-stat-value">{counts?.total_sections ?? 0}</span> Total
        </div>
        <div className="sgv-stat">
          <div className="sgv-stat-icon rose"><Link2 size={16} /></div>
          <span className="sgv-stat-value">{counts?.cross_references ?? 0}</span> Cross-Refs
        </div>
        <div className="sgv-stat">
          <div className="sgv-stat-icon teal"><Table2 size={16} /></div>
          <span className="sgv-stat-value">{counts?.tables ?? 0}</span> Tables
        </div>
      </div>

      {/* Section Hierarchy */}
      <div className="sgv-section">
        <div className="sgv-section-header">
          <div className="sgv-section-title"><Layers size={16} /> Section Hierarchy</div>
          <div className="sgv-toolbar-group">
            <div className="vgv-search-wrap" style={{ maxWidth: 220 }}>
              <span className="vgv-search-icon"><Search size={14} /></span>
              <input
                className="vgv-search"
                placeholder="Filter sections..."
                value={treeFilter}
                onChange={e => setTreeFilter(e.target.value)}
              />
            </div>
            <button className="btn btn-ghost btn-sm" onClick={expandAll}><ChevronDown size={14} /> Expand</button>
            <button className="btn btn-ghost btn-sm" onClick={collapseAll}><ChevronUp size={14} /> Collapse</button>
          </div>
        </div>
        <div className="sgv-section-body">
          {rootNodes.length === 0 ? (
            <div className="sgv-empty"><div className="sgv-empty-text">No sections found.</div></div>
          ) : (
            rootNodes.map((node, idx) => renderNode(node, hierarchy, `r${idx}::`))
          )}
        </div>
      </div>

      {/* Navigation Map – By Intent */}
      {intents.length > 0 && (
        <div className="sgv-section">
          <div className="sgv-section-header">
            <div className="sgv-section-title"><Compass size={16} /> Navigation Map — By Intent</div>
          </div>
          <div className="sgv-section-body">
            <div className="sgv-intent-grid">
              {intents.map(([intent, sections]) => (
                <div key={intent} className="sgv-intent-card">
                  <div className="sgv-intent-name">{intent}</div>
                  <div className="sgv-intent-count">{sections.length} section{sections.length !== 1 ? 's' : ''}</div>
                  <div className="sgv-intent-sections">
                    {sections.slice(0, 4).map(s => (
                      <span key={s} className="badge badge-info">{s}</span>
                    ))}
                    {sections.length > 4 && <span className="badge">+{sections.length - 4}</span>}
                  </div>
                </div>
              ))}
            </div>
          </div>
        </div>
      )}

      {/* Navigation Map – Quick Access */}
      {quickAccess.length > 0 && (
        <div className="sgv-section">
          <div className="sgv-section-header">
            <div className="sgv-section-title"><Zap size={16} /> Quick Access</div>
          </div>
          <div className="sgv-section-body">
            <div className="sgv-qa-grid">
              {quickAccess.map((item, qi) => (
                <span key={`qa-${qi}-${item.sectionId}`} className="sgv-qa-pill">
                  {item.icon} {item.label}
                </span>
              ))}
            </div>
          </div>
        </div>
      )}

      {/* Cross-References */}
      {crossRefs.length > 0 && (
        <div className="sgv-section">
          <div className="sgv-section-header">
            <div className="sgv-section-title"><Link2 size={16} /> Cross-References</div>
            <span className="badge badge-primary">{crossRefs.length}</span>
          </div>
          <div className="sgv-section-body">
            <div className="sgv-xref-list">
              {crossRefs.slice(0, xrefLimit).map((ref, idx) => (
                <div key={`xref-${idx}-${ref.fromSection}-${ref.toSection}`} className="sgv-xref">
                  <div className="sgv-xref-top">
                    <div className="sgv-xref-path">
                      <span>{ref.fromSection}</span>
                      <ArrowRight size={14} className="sgv-xref-arrow" />
                      <span>{ref.toSection}</span>
                    </div>
                    <span className={xrefBadgeClass(ref.type)}>
                      {ref.type.replace(/_/g, ' ')}
                    </span>
                  </div>
                  {ref.context && <div className="sgv-xref-context">{ref.context}</div>}
                  {(ref.referencedTerms ?? []).length > 0 && (
                    <div className="sgv-xref-terms">
                      {(ref.referencedTerms ?? []).map(t => (
                        <span key={t} className="badge badge-primary">{t}</span>
                      ))}
                    </div>
                  )}
                </div>
              ))}
            </div>
            {crossRefs.length > xrefLimit && (
              <div className="sgv-xref-show-more">
                <button className="btn btn-ghost btn-sm" onClick={() => setXrefLimit(prev => prev + 10)}>
                  Show more ({crossRefs.length - xrefLimit} remaining)
                </button>
              </div>
            )}
          </div>
        </div>
      )}
    </div>
  );
};
