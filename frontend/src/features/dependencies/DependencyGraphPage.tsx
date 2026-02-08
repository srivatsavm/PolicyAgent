import React, { useMemo, useState, useCallback } from 'react';
import { useParams } from 'react-router-dom';
import { useQuery } from '@tanstack/react-query';
import {
  ReactFlow, Background, Controls, MiniMap, Panel,
  useNodesState, useEdgesState,
  type Node, type Edge, type NodeTypes,
  MarkerType,
} from '@xyflow/react';
import '@xyflow/react/dist/style.css';
import { GitBranch, Search, Filter } from 'lucide-react';
import { groundingExplorerApi } from '../../services/groundingExplorerApi';
import { indexingApi } from '../../services/indexingApi';
import type { DependencyGraphData, DependencyGraphSection } from '../../types/groundingExplorer';
import { SectionNode } from './nodes/SectionNode';
import { TableNode } from './nodes/TableNode';
import { FormulaNode } from './nodes/FormulaNode';
import { DefinitionNode } from './nodes/DefinitionNode';
import './DependencyGraphPage.css';

const nodeTypes: NodeTypes = {
  sectionNode: SectionNode,
  tableNode: TableNode,
  formulaNode: FormulaNode,
  definitionNode: DefinitionNode,
};

/**
 * Pure-JS hierarchical layout (no dagre dependency).
 * Assigns positions using a topological sort + rank-based placement.
 */
function applyDagreLayout(nodes: Node[], edges: Edge[], direction: 'TB' | 'LR' = 'TB'): { nodes: Node[]; edges: Edge[] } {
  const NODE_SEP = 80;
  const RANK_SEP = 120;

  // Build adjacency & in-degree
  const children = new Map<string, string[]>();
  const inDegree = new Map<string, number>();
  nodes.forEach(n => { children.set(n.id, []); inDegree.set(n.id, 0); });
  edges.forEach(e => {
    children.get(e.source)?.push(e.target);
    inDegree.set(e.target, (inDegree.get(e.target) || 0) + 1);
  });

  // BFS topological order → assign ranks
  const rank = new Map<string, number>();
  const queue: string[] = [];
  nodes.forEach(n => { if ((inDegree.get(n.id) || 0) === 0) { queue.push(n.id); rank.set(n.id, 0); } });
  let head = 0;
  while (head < queue.length) {
    const id = queue[head++];
    const r = rank.get(id)!;
    for (const child of children.get(id) || []) {
      rank.set(child, Math.max(rank.get(child) || 0, r + 1));
      inDegree.set(child, (inDegree.get(child) || 0) - 1);
      if (inDegree.get(child) === 0) queue.push(child);
    }
  }
  // Assign rank 0 to any orphans
  nodes.forEach(n => { if (!rank.has(n.id)) rank.set(n.id, 0); });

  // Group nodes by rank
  const rankGroups = new Map<number, Node[]>();
  nodes.forEach(n => {
    const r = rank.get(n.id)!;
    if (!rankGroups.has(r)) rankGroups.set(r, []);
    rankGroups.get(r)!.push(n);
  });

  // Position nodes
  const positioned = nodes.map(node => {
    const r = rank.get(node.id)!;
    const group = rankGroups.get(r)!;
    const idx = group.indexOf(node);
    const w = node.type === 'sectionNode' ? 260 : 170;
    const h = node.type === 'sectionNode' ? 72 : 56;
    const groupWidth = group.length * (w + NODE_SEP) - NODE_SEP;
    const offset = idx * (w + NODE_SEP) - groupWidth / 2;

    const pos = direction === 'TB'
      ? { x: offset, y: r * (h + RANK_SEP) }
      : { x: r * (w + RANK_SEP), y: offset };

    return { ...node, position: pos };
  });

  return { nodes: positioned, edges };
}

function buildGraphFromDependencyData(graphData: DependencyGraphData, direction: 'TB' | 'LR'): { nodes: Node[]; edges: Edge[] } {
  const rawNodes: Node[] = [];
  const rawEdges: Edge[] = [];
  const nodeIds = new Set<string>();

  (graphData.sections ?? []).forEach(section => {
    nodeIds.add(section.sectionId);
    rawNodes.push({
      id: section.sectionId,
      type: 'sectionNode',
      data: {
        label: section.title,
        level: section.level,
        pages: section.pages,
        childCount: section.childCount,
      },
      position: { x: 0, y: 0 },
    });

    if (section.parentSectionId) {
      rawEdges.push({
        id: `e-${section.parentSectionId}-${section.sectionId}`,
        source: section.parentSectionId,
        target: section.sectionId,
        type: 'smoothstep',
        style: { stroke: '#6366f1', strokeWidth: 2 },
        markerEnd: { type: MarkerType.ArrowClosed, color: '#6366f1' },
      });
    }

    section.linkedTableIds?.forEach(tableId => {
      if (!nodeIds.has(tableId)) {
        nodeIds.add(tableId);
        rawNodes.push({
          id: tableId,
          type: 'tableNode',
          data: { label: tableId.replace(/^tbl::/, '').replace(/-/g, ' ') },
          position: { x: 0, y: 0 },
        });
      }
      rawEdges.push({
        id: `e-${section.sectionId}-${tableId}`,
        source: section.sectionId,
        target: tableId,
        animated: true,
        style: { stroke: '#f59e0b', strokeWidth: 1.5 },
        label: 'table',
      });
    });

    section.linkedFormulaIds?.forEach(formulaId => {
      if (!nodeIds.has(formulaId)) {
        nodeIds.add(formulaId);
        rawNodes.push({
          id: formulaId,
          type: 'formulaNode',
          data: { label: formulaId.replace(/^fml::/, '').replace(/-/g, ' ') },
          position: { x: 0, y: 0 },
        });
      }
      rawEdges.push({
        id: `e-${section.sectionId}-${formulaId}`,
        source: section.sectionId,
        target: formulaId,
        animated: true,
        style: { stroke: '#10b981', strokeWidth: 1.5 },
        label: 'formula',
      });
    });

    section.linkedTermIds?.forEach(termId => {
      if (!nodeIds.has(termId)) {
        nodeIds.add(termId);
        rawNodes.push({
          id: termId,
          type: 'definitionNode',
          data: { label: termId.replace(/^term::/, '').replace(/-/g, ' ') },
          position: { x: 0, y: 0 },
        });
      }
      rawEdges.push({
        id: `e-${section.sectionId}-${termId}`,
        source: section.sectionId,
        target: termId,
        style: { stroke: '#8b5cf6', strokeWidth: 1, strokeDasharray: '5,5' },
        label: 'def',
      });
    });
  });

  return applyDagreLayout(rawNodes, rawEdges, direction);
}

/** Build graph data from the structural grounding artefact as fallback */
function buildGraphFromStructural(doc: any): DependencyGraphData {
  const structural = doc?.data;
  const sections: DependencyGraphSection[] = [];

  if (structural?.section_hierarchy) {
    (structural.section_hierarchy as any[]).forEach((node: any) => {
      const entry = structural.section_index?.[node.sectionId];
      const tableIds = entry?.tableIds || [];
      sections.push({
        sectionId: node.sectionId,
        title: node.title,
        level: node.level,
        parentSectionId: node.parentId,
        pages: [],
        childCount: node.children?.length || 0,
        linkedTableIds: tableIds,
        linkedFormulaIds: [],
        linkedTermIds: entry?.relatedSections?.filter((s: string) => s.startsWith('term::')) || [],
      });
    });
  }

  return {
    docId: doc.docId || '',
    sections,
    totalNodes: sections.length,
    totalEdges: 0,
  };
}

export default function DependencyGraphPage() {
  const { documentId } = useParams<{ documentId: string }>();
  const [direction, setDirection] = useState<'TB' | 'LR'>('TB');
  const [searchTerm, setSearchTerm] = useState('');
  const [filterType, setFilterType] = useState<'all' | 'section' | 'table' | 'formula' | 'definition'>('all');
  const [selectedNode, setSelectedNode] = useState<Node | null>(null);

  const { data: graphData, isLoading } = useQuery({
    queryKey: ['dependencyGraph', documentId],
    queryFn: async (): Promise<DependencyGraphData> => {
      try {
        return await groundingExplorerApi.getDependencyGraph(documentId!);
      } catch {
        try {
          const doc = await indexingApi.getDependencyGraph(documentId!);
          if (doc?.data) {
            const d = doc.data as any;
            if (d.sections) return d as DependencyGraphData;
            return buildGraphFromStructural(doc);
          }
        } catch { /* continue */ }
        try {
          const structural = await indexingApi.getStructuralGrounding(documentId!);
          return buildGraphFromStructural(structural);
        } catch {
          return { docId: documentId!, sections: [], totalNodes: 0, totalEdges: 0 };
        }
      }
    },
    enabled: !!documentId,
  });

  const { nodes: layoutNodes, edges: layoutEdges } = useMemo(() => {
    if (!graphData?.sections?.length) return { nodes: [], edges: [] };
    return buildGraphFromDependencyData(graphData, direction);
  }, [graphData, direction]);

  const [nodes, setNodes, onNodesChange] = useNodesState(layoutNodes);
  const [edges, setEdges, onEdgesChange] = useEdgesState(layoutEdges);

  // Update nodes/edges when layout changes
  React.useEffect(() => {
    setNodes(layoutNodes);
    setEdges(layoutEdges);
  }, [layoutNodes, layoutEdges, setNodes, setEdges]);

  const onNodeClick = useCallback((_: React.MouseEvent, node: Node) => {
    setSelectedNode(node);
  }, []);

  if (isLoading) {
    return (
      <div className="loading-container">
        <div className="spinner" />
        <p>Loading dependency graph...</p>
      </div>
    );
  }

  if (!graphData?.sections?.length) {
    return (
      <div className="dgp-empty">
        <GitBranch size={40} strokeWidth={1.5} />
        <h3>No Dependency Graph Available</h3>
        <p>Run the full indexing pipeline to generate the section dependency graph.</p>
      </div>
    );
  }

  return (
    <div className="dgp-container">
      <div className="dgp-header">
        <h2 className="dgp-title">
          <GitBranch size={22} />
          Section Dependency Graph
        </h2>
        <div className="dgp-stats">
          <span>{graphData?.totalNodes || nodes.length} nodes</span>
          <span>&middot;</span>
          <span>{graphData?.totalEdges || edges.length} edges</span>
        </div>
      </div>

      {/* Toolbar */}
      <div className="dgp-toolbar">
        <div className="dgp-toolbar-left">
          <label className="dgp-control">
            Layout:
            <select value={direction} onChange={e => setDirection(e.target.value as any)} className="spe-select">
              <option value="TB">Vertical</option>
              <option value="LR">Horizontal</option>
            </select>
          </label>
          <label className="dgp-control">
            <Filter size={13} />
            Filter:
            <select value={filterType} onChange={e => setFilterType(e.target.value as any)} className="spe-select">
              <option value="all">All ({nodes.length})</option>
              <option value="section">Sections</option>
              <option value="table">Tables</option>
              <option value="formula">Formulas</option>
              <option value="definition">Definitions</option>
            </select>
          </label>
        </div>
        <div className="dgp-toolbar-right">
          <div className="dgp-search">
            <Search size={14} />
            <input
              type="text"
              placeholder="Search nodes..."
              value={searchTerm}
              onChange={e => setSearchTerm(e.target.value)}
              className="dgp-search-input"
            />
          </div>
        </div>
      </div>

      {/* Graph */}
      <div className="dgp-graph-wrapper">
        <ReactFlow
          nodes={nodes}
          edges={edges}
          onNodesChange={onNodesChange}
          onEdgesChange={onEdgesChange}
          onNodeClick={onNodeClick}
          nodeTypes={nodeTypes}
          fitView
          minZoom={0.1}
          maxZoom={2}
          defaultEdgeOptions={{ type: 'smoothstep' }}
        >
          <Background />
          <Controls />
          <MiniMap
            nodeStrokeWidth={3}
            pannable
            zoomable
            style={{ border: '1px solid var(--border)', borderRadius: 'var(--radius-sm)' }}
          />

          {/* Legend */}
          <Panel position="bottom-left">
            <div className="dgp-legend">
              <div className="dgp-legend-item"><span className="dgp-legend-color" style={{ background: '#6366f1' }} /> Section</div>
              <div className="dgp-legend-item"><span className="dgp-legend-color" style={{ background: '#f59e0b' }} /> Table</div>
              <div className="dgp-legend-item"><span className="dgp-legend-color" style={{ background: '#10b981' }} /> Formula</div>
              <div className="dgp-legend-item"><span className="dgp-legend-color" style={{ background: '#8b5cf6' }} /> Definition</div>
            </div>
          </Panel>
        </ReactFlow>
      </div>

      {/* Node detail panel */}
      {selectedNode && (
        <div className="dgp-detail">
          <div className="dgp-detail-header">
            <span className="dgp-detail-type">{selectedNode.type?.replace('Node', '')}</span>
            <button className="btn btn-ghost btn-sm" onClick={() => setSelectedNode(null)}>✕</button>
          </div>
          <div className="dgp-detail-title">{selectedNode.data?.label as string}</div>
          {selectedNode.data?.level !== undefined && (
            <div className="dgp-detail-row">Level: {selectedNode.data.level as number}</div>
          )}
          {Array.isArray(selectedNode.data?.pages) && (selectedNode.data!.pages as number[]).length > 0 ? (
            <div className="dgp-detail-row">Pages: {(selectedNode.data!.pages as number[]).join(', ')}</div>
          ) : null}
          {selectedNode.data?.childCount !== undefined && (
            <div className="dgp-detail-row">Children: {selectedNode.data.childCount as number}</div>
          )}
          <div className="dgp-detail-row dgp-detail-id">ID: {selectedNode.id}</div>
        </div>
      )}
    </div>
  );
}
