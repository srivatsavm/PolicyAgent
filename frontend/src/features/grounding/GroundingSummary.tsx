
import { useParams, Link } from 'react-router-dom';
import { useQuery } from '@tanstack/react-query';
import {
  Layers, Table2, Calculator, BookOpen, FileText,
  FileEdit,
  Clock, Zap, Database, Network
} from 'lucide-react';
import { groundingExplorerApi } from '../../services/groundingExplorerApi';
import { indexingApi } from '../../services/indexingApi';
import { documentsApi } from '../../services/api';
import { StatCard } from '../../components/StatCard';
import { HealthBadge } from '../../components/HealthBadge';
import type { GroundingSummaryData, ArtefactHealth } from '../../types/groundingExplorer';
import './GroundingSummary.css';

/** Build summary from multiple existing API sources as a resilient fallback */
function buildLocalSummary(
  metadata: any,
  fullStatus: any,
): GroundingSummaryData {
  const stats = metadata?.statistics ?? {};
  const progress = fullStatus?.progress ?? {};
  return {
    docId: metadata?.docId ?? '',
    title: metadata?.title ?? '',
    artefactStats: {
      sections: stats.totalSections ?? 0,
      tables: stats.totalTables ?? 0,
      definitions: stats.totalDefinitions ?? 0,
      formulas: stats.totalFormulas ?? 0,
      tocEntries: stats.totalTocItems ?? 0,
    },
    indexStats: {
      knowledgeDocs: progress.knowledgeIndexDocCount ?? 0,
      vocabDocs: progress.vocabIndexDocCount ?? 0,
      embeddingAnchors: 0,
      indexDate: fullStatus?.completedDate ?? metadata?.indexedDate ?? '',
      latencyMs: (progress.knowledgeIndexProcessingTime ?? 0) + (progress.vocabIndexProcessingTime ?? 0),
    },
    health: buildHealthItems(progress, metadata),
  };
}

function buildHealthItems(progress: any, metadata: any): GroundingSummaryData['health'] {
  const items: GroundingSummaryData['health'] = [];
  const add = (name: string, completed: boolean | undefined, detail: string, link: string) => {
    const status: ArtefactHealth = completed ? 'healthy' : completed === false ? 'missing' : 'warning';
    items.push({ name, status, detail, link });
  };
  add('Structural Grounding', progress?.structuralCompleted,
    `${metadata?.statistics?.totalSections ?? 0} sections, ${metadata?.statistics?.totalTables ?? 0} tables`, 'structural');
  add('Vocabulary Grounding', progress?.vocabularyCompleted,
    `Terms & definitions grounded`, 'vocabulary');
  add('Dependency Graph', progress?.dependencyGraphCompleted,
    `Section relationships mapped`, 'dependencies');
  add('Chat System Prompt', progress?.chatPromptCompleted,
    `Auto-generated prompt`, 'prompt');
  add('Knowledge Index', progress?.knowledgeIndexCompleted,
    `${progress?.knowledgeIndexDocCount ?? 0} docs in AI Search`, 'search-index');
  add('Vocab Index', progress?.vocabIndexCompleted,
    `${progress?.vocabIndexDocCount ?? 0} docs in AI Search`, 'search-index');
  return items;
}

export default function GroundingSummary() {
  const { documentId } = useParams<{ documentId: string }>();

  const { data: metadata } = useQuery({
    queryKey: ['metadata', documentId],
    queryFn: () => documentsApi.getMetadata(documentId!),
    enabled: !!documentId,
  });

  const { data: fullStatus } = useQuery({
    queryKey: ['fullIndexStatus', documentId],
    queryFn: () => indexingApi.getFullIndexingStatus(documentId!),
    enabled: !!documentId,
    retry: 1,
  });

  // Try dedicated summary endpoint first, fall back to local build
  const { data: summary } = useQuery({
    queryKey: ['groundingSummary', documentId],
    queryFn: async () => {
      try {
        return await groundingExplorerApi.getSummary(documentId!);
      } catch {
        // Fallback: build from existing data
        return buildLocalSummary(metadata, fullStatus);
      }
    },
    enabled: !!documentId && !!metadata,
  });

  // Validate summary has the expected shape; fall back to local build otherwise
  const validSummary = summary?.artefactStats ? summary : null;
  const data = validSummary || (metadata ? buildLocalSummary(metadata, fullStatus) : null);

  if (!data) {
    return (
      <div className="loading-container">
        <div className="spinner" />
        <p>Loading summary...</p>
      </div>
    );
  }

  return (
    <div className="gs-container">
      <h2 className="gs-title">
        <Layers size={22} />
        Indexing Summary
      </h2>

      {/* Stat Cards Row */}
      <div className="gs-stats-grid">
        <StatCard icon={Layers} iconColor="#6366f1" iconBg="#EDE9FE" label="Sections" value={data.artefactStats?.sections ?? 0} />
        <StatCard icon={Table2} iconColor="#f59e0b" iconBg="#FEF3C7" label="Tables" value={data.artefactStats?.tables ?? 0} />
        <StatCard icon={BookOpen} iconColor="#ec4899" iconBg="#FCE7F3" label="Definitions" value={data.artefactStats?.definitions ?? 0} />
        <StatCard icon={Calculator} iconColor="#10b981" iconBg="#ECFDF5" label="Formulas" value={data.artefactStats?.formulas ?? 0} />
        <StatCard icon={Database} iconColor="#3b82f6" iconBg="#EFF6FF" label="Knowledge Docs" value={data.indexStats?.knowledgeDocs ?? 0} />
        <StatCard icon={FileText} iconColor="#8b5cf6" iconBg="#F5F3FF" label="Vocab Docs" value={data.indexStats?.vocabDocs ?? 0} />
      </div>

      {/* Index Metadata */}
      <div className="gs-meta-row">
        {data.indexStats?.indexDate && (
          <div className="gs-meta-item">
            <Clock size={14} />
            <span>Indexed: {new Date(data.indexStats.indexDate).toLocaleString()}</span>
          </div>
        )}
        {(data.indexStats?.latencyMs ?? 0) > 0 && (
          <div className="gs-meta-item">
            <Zap size={14} />
            <span>Latency: {((data.indexStats?.latencyMs ?? 0) / 1000).toFixed(1)}s</span>
          </div>
        )}
      </div>

      {/* Artefact Health */}
      <div className="gs-section">
        <h3 className="gs-section-title">Artefact Health</h3>
        <div className="gs-health-list">
          {(data.health ?? []).map((item, idx) => (
            <div key={idx} className="gs-health-row">
              <HealthBadge status={item.status} />
              <span className="gs-health-name">{item.name}</span>
              <span className="gs-health-detail">{item.detail}</span>
              <Link to={`/grounding/${documentId}/${item.link}`} className="btn btn-sm btn-secondary">
                View
              </Link>
            </div>
          ))}
        </div>
      </div>

      {/* Quick Actions */}
      <div className="gs-section">
        <h3 className="gs-section-title">Quick Actions</h3>
        <div className="gs-actions">
          <Link to={`/grounding/${documentId}/prompt`} className="btn btn-secondary">
            <FileEdit size={16} /> Edit Prompt
          </Link>
          <Link to={`/grounding/${documentId}/structural`} className="btn btn-secondary">
            <Layers size={16} /> Structural Explorer
          </Link>
          <Link to={`/grounding/${documentId}/vocabulary`} className="btn btn-secondary">
            <BookOpen size={16} /> Vocabulary Explorer
          </Link>
          <Link to={`/grounding/${documentId}/dependencies`} className="btn btn-secondary">
            <Network size={16} /> Dependency Graph
          </Link>
        </div>
      </div>
    </div>
  );
}
