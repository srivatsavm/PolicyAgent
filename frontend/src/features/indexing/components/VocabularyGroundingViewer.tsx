import React, { useState, useEffect, useMemo } from 'react';
import {
  BookOpen, Tag, FileText, RefreshCw, Anchor, Gift,
  Download, Eye, Pencil, Search,
} from 'lucide-react';
import { indexingApi } from '../../../services/indexingApi';
import type { VocabularyGrounding } from '../../../types/grounding';
import './VocabularyGroundingViewer.css';

interface VocabularyGroundingViewerProps {
  docId: string;
}

type TabId = 'canonical' | 'definitions' | 'synonyms' | 'anchors';

export const VocabularyGroundingViewer: React.FC<VocabularyGroundingViewerProps> = ({ docId }) => {
  const [grounding, setGrounding] = useState<VocabularyGrounding | null>(null);
  const [isLoading, setIsLoading] = useState(true);
  const [isEditMode, setIsEditMode] = useState(false);
  const [hasChanges, setHasChanges] = useState(false);
  const [searchTerm, setSearchTerm] = useState('');
  const [activeTab, setActiveTab] = useState<TabId>('canonical');
  const [showLimit, setShowLimit] = useState(20);

  useEffect(() => { loadGrounding(); }, [docId]);

  const loadGrounding = async () => {
    try {
      setIsLoading(true);
      const response = await indexingApi.getVocabularyGrounding(docId);
      setGrounding(response.data as VocabularyGrounding);
    } catch (error) {
      console.error('Error loading vocabulary grounding:', error);
    } finally {
      setIsLoading(false);
    }
  };

  const handleSave = async () => {
    if (!grounding) return;
    try {
      await indexingApi.updateVocabularyGrounding(docId, grounding);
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
    a.download = `vocabulary-grounding-${docId}.json`;
    a.click();
    URL.revokeObjectURL(url);
  };

  // Reset show limit on tab change
  useEffect(() => { setShowLimit(20); }, [activeTab]);

  const q = searchTerm.toLowerCase();

  const filteredCanonical = useMemo(() =>
    (grounding?.canonical_terms ?? []).filter(t =>
      !q || t.term.toLowerCase().includes(q) || t.normalized.toLowerCase().includes(q)
    ), [grounding, q]);

  const filteredDefinitions = useMemo(() =>
    (grounding?.definition_terms ?? []).filter(t =>
      !q || t.term.toLowerCase().includes(q) || t.definition.toLowerCase().includes(q)
    ), [grounding, q]);

  const synonymEntries = useMemo(() =>
    Object.entries(grounding?.synonym_map ?? {}).filter(([primary]) =>
      !q || primary.toLowerCase().includes(q)
    ), [grounding, q]);

  const filteredAnchors = useMemo(() =>
    (grounding?.embedding_anchors ?? []).filter(a =>
      !q || a.anchorText.toLowerCase().includes(q) || a.anchorId.toLowerCase().includes(q)
    ), [grounding, q]);

  const tabCounts: Record<TabId, number> = {
    canonical: filteredCanonical.length,
    definitions: filteredDefinitions.length,
    synonyms: synonymEntries.length,
    anchors: filteredAnchors.length,
  };

  /* ─── Loading / Empty ─── */
  if (isLoading) {
    return (
      <div className="loading-container">
        <div className="spinner" />
        <p>Loading vocabulary grounding&hellip;</p>
      </div>
    );
  }

  if (!grounding) {
    return (
      <div className="vgv-empty">
        <div className="vgv-empty-icon"><BookOpen size={48} /></div>
        <div>No vocabulary grounding found for this document.</div>
      </div>
    );
  }

  const counts = grounding.meta?.counts;

  return (
    <div className="vgv">
      {/* Title */}
      <h2 className="vgv-title"><BookOpen size={22} /> Vocabulary Grounding</h2>
      <p className="vgv-subtitle">
        Version {grounding.meta?.version ?? '—'} &middot; Generated {grounding.meta?.generated ? new Date(grounding.meta.generated).toLocaleString() : 'N/A'}
      </p>

      {/* Toolbar */}
      <div className="vgv-toolbar">
        <div className="vgv-toolbar-group">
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
        <div className="vgv-search-wrap">
          <span className="vgv-search-icon"><Search size={14} /></span>
          <input
            className="vgv-search"
            placeholder="Search terms, definitions, synonyms..."
            value={searchTerm}
            onChange={e => setSearchTerm(e.target.value)}
          />
        </div>
      </div>

      {/* Stats */}
      <div className="vgv-stats">
        <div className="vgv-stat">
          <div className="vgv-stat-icon purple"><Tag size={16} /></div>
          <span className="vgv-stat-value">{counts?.canonical_terms ?? 0}</span> Terms
        </div>
        <div className="vgv-stat">
          <div className="vgv-stat-icon blue"><FileText size={16} /></div>
          <span className="vgv-stat-value">{counts?.definitions ?? 0}</span> Definitions
        </div>
        <div className="vgv-stat">
          <div className="vgv-stat-icon green"><RefreshCw size={16} /></div>
          <span className="vgv-stat-value">{counts?.synonyms ?? 0}</span> Synonyms
        </div>
        <div className="vgv-stat">
          <div className="vgv-stat-icon amber"><Anchor size={16} /></div>
          <span className="vgv-stat-value">{counts?.embedding_anchors ?? 0}</span> Anchors
        </div>
        <div className="vgv-stat">
          <div className="vgv-stat-icon rose"><Gift size={16} /></div>
          <span className="vgv-stat-value">{(grounding.benefit_names ?? []).length}</span> Benefits
        </div>
      </div>

      {/* Tabs */}
      <div className="vgv-tabs">
        {([
          { id: 'canonical' as TabId, label: 'Canonical Terms', icon: <Tag size={14} /> },
          { id: 'definitions' as TabId, label: 'Definitions', icon: <FileText size={14} /> },
          { id: 'synonyms' as TabId, label: 'Synonyms', icon: <RefreshCw size={14} /> },
          { id: 'anchors' as TabId, label: 'Anchors', icon: <Anchor size={14} /> },
        ]).map(tab => (
          <button
            key={tab.id}
            className={`vgv-tab ${activeTab === tab.id ? 'active' : ''}`}
            onClick={() => setActiveTab(tab.id)}
          >
            {tab.icon} {tab.label}
            <span className="vgv-tab-count">{tabCounts[tab.id]}</span>
          </button>
        ))}
      </div>

      {/* ═══ Tab Content ═══ */}

      {/* Canonical Terms */}
      {activeTab === 'canonical' && (
        <div className="vgv-card-grid">
          {filteredCanonical.slice(0, showLimit).map(term => (
            <div key={term.term} className="vgv-card">
              <div className="vgv-card-head">
                <div>
                  <div className="vgv-card-term">{term.term}</div>
                  <div className="vgv-card-normalized">{term.normalized}</div>
                </div>
                <span className="badge badge-warning">{term.intentHint}</span>
              </div>
              {(term.sectionIds ?? []).length > 0 && (
                <div className="vgv-card-sections">
                  Sections: {(term.sectionIds ?? []).slice(0, 3).join(', ')}
                  {(term.sectionIds ?? []).length > 3 && ` +${(term.sectionIds ?? []).length - 3}`}
                </div>
              )}
              {(term.examples ?? []).length > 0 && (
                <div className="vgv-card-meta">
                  {(term.examples ?? []).map(ex => (
                    <span key={ex} className="badge badge-info">{ex}</span>
                  ))}
                </div>
              )}
            </div>
          ))}
          {filteredCanonical.length > showLimit && (
            <div className="vgv-show-more" style={{ gridColumn: '1 / -1' }}>
              <button className="btn btn-ghost btn-sm" onClick={() => setShowLimit(prev => prev + 20)}>
                Show more ({filteredCanonical.length - showLimit} remaining)
              </button>
            </div>
          )}
          {filteredCanonical.length === 0 && (
            <div className="vgv-empty" style={{ gridColumn: '1 / -1' }}>No matching canonical terms.</div>
          )}
        </div>
      )}

      {/* Definitions */}
      {activeTab === 'definitions' && (
        <div className="vgv-card-grid">
          {filteredDefinitions.slice(0, showLimit).map(term => (
            <div key={term.term} className="vgv-card">
              <div className="vgv-card-head">
                <div className="vgv-card-term">{term.term}</div>
                <span className="badge badge-success">{term.category}</span>
              </div>
              <div className="vgv-card-body">{term.definition}</div>
              {(term.aliases ?? []).length > 0 && (
                <div className="vgv-card-meta">
                  {(term.aliases ?? []).map(alias => (
                    <span key={alias} className="badge badge-primary">{alias}</span>
                  ))}
                </div>
              )}
            </div>
          ))}
          {filteredDefinitions.length > showLimit && (
            <div className="vgv-show-more" style={{ gridColumn: '1 / -1' }}>
              <button className="btn btn-ghost btn-sm" onClick={() => setShowLimit(prev => prev + 20)}>
                Show more ({filteredDefinitions.length - showLimit} remaining)
              </button>
            </div>
          )}
          {filteredDefinitions.length === 0 && (
            <div className="vgv-empty" style={{ gridColumn: '1 / -1' }}>No matching definitions.</div>
          )}
        </div>
      )}

      {/* Synonyms */}
      {activeTab === 'synonyms' && (
        <div className="vgv-card-grid">
          {synonymEntries.slice(0, showLimit).map(([primary, syns]) => (
            <div key={primary} className="vgv-synonym-group">
              <div className="vgv-synonym-primary">{primary}</div>
              <div className="vgv-synonym-list">
                {(syns ?? []).map(s => (
                  <span key={s} className="badge badge-info">{s}</span>
                ))}
              </div>
            </div>
          ))}
          {synonymEntries.length > showLimit && (
            <div className="vgv-show-more" style={{ gridColumn: '1 / -1' }}>
              <button className="btn btn-ghost btn-sm" onClick={() => setShowLimit(prev => prev + 20)}>
                Show more ({synonymEntries.length - showLimit} remaining)
              </button>
            </div>
          )}
          {synonymEntries.length === 0 && (
            <div className="vgv-empty" style={{ gridColumn: '1 / -1' }}>No matching synonyms.</div>
          )}
        </div>
      )}

      {/* Anchors */}
      {activeTab === 'anchors' && (
        <div className="vgv-card-grid">
          {filteredAnchors.slice(0, showLimit).map(anchor => (
            <div key={anchor.anchorId} className="vgv-anchor">
              <div className="vgv-anchor-id">{anchor.anchorId}</div>
              <div className="vgv-anchor-text">{anchor.anchorText}</div>
              <div className="vgv-anchor-meta">
                <span className="badge badge-success">{anchor.conceptType}</span>
                <span className="badge badge-info">{anchor.sectionId}</span>
              </div>
            </div>
          ))}
          {filteredAnchors.length > showLimit && (
            <div className="vgv-show-more" style={{ gridColumn: '1 / -1' }}>
              <button className="btn btn-ghost btn-sm" onClick={() => setShowLimit(prev => prev + 20)}>
                Show more ({filteredAnchors.length - showLimit} remaining)
              </button>
            </div>
          )}
          {filteredAnchors.length === 0 && (
            <div className="vgv-empty" style={{ gridColumn: '1 / -1' }}>No matching anchors.</div>
          )}
        </div>
      )}
    </div>
  );
};
