import { useEffect } from 'react';
import { NavLink, Outlet, useParams, useNavigate, useLocation } from 'react-router-dom';
import { useQuery } from '@tanstack/react-query';
import { documentsApi } from '../services/api';
import {
  ArrowLeft,
  LayoutDashboard,
  FileEdit,
  GitBranch,
  Network,
  BookOpen,
  Search,
  MapPin,
  RefreshCw,
  FileStack,
} from 'lucide-react';
import './GroundingLayout.css';

const tabs = [
  { path: 'summary',      label: 'Summary',      icon: LayoutDashboard },
  { path: 'prompt',       label: 'Prompt',        icon: FileEdit },
  { path: 'dependencies', label: 'Dependencies',  icon: GitBranch },
  { path: 'structural',   label: 'Structural',    icon: Network },
  { path: 'vocabulary',   label: 'Vocabulary',    icon: BookOpen },
  { path: 'search-index', label: 'Index',         icon: Search },
  { path: 'embeddings',   label: 'Embeddings',    icon: MapPin },
  { path: 'synonyms',     label: 'Synonyms',      icon: RefreshCw },
  { path: 'templates',    label: 'Templates',     icon: FileStack },
];

export default function GroundingLayout() {
  const { documentId } = useParams<{ documentId: string }>();
  const navigate = useNavigate();
  const location = useLocation();

  const { data: metadata } = useQuery({
    queryKey: ['metadata', documentId],
    queryFn: () => documentsApi.getMetadata(documentId!),
    enabled: !!documentId,
  });

  // Default to summary tab if at root grounding path
  useEffect(() => {
    if (location.pathname === `/grounding/${documentId}` || location.pathname === `/grounding/${documentId}/`) {
      navigate(`/grounding/${documentId}/summary`, { replace: true });
    }
  }, [location.pathname, documentId, navigate]);

  if (!documentId) return <div className="loading-container"><p>Invalid document ID</p></div>;

  return (
    <div className="gl-shell">
      {/* Header */}
      <header className="gl-header">
        <button className="gl-back" onClick={() => navigate(`/documents/${documentId}`)}>
          <ArrowLeft size={18} />
          <span>Back to Document</span>
        </button>
        <div className="gl-header-center">
          <h1 className="gl-doc-title">{metadata?.title || 'Loading...'}</h1>
          {metadata && (
            <div className="gl-doc-meta">
              <span className="gl-doc-issuer">{metadata.issuer}</span>
              <span className="gl-dot">&middot;</span>
              <span className={`status-badge ${metadata.groundingStatus || 'not_indexed'}`}>
                {metadata.groundingStatus === 'indexed' ? 'Indexed' : metadata.groundingStatus || 'Not Indexed'}
              </span>
              {metadata.indexedDate && (
                <>
                  <span className="gl-dot">&middot;</span>
                  <span className="gl-meta-text">Indexed {new Date(metadata.indexedDate).toLocaleDateString()}</span>
                </>
              )}
            </div>
          )}
        </div>
      </header>

      {/* Tab Navigation */}
      <nav className="gl-tabs">
        <div className="gl-tabs-inner">
          {tabs.map(tab => (
            <NavLink
              key={tab.path}
              to={`/grounding/${documentId}/${tab.path}`}
              className={({ isActive }) => `gl-tab ${isActive ? 'gl-tab-active' : ''}`}
            >
              <tab.icon size={15} />
              <span>{tab.label}</span>
            </NavLink>
          ))}
        </div>
      </nav>

      {/* Tab Content */}
      <main className="gl-content">
        <Outlet context={{ documentId, metadata }} />
      </main>
    </div>
  );
}
