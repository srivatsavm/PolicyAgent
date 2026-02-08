import { memo } from 'react';
import { Handle, Position } from '@xyflow/react';
import { FileText } from 'lucide-react';
import './GraphNodes.css';

const levelColors = ['#3b82f6', '#6366f1', '#8b5cf6', '#a78bfa', '#c4b5fd'];

export const SectionNode = memo(({ data }: { data: Record<string, unknown> }) => {
  const level = (data.level as number) || 1;
  const borderColor = levelColors[level - 1] || '#94a3b8';
  const pages = data.pages as number[] | undefined;

  return (
    <div className="gn-section" style={{ borderLeftColor: borderColor }}>
      <Handle type="target" position={Position.Top} className="gn-handle" />
      <div className="gn-section-header">
        <FileText size={12} />
        <span className="gn-section-level">L{level}</span>
        {pages && pages.length > 0 && (
          <span className="gn-section-pages">p{pages.join('-')}</span>
        )}
      </div>
      <div className="gn-section-title">{data.label as string}</div>
      <Handle type="source" position={Position.Bottom} className="gn-handle" />
    </div>
  );
});

SectionNode.displayName = 'SectionNode';
