import React, { useState, useMemo } from 'react';
import { useParams } from 'react-router-dom';
import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query';
import { RefreshCw, Plus, Save, RotateCcw, Search, Trash2, Pencil, Check, X, TestTube } from 'lucide-react';
import { groundingExplorerApi } from '../../services/groundingExplorerApi';
import { indexingApi } from '../../services/indexingApi';
import type { SynonymEntry, SynonymMapData } from '../../types/groundingExplorer';
import type { VocabularyGrounding } from '../../types/grounding';
import './SynonymManager.css';

export default function SynonymManager() {
  const { documentId } = useParams<{ documentId: string }>();
  const queryClient = useQueryClient();

  const [searchTerm, setSearchTerm] = useState('');
  const [editingIdx, setEditingIdx] = useState<number | null>(null);
  const [editValue, setEditValue] = useState({ synonym: '', canonical: '' });
  const [newSynonym, setNewSynonym] = useState('');
  const [newCanonical, setNewCanonical] = useState('');
  const [testInput, setTestInput] = useState('');
  const [testResult, setTestResult] = useState<string | null>(null);
  const [isDirty, setIsDirty] = useState(false);
  const [localEntries, setLocalEntries] = useState<SynonymEntry[]>([]);

  // Fetch synonyms
  const { data: synonymData, isLoading } = useQuery({
    queryKey: ['synonyms', documentId],
    queryFn: async (): Promise<SynonymMapData> => {
      try {
        return await groundingExplorerApi.getSynonyms(documentId!);
      } catch {
        try {
          const vocabDoc = await indexingApi.getVocabularyGrounding(documentId!);
          const vocab = vocabDoc?.data as VocabularyGrounding | undefined;
          const synonymMap = vocab?.synonym_map;
          if (synonymMap && Object.keys(synonymMap).length > 0) {
            const entries: SynonymEntry[] = [];
            Object.entries(synonymMap).forEach(([canonical, synonyms]) => {
              (synonyms ?? []).forEach(syn => {
                entries.push({ synonym: syn, canonical, source: 'auto' });
              });
            });
            return { docId: documentId!, entries, totalCount: entries.length };
          }
        } catch { /* continue */ }
        return { docId: documentId!, entries: [], totalCount: 0 };
      }
    },
    enabled: !!documentId,
  });

  React.useEffect(() => {
    if (synonymData?.entries) {
      setLocalEntries(synonymData.entries.map(e => ({ ...e })));
      setIsDirty(false);
    }
  }, [synonymData]);

  const saveMutation = useMutation({
    mutationFn: () => groundingExplorerApi.updateSynonyms(documentId!, localEntries),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['synonyms', documentId] });
      setIsDirty(false);
    },
  });

  const filteredEntries = useMemo(() => {
    if (!searchTerm.trim()) return localEntries;
    const q = searchTerm.toLowerCase();
    return localEntries.filter(e =>
      e.synonym.toLowerCase().includes(q) || e.canonical.toLowerCase().includes(q)
    );
  }, [localEntries, searchTerm]);

  const canonicalTerms = useMemo(() => {
    const terms = new Set(localEntries.map(e => e.canonical));
    return Array.from(terms).sort();
  }, [localEntries]);

  const handleStartEdit = (idx: number) => {
    const entry = filteredEntries[idx];
    setEditingIdx(idx);
    setEditValue({ synonym: entry.synonym, canonical: entry.canonical });
  };

  const handleSaveEdit = () => {
    if (editingIdx === null) return;
    const entry = filteredEntries[editingIdx];
    const realIdx = localEntries.indexOf(entry);
    if (realIdx !== -1) {
      const updated = [...localEntries];
      updated[realIdx] = { ...updated[realIdx], synonym: editValue.synonym, canonical: editValue.canonical };
      setLocalEntries(updated);
      setIsDirty(true);
    }
    setEditingIdx(null);
  };

  const handleDelete = (idx: number) => {
    const entry = filteredEntries[idx];
    setLocalEntries(prev => prev.filter(e => e !== entry));
    setIsDirty(true);
  };

  const handleAddSynonym = () => {
    if (!newSynonym.trim() || !newCanonical.trim()) return;
    setLocalEntries(prev => [...prev, { synonym: newSynonym.trim(), canonical: newCanonical.trim(), source: 'user' }]);
    setNewSynonym('');
    setNewCanonical('');
    setIsDirty(true);
  };

  const handleReset = () => {
    if (synonymData?.entries) {
      setLocalEntries(synonymData.entries.map(e => ({ ...e })));
      setIsDirty(false);
    }
  };

  const handleTestResolution = () => {
    if (!testInput.trim()) return;
    const q = testInput.toLowerCase().trim();
    const match = localEntries.find(e => e.synonym.toLowerCase() === q);
    if (match) {
      setTestResult(`"${testInput}" → "${match.canonical}" (${match.source})`);
    } else {
      setTestResult(`No exact match for "${testInput}".`);
    }
  };

  if (isLoading) {
    return (
      <div className="loading-container">
        <div className="spinner" />
        <p>Loading synonym map...</p>
      </div>
    );
  }

  return (
    <div className="sm-container">
      <div className="sm-header">
        <h2 className="sm-title">
          <RefreshCw size={22} />
          Synonym Map Manager
        </h2>
        <div className="sm-stats">
          <span>{localEntries.length} mappings</span>
          <span>&middot;</span>
          <span>{localEntries.filter(e => e.source === 'user').length} user-added</span>
        </div>
      </div>

      {/* Toolbar */}
      <div className="sm-toolbar">
        <div className="sm-search">
          <Search size={14} />
          <input
            type="text"
            placeholder="Search synonyms..."
            value={searchTerm}
            onChange={e => setSearchTerm(e.target.value)}
            className="sm-search-input"
          />
        </div>
        <div className="sm-toolbar-actions">
          <button
            className="btn btn-primary btn-sm"
            onClick={() => saveMutation.mutate()}
            disabled={!isDirty || saveMutation.isPending}
          >
            <Save size={14} />
            {saveMutation.isPending ? 'Saving...' : 'Save Changes'}
          </button>
          <button className="btn btn-secondary btn-sm" onClick={handleReset} disabled={!isDirty}>
            <RotateCcw size={14} /> Reset
          </button>
        </div>
      </div>

      {/* Synonym Table */}
      <div className="sm-table">
        <div className="sm-row sm-row-header">
          <span className="sm-col-synonym">Synonym (user term)</span>
          <span className="sm-col-canonical">Maps To (canonical)</span>
          <span className="sm-col-source">Source</span>
          <span className="sm-col-actions">Edit</span>
        </div>
        {filteredEntries.map((entry, idx) => (
          <div key={`${entry.synonym}-${entry.canonical}-${idx}`} className="sm-row">
            {editingIdx === idx ? (
              <>
                <span className="sm-col-synonym">
                  <input
                    type="text"
                    value={editValue.synonym}
                    onChange={e => setEditValue(prev => ({ ...prev, synonym: e.target.value }))}
                    className="sm-edit-input"
                    autoFocus
                  />
                </span>
                <span className="sm-col-canonical">
                  <input
                    type="text"
                    value={editValue.canonical}
                    onChange={e => setEditValue(prev => ({ ...prev, canonical: e.target.value }))}
                    className="sm-edit-input"
                    list="canonical-terms"
                  />
                </span>
                <span className="sm-col-source">
                  <span className={`sm-source-badge sm-source-${entry.source}`}>{entry.source}</span>
                </span>
                <span className="sm-col-actions">
                  <button className="sm-action-btn sm-action-save" onClick={handleSaveEdit}><Check size={14} /></button>
                  <button className="sm-action-btn sm-action-cancel" onClick={() => setEditingIdx(null)}><X size={14} /></button>
                </span>
              </>
            ) : (
              <>
                <span className="sm-col-synonym">{entry.synonym}</span>
                <span className="sm-col-canonical sm-canonical-text">{entry.canonical}</span>
                <span className="sm-col-source">
                  <span className={`sm-source-badge sm-source-${entry.source}`}>
                    {entry.source === 'user' ? '👤 user' : 'auto'}
                  </span>
                </span>
                <span className="sm-col-actions">
                  <button className="sm-action-btn" onClick={() => handleStartEdit(idx)} title="Edit">
                    <Pencil size={13} />
                  </button>
                  {entry.source === 'user' && (
                    <button className="sm-action-btn sm-action-delete" onClick={() => handleDelete(idx)} title="Delete">
                      <Trash2 size={13} />
                    </button>
                  )}
                </span>
              </>
            )}
          </div>
        ))}
        {filteredEntries.length === 0 && (
          <div className="sm-empty-row">No synonyms found.</div>
        )}
      </div>

      <datalist id="canonical-terms">
        {canonicalTerms.map(t => <option key={t} value={t} />)}
      </datalist>

      {/* Add New Synonym */}
      <div className="sm-add-section">
        <h3 className="sm-section-title">
          <Plus size={16} />
          Add New Synonym
        </h3>
        <div className="sm-add-form">
          <div className="sm-add-field">
            <label>User term:</label>
            <input
              type="text"
              value={newSynonym}
              onChange={e => setNewSynonym(e.target.value)}
              placeholder="e.g. skin cancer"
              className="sm-add-input"
            />
          </div>
          <div className="sm-add-field">
            <label>Maps to:</label>
            <input
              type="text"
              value={newCanonical}
              onChange={e => setNewCanonical(e.target.value)}
              placeholder="e.g. cancer"
              className="sm-add-input"
              list="canonical-terms"
            />
          </div>
          <button
            className="btn btn-primary btn-sm"
            onClick={handleAddSynonym}
            disabled={!newSynonym.trim() || !newCanonical.trim()}
          >
            <Plus size={14} /> Add
          </button>
        </div>
      </div>

      {/* Test Resolution */}
      <div className="sm-test-section">
        <h3 className="sm-section-title">
          <TestTube size={16} />
          Test Resolution
        </h3>
        <p className="sm-test-desc">Enter a user term to test synonym resolution:</p>
        <div className="sm-test-bar">
          <input
            type="text"
            value={testInput}
            onChange={e => setTestInput(e.target.value)}
            onKeyDown={e => e.key === 'Enter' && handleTestResolution()}
            placeholder="e.g. heart disease"
            className="sii-query-input"
          />
          <button className="btn btn-primary btn-sm" onClick={handleTestResolution} disabled={!testInput.trim()}>
            Test
          </button>
        </div>
        {testResult && <div className="sm-test-result">{testResult}</div>}
      </div>
    </div>
  );
}
