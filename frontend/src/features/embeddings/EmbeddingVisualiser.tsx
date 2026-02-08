import React, { useState, useMemo, useRef, useEffect } from 'react';
import { useParams } from 'react-router-dom';
import { useQuery } from '@tanstack/react-query';
import { MapPin, Search, Crosshair, ZoomIn, ZoomOut } from 'lucide-react';
import { groundingExplorerApi } from '../../services/groundingExplorerApi';
import { indexingApi } from '../../services/indexingApi';
import type { EmbeddingAnchorFull, NearestAnchorResult, EmbeddingData } from '../../types/groundingExplorer';
import type { VocabularyGrounding, EmbeddingAnchor } from '../../types/grounding';
import './EmbeddingVisualiser.css';

const CONCEPT_COLORS: Record<string, string> = {
  definition_term: '#8b5cf6',
  canonical_concept: '#3b82f6',
  benefit_name: '#10b981',
  table_entity: '#f59e0b',
  formula_concept: '#ef4444',
};

function getColor(conceptType: string): string {
  return CONCEPT_COLORS[conceptType] || '#94a3b8';
}

/** Convert basic embedding anchors + assign random 2D positions if no projection available */
function buildEmbeddingData(anchors: EmbeddingAnchor[]): EmbeddingAnchorFull[] {
  // Use simple deterministic scatter based on anchor properties
  return anchors.map((a, i) => {
    const angle = (i / anchors.length) * Math.PI * 2;
    const radius = 100 + (a.anchorText.length * 3) % 150;
    return {
      anchorId: a.anchorId,
      anchorText: a.anchorText,
      canonicalTerm: a.anchorId.replace(/^anchor::/, ''),
      conceptType: a.conceptType || 'canonical_concept',
      sectionIds: [a.sectionId],
      x: 250 + Math.cos(angle) * radius,
      y: 250 + Math.sin(angle) * radius,
    };
  });
}

export default function EmbeddingVisualiser() {
  const { documentId } = useParams<{ documentId: string }>();
  const canvasRef = useRef<HTMLCanvasElement>(null);
  const [searchTerm, setSearchTerm] = useState('');
  const [similarityQuery, setSimilarityQuery] = useState('');
  const [nearestResults, setNearestResults] = useState<NearestAnchorResult[]>([]);
  const [findingNearest, setFindingNearest] = useState(false);
  const [selectedAnchor, setSelectedAnchor] = useState<EmbeddingAnchorFull | null>(null);
  const [zoom, setZoom] = useState(1);
  const [pan, setPan] = useState({ x: 0, y: 0 });

  // Fetch embeddings data
  const { data: embeddingData, isLoading } = useQuery({
    queryKey: ['embeddings', documentId],
    queryFn: async (): Promise<EmbeddingData> => {
      try {
        return await groundingExplorerApi.getEmbeddings(documentId!);
      } catch {
        try {
          const vocabDoc = await indexingApi.getVocabularyGrounding(documentId!);
          const vocab = vocabDoc?.data as VocabularyGrounding | undefined;
          const anchors = vocab?.embedding_anchors;
          if (anchors && anchors.length > 0) {
            return {
              docId: documentId!,
              anchors: buildEmbeddingData(anchors),
              dimensions: 3072,
              model: 'text-embedding-3-large',
            };
          }
        } catch { /* fallthrough */ }
        return {
          docId: documentId!,
          anchors: [],
          dimensions: 0,
          model: 'N/A',
        };
      }
    },
    enabled: !!documentId,
  });

  const filteredAnchors = useMemo(() => {
    if (!embeddingData?.anchors) return [];
    if (!searchTerm.trim()) return embeddingData.anchors;
    const q = searchTerm.toLowerCase();
    return embeddingData.anchors.filter(a =>
      a.anchorText.toLowerCase().includes(q) || a.canonicalTerm.toLowerCase().includes(q)
    );
  }, [embeddingData, searchTerm]);

  // Canvas drawing
  useEffect(() => {
    const canvas = canvasRef.current;
    if (!canvas || !embeddingData?.anchors.length) return;
    const ctx = canvas.getContext('2d');
    if (!ctx) return;

    const dpr = window.devicePixelRatio || 1;
    const width = canvas.clientWidth;
    const height = canvas.clientHeight;
    canvas.width = width * dpr;
    canvas.height = height * dpr;
    ctx.scale(dpr, dpr);

    ctx.clearRect(0, 0, width, height);
    ctx.save();
    ctx.translate(pan.x + width / 2, pan.y + height / 2);
    ctx.scale(zoom, zoom);
    ctx.translate(-250, -250);

    embeddingData.anchors.forEach(anchor => {
      const isSelected = selectedAnchor?.anchorId === anchor.anchorId;
      const isHighlighted = nearestResults.some(r => r.anchorId === anchor.anchorId);
      const color = getColor(anchor.conceptType);
      const radius = isSelected ? 8 : isHighlighted ? 7 : 5;

      ctx.beginPath();
      ctx.arc(anchor.x, anchor.y, radius, 0, Math.PI * 2);
      ctx.fillStyle = color;
      ctx.globalAlpha = isSelected || isHighlighted ? 1 : 0.7;
      ctx.fill();

      if (isSelected || isHighlighted) {
        ctx.strokeStyle = '#1e293b';
        ctx.lineWidth = 2;
        ctx.stroke();
      }

      ctx.globalAlpha = 1;
      ctx.fillStyle = '#334155';
      ctx.font = `${isSelected ? '11px' : '9px'} Inter, sans-serif`;
      ctx.textAlign = 'center';
      ctx.fillText(anchor.anchorText, anchor.x, anchor.y - radius - 4);
    });

    ctx.restore();
  }, [embeddingData, zoom, pan, selectedAnchor, nearestResults]);

  const handleFindNearest = async () => {
    if (!similarityQuery.trim() || !documentId) return;
    setFindingNearest(true);
    try {
      const results = await groundingExplorerApi.findNearestAnchors(documentId, similarityQuery);
      setNearestResults(results);
    } catch {
      setNearestResults([]);
    }
    setFindingNearest(false);
  };

  const handleCanvasClick = (e: React.MouseEvent<HTMLCanvasElement>) => {
    if (!embeddingData?.anchors.length || !canvasRef.current) return;
    const rect = canvasRef.current.getBoundingClientRect();
    const canvasX = (e.clientX - rect.left - pan.x - rect.width / 2) / zoom + 250;
    const canvasY = (e.clientY - rect.top - pan.y - rect.height / 2) / zoom + 250;

    const clicked = embeddingData.anchors.find(a => {
      const dx = a.x - canvasX;
      const dy = a.y - canvasY;
      return Math.sqrt(dx * dx + dy * dy) < 12;
    });
    setSelectedAnchor(clicked || null);
  };

  if (isLoading) {
    return (
      <div className="loading-container">
        <div className="spinner" />
        <p>Loading embeddings...</p>
      </div>
    );
  }

  return (
    <div className="ev-container">
      <div className="ev-header">
        <h2 className="ev-title">
          <MapPin size={22} />
          Embedding Anchors
        </h2>
        <div className="ev-stats">
          <span>{embeddingData?.anchors.length || 0} anchors</span>
          {embeddingData?.model && (
            <>
              <span>&middot;</span>
              <span>Model: {embeddingData.model}</span>
            </>
          )}
          {embeddingData?.dimensions ? (
            <>
              <span>&middot;</span>
              <span>Dimensions: {embeddingData.dimensions}</span>
            </>
          ) : null}
        </div>
      </div>

      {/* Cluster Visualisation */}
      <div className="ev-viz-section">
        <div className="ev-viz-toolbar">
          <button className="btn btn-ghost btn-sm" onClick={() => setZoom(z => Math.min(3, z * 1.2))}>
            <ZoomIn size={14} />
          </button>
          <button className="btn btn-ghost btn-sm" onClick={() => setZoom(z => Math.max(0.2, z / 1.2))}>
            <ZoomOut size={14} />
          </button>
          <button className="btn btn-ghost btn-sm" onClick={() => { setZoom(1); setPan({ x: 0, y: 0 }); }}>
            Reset
          </button>
        </div>
        <div className="ev-canvas-container">
          <canvas
            ref={canvasRef}
            className="ev-canvas"
            onClick={handleCanvasClick}
          />
          {(!embeddingData || embeddingData.anchors.length === 0) && (
            <div className="ev-canvas-empty">
              <MapPin size={32} strokeWidth={1.5} />
              <p>No embedding anchors available. Run full indexing to generate embeddings.</p>
            </div>
          )}
        </div>
        {/* Legend */}
        <div className="ev-legend">
          {Object.entries(CONCEPT_COLORS).map(([type, color]) => (
            <div key={type} className="ev-legend-item">
              <span className="ev-legend-dot" style={{ background: color }} />
              <span>{type.replace(/_/g, ' ')}</span>
            </div>
          ))}
        </div>
      </div>

      {/* Anchor List */}
      <div className="ev-list-section">
        <h3 className="ev-section-title">Anchor List</h3>
        <div className="ev-search-bar">
          <Search size={14} />
          <input
            type="text"
            placeholder="Search anchors..."
            value={searchTerm}
            onChange={e => setSearchTerm(e.target.value)}
            className="ev-search-input"
          />
        </div>
        <div className="ev-anchor-table">
          <div className="ev-anchor-row ev-anchor-header">
            <span>Label</span>
            <span>Canonical Term</span>
            <span>Type</span>
            <span>Sections</span>
          </div>
          {filteredAnchors.slice(0, 50).map(anchor => (
            <div
              key={anchor.anchorId}
              className={`ev-anchor-row ${selectedAnchor?.anchorId === anchor.anchorId ? 'ev-anchor-selected' : ''}`}
              onClick={() => setSelectedAnchor(anchor)}
            >
              <span className="ev-anchor-label">{anchor.anchorText}</span>
              <span className="ev-anchor-canonical">{anchor.canonicalTerm}</span>
              <span>
                <span className="ev-concept-badge" style={{ background: getColor(anchor.conceptType) }}>
                  {anchor.conceptType.replace(/_/g, ' ')}
                </span>
              </span>
              <span className="ev-anchor-sections">{anchor.sectionIds.length}</span>
            </div>
          ))}
          {filteredAnchors.length === 0 && (
            <div className="ev-anchor-empty">No anchors match your search.</div>
          )}
        </div>
      </div>

      {/* Similarity Test */}
      <div className="ev-similarity-section">
        <h3 className="ev-section-title">
          <Crosshair size={16} />
          Similarity Test
        </h3>
        <p className="ev-similarity-desc">Enter a term to find the nearest embedding anchors:</p>
        <div className="ev-similarity-bar">
          <input
            type="text"
            placeholder="e.g. melanoma"
            value={similarityQuery}
            onChange={e => setSimilarityQuery(e.target.value)}
            onKeyDown={e => e.key === 'Enter' && handleFindNearest()}
            className="sii-query-input"
          />
          <button
            className="btn btn-primary btn-sm"
            onClick={handleFindNearest}
            disabled={findingNearest || !similarityQuery.trim()}
          >
            {findingNearest ? 'Finding...' : 'Find Nearest'}
          </button>
        </div>
        {nearestResults.length > 0 && (
          <div className="ev-nearest-results">
            {nearestResults.map((r, idx) => (
              <div key={r.anchorId} className="ev-nearest-item">
                <span className="ev-nearest-rank">#{idx + 1}</span>
                <span className="ev-nearest-text">{r.anchorText}</span>
                <span className="ev-nearest-score">similarity: {r.similarity.toFixed(3)}</span>
              </div>
            ))}
          </div>
        )}
      </div>
    </div>
  );
}
