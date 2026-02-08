import { memo } from 'react';
import { Handle, Position } from '@xyflow/react';
import { BookOpen } from 'lucide-react';
import './GraphNodes.css';

export const DefinitionNode = memo(({ data }: { data: Record<string, unknown> }) => {
  return (
    <div className="gn-definition">
      <Handle type="target" position={Position.Top} className="gn-handle" />
      <div className="gn-node-header gn-header-purple">
        <BookOpen size={12} />
        <span>Definition</span>
      </div>
      <div className="gn-node-title">{data.label as string}</div>
    </div>
  );
});

DefinitionNode.displayName = 'DefinitionNode';
