import { memo } from 'react';
import { Handle, Position } from '@xyflow/react';
import { Calculator } from 'lucide-react';
import './GraphNodes.css';

export const FormulaNode = memo(({ data }: { data: Record<string, unknown> }) => {
  return (
    <div className="gn-formula">
      <Handle type="target" position={Position.Top} className="gn-handle" />
      <div className="gn-node-header gn-header-green">
        <Calculator size={12} />
        <span>Formula</span>
      </div>
      <div className="gn-node-title">{data.label as string}</div>
    </div>
  );
});

FormulaNode.displayName = 'FormulaNode';
