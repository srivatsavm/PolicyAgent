import { useState, useMemo } from 'react';
import { useQuery } from '@tanstack/react-query';
import { documentsApi } from '../services/api';
import {
  FileText, Upload as UploadIcon, CheckCircle, AlertCircle, TrendingUp,
  Eye, Trash2, Search, X, Building2
} from 'lucide-react';
import { Link } from 'react-router-dom';
import type { BusinessUnit } from '../types';
import './Dashboard.css';

/* ---- FILTER CONFIG: cascading by BU ---- */
const BU_FILTER_MAP: Record<string, { label: string; key: 'l400Codes' | 'customCodes' | 'fundNames'; values: string[] }[]> = {
  Retail: [
    { label: 'L400 Codes', key: 'l400Codes', values: ['L400-CI', 'L400-TPD', 'L400-IP', 'L400-TM', 'L400-WP', 'L400-DI'] },
    { label: 'Custom Codes', key: 'customCodes', values: ['DRA', 'TRDA', 'TDRA', 'DWA', 'PWA'] },
  ],
  Group: [
    { label: 'Fund Names', key: 'fundNames', values: ['Equity Growth Fund', 'Balanced Portfolio Fund', 'Fixed Income Fund', 'Money Market Fund'] },
    { label: 'Custom Codes', key: 'customCodes', values: ['VCA', 'VCA+', 'VCE', 'IG', 'IGP'] },
  ],
  Health: [
    { label: 'L400 Codes', key: 'l400Codes', values: ['L400-CI', 'L400-IP'] },
    { label: 'Custom Codes', key: 'customCodes', values: ['DRA', 'DWA'] },
  ],
};
const STATUSES = ['uploaded', 'processing', 'processed', 'failed'];

export default function Dashboard() {
  const { data: rawDocuments = [], isLoading, refetch } = useQuery({
    queryKey: ['documents'],
    queryFn: () => documentsApi.getDocuments(),
  });

  // Deduplicate documents by docId
  const documents = useMemo(() => {
    const statusPriority: Record<string, number> = { processed: 4, failed: 3, processing: 2, uploaded: 1 };
    const docMap = new Map<string, typeof rawDocuments[0]>();
    for (const doc of rawDocuments) {
      const key = doc.docId || doc.id;
      const existing = docMap.get(key);
      if (!existing || (statusPriority[doc.status] || 0) > (statusPriority[existing.status] || 0)) {
        docMap.set(key, doc);
      }
    }
    return Array.from(docMap.values());
  }, [rawDocuments]);

  const [selectedBU, setSelectedBU] = useState<BusinessUnit>('All');
  const [searchQuery, setSearchQuery] = useState('');
  const [statusFilter, setStatusFilter] = useState<string[]>([]);
  const [cascadeFilters, setCascadeFilters] = useState<Record<string, string[]>>({
    l400Codes: [],
    customCodes: [],
    fundNames: [],
  });

  // Computed
  const stats = useMemo(() => ({
    total: documents.length,
    processed: documents.filter(d => d.status === 'processed').length,
    processing: documents.filter(d => d.status === 'processing').length,
    failed: documents.filter(d => d.status === 'failed').length,
  }), [documents]);

  const buCounts = useMemo(() => {
    const c: Record<BusinessUnit, number> = { All: documents.length, Retail: 0, Group: 0, Health: 0 };
    documents.forEach(d => { const bu = d.lineOfBusiness as BusinessUnit; if (bu && bu in c) c[bu]++; });
    return c;
  }, [documents]);

  const filteredDocuments = useMemo(() => {
    let f = documents;
    if (selectedBU !== 'All') f = f.filter(d => d.lineOfBusiness === selectedBU);
    if (statusFilter.length > 0) f = f.filter(d => statusFilter.includes(d.status));
    if (cascadeFilters.l400Codes.length > 0) f = f.filter(d => d.l400Codes?.some(c => cascadeFilters.l400Codes.includes(c)));
    if (cascadeFilters.customCodes.length > 0) f = f.filter(d => d.customCodes?.some(c => cascadeFilters.customCodes.includes(c)));
    if (cascadeFilters.fundNames.length > 0) f = f.filter(d => d.fundNames?.some(fn => cascadeFilters.fundNames.includes(fn)));
    if (searchQuery.trim()) {
      const q = searchQuery.toLowerCase();
      f = f.filter(d => d.title?.toLowerCase().includes(q) || d.contractName?.toLowerCase().includes(q) || d.issuer?.toLowerCase().includes(q));
    }
    return f;
  }, [documents, selectedBU, statusFilter, cascadeFilters, searchQuery]);

  const toggleStatus = (s: string) => setStatusFilter(prev => prev.includes(s) ? prev.filter(x => x !== s) : [...prev, s]);
  const toggleCascade = (key: string, val: string) => {
    setCascadeFilters(prev => {
      const arr = prev[key] || [];
      return { ...prev, [key]: arr.includes(val) ? arr.filter(x => x !== val) : [...arr, val] };
    });
  };

  const activeCascadeGroups = selectedBU !== 'All' ? (BU_FILTER_MAP[selectedBU] || []) : [];
  const hasActiveFilters = statusFilter.length > 0 || Object.values(cascadeFilters).some(a => a.length > 0) || searchQuery.trim();
  const clearFilters = () => { setStatusFilter([]); setCascadeFilters({ l400Codes: [], customCodes: [], fundNames: [] }); setSearchQuery(''); };

  if (isLoading) {
    return <div className="loading-container"><div className="spinner"></div><p>Loading dashboard...</p></div>;
  }

  return (
    <div className="db-page">
      {/* ── Header ── */}
      <header className="db-header">
        <div className="db-header-left">
          <h1>Dashboard</h1>
        </div>
        <div className="db-header-right">
          <div className="db-search-box">
            <Search size={15} />
            <input type="text" placeholder="Search documents..." value={searchQuery} onChange={e => setSearchQuery(e.target.value)} />
            {searchQuery && <button className="db-search-clear" onClick={() => setSearchQuery('')}><X size={13} /></button>}
          </div>
          <Link to="/upload" className="btn btn-primary"><UploadIcon size={16} /> Upload</Link>
        </div>
      </header>

      {/* ── Stats Row ── */}
      <div className="db-stats">
        <div className="db-stat-card">
          <div className="db-stat-icon db-stat-primary"><FileText size={20} /></div>
          <div><span className="db-stat-val">{stats.total}</span><span className="db-stat-label">Total Documents</span></div>
        </div>
        <div className="db-stat-card">
          <div className="db-stat-icon db-stat-success"><CheckCircle size={20} /></div>
          <div><span className="db-stat-val">{stats.processed}</span><span className="db-stat-label">Processed</span></div>
        </div>
        <div className="db-stat-card">
          <div className="db-stat-icon db-stat-warning"><TrendingUp size={20} /></div>
          <div><span className="db-stat-val">{stats.processing}</span><span className="db-stat-label">Processing</span></div>
        </div>
        <div className="db-stat-card">
          <div className="db-stat-icon db-stat-error"><AlertCircle size={20} /></div>
          <div><span className="db-stat-val">{stats.failed}</span><span className="db-stat-label">Failed</span></div>
        </div>
      </div>

      {/* ── BU Tabs + Filters Bar ── */}
      <div className="db-filter-bar">
        <div className="db-bu-tabs">
          {(['All', 'Retail', 'Group', 'Health'] as BusinessUnit[]).map(bu => (
            <button key={bu} className={`db-bu-tab ${selectedBU === bu ? 'active' : ''} db-bu-${bu.toLowerCase()}`}
              onClick={() => { setSelectedBU(bu); setCascadeFilters({ l400Codes: [], customCodes: [], fundNames: [] }); }}>
              <Building2 size={14} /> {bu}<span className="db-bu-count">{buCounts[bu]}</span>
            </button>
          ))}
        </div>

        {/* Status pills */}
        <div className="db-status-pills">
          {STATUSES.map(s => (
            <button key={s} className={`db-pill db-pill-${s} ${statusFilter.includes(s) ? 'active' : ''}`} onClick={() => toggleStatus(s)}>
              {s}
            </button>
          ))}
        </div>

        {hasActiveFilters && <button className="db-clear-btn" onClick={clearFilters}><X size={12} /> Clear</button>}
      </div>

      {/* ── Cascading Filters (only when BU selected) ── */}
      {activeCascadeGroups.length > 0 && (
        <div className="db-cascade-row">
          {activeCascadeGroups.map(group => (
            <div key={group.key} className="db-cascade-group">
              <span className="db-cascade-label">{group.label}</span>
              <div className="db-cascade-chips">
                {group.values.map(val => (
                  <button key={val} className={`db-cascade-chip ${(cascadeFilters[group.key] || []).includes(val) ? 'active' : ''}`}
                    onClick={() => toggleCascade(group.key, val)}>
                    {val}
                  </button>
                ))}
              </div>
            </div>
          ))}
        </div>
      )}

      {/* ── Documents Table ── */}
      <div className="db-table-container">
        <div className="db-table-head">
          <span className="db-table-title">Documents</span>
          <span className="db-table-count">{filteredDocuments.length} {filteredDocuments.length === 1 ? 'result' : 'results'}</span>
        </div>
        {filteredDocuments.length === 0 ? (
          <div className="db-empty">
            <FileText size={40} strokeWidth={1.5} />
            <p>No documents match your filters</p>
            <button className="btn btn-secondary btn-sm" onClick={clearFilters}>Reset Filters</button>
          </div>
        ) : (
          <table className="db-table">
            <thead>
              <tr>
                <th>Document</th>
                <th>Type</th>
                <th>Business</th>
                <th>Uploaded</th>
                <th>Status</th>
                <th style={{ width: 120 }}>Actions</th>
              </tr>
            </thead>
            <tbody>
              {filteredDocuments.map(doc => (
                <tr key={doc.id}>
                  <td>
                    <div className="db-doc-cell">
                      <div className="db-doc-icon"><FileText size={16} /></div>
                      <div>
                        <div className="db-doc-name">{doc.title || doc.contractName || 'Untitled'}</div>
                        <div className="db-doc-meta">
                          {doc.issuer && <span>{doc.issuer}</span>}{doc.version && <span>v{doc.version}</span>}
                          {doc.statistics && doc.status === 'processed' && <span>{doc.statistics.totalSections} sections</span>}
                        </div>
                      </div>
                    </div>
                  </td>
                  <td><span className="db-type-badge">{doc.documentType || 'PDS'}</span></td>
                  <td>
                    <div className="db-tags-cell">
                      {doc.lineOfBusiness && <span className={`db-lob-pill db-lob-${doc.lineOfBusiness.toLowerCase()}`}>{doc.lineOfBusiness}</span>}
                      {doc.l400Codes?.map(c => <span key={c} className="db-code-pill">{c}</span>)}
                      {doc.customCodes?.map(c => <span key={c} className="db-custom-pill">{c}</span>)}
                      {doc.fundNames?.map(f => <span key={f} className="db-fund-pill">{f}</span>)}
                    </div>
                  </td>
                  <td className="db-date-cell">{new Date(doc.uploadedDate).toLocaleDateString()}</td>
                  <td><span className={`status-badge ${doc.status}`}>{doc.status}</span></td>
                  <td>
                    <div className="db-actions-cell">
                      {doc.status === 'uploaded' && (
                        <button className="btn btn-primary btn-sm" onClick={async () => { await documentsApi.processDocument(doc.id); refetch(); }}>
                          Process
                        </button>
                      )}
                      {doc.status === 'processed' && (
                        <Link to={`/documents/${doc.id}`} className="btn btn-secondary btn-sm"><Eye size={13} /> View</Link>
                      )}
                      <button className="btn btn-danger btn-sm" onClick={async () => { if (confirm('Delete this document?')) { await documentsApi.deleteDocument(doc.id); refetch(); } }}>
                        <Trash2 size={13} />
                      </button>
                    </div>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        )}
      </div>
    </div>
  );
}
