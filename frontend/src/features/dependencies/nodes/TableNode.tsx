import { memo } from 'react';
import { Handle, Position } from '@xyflow/react';
import { Table2 } from 'lucide-react';
import './GraphNodes.css';

export const TableNode = memo(({ data }: { data: Record<string, unknown> }) => {
  return (
    <div className="gn-table">
      <Handle type="target" position={Position.Top} className="gn-handle" />
      <div className="gn-node-header gn-header-amber">
        <Table2 size={12} />
        <span>Table</span>
      </div>
      <div className="gn-node-title">{data.label as string}</div>
    </div>
  );
});

TableNode.displayName = 'TableNode';
