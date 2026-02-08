import { useState } from 'react';
import './JsonViewer.css';

interface JsonViewerProps {
  data: unknown;
  initialExpanded?: boolean;
  maxDepth?: number;
  className?: string;
}

function JsonNode({ name, value, depth, maxDepth, initialExpanded }: {
  name?: string;
  value: unknown;
  depth: number;
  maxDepth: number;
  initialExpanded: boolean;
}) {
  const [expanded, setExpanded] = useState(initialExpanded && depth < 2);

  if (value === null) {
    return (
      <div className="jv-row" style={{ paddingLeft: depth * 18 }}>
        {name !== undefined && <span className="jv-key">{name}: </span>}
        <span className="jv-null">null</span>
      </div>
    );
  }

  if (typeof value === 'boolean') {
    return (
      <div className="jv-row" style={{ paddingLeft: depth * 18 }}>
        {name !== undefined && <span className="jv-key">{name}: </span>}
        <span className="jv-bool">{value ? 'true' : 'false'}</span>
      </div>
    );
  }

  if (typeof value === 'number') {
    return (
      <div className="jv-row" style={{ paddingLeft: depth * 18 }}>
        {name !== undefined && <span className="jv-key">{name}: </span>}
        <span className="jv-number">{value}</span>
      </div>
    );
  }

  if (typeof value === 'string') {
    const truncated = value.length > 120 ? value.slice(0, 120) + '...' : value;
    return (
      <div className="jv-row" style={{ paddingLeft: depth * 18 }}>
        {name !== undefined && <span className="jv-key">{name}: </span>}
        <span className="jv-string">"{truncated}"</span>
      </div>
    );
  }

  if (Array.isArray(value)) {
    const count = value.length;
    if (depth >= maxDepth) {
      return (
        <div className="jv-row" style={{ paddingLeft: depth * 18 }}>
          {name !== undefined && <span className="jv-key">{name}: </span>}
          <span className="jv-bracket">[{count} items]</span>
        </div>
      );
    }
    return (
      <div>
        <div
          className="jv-row jv-collapsible"
          style={{ paddingLeft: depth * 18 }}
          onClick={() => setExpanded(!expanded)}
        >
          <span className="jv-toggle">{expanded ? '▾' : '▸'}</span>
          {name !== undefined && <span className="jv-key">{name}: </span>}
          <span className="jv-bracket">[</span>
          {!expanded && <span className="jv-ellipsis">{count} items</span>}
          {!expanded && <span className="jv-bracket">]</span>}
        </div>
        {expanded && (
          <>
            {value.map((item, i) => (
              <JsonNode key={i} name={String(i)} value={item} depth={depth + 1} maxDepth={maxDepth} initialExpanded={initialExpanded} />
            ))}
            <div className="jv-row" style={{ paddingLeft: depth * 18 }}>
              <span className="jv-bracket">]</span>
            </div>
          </>
        )}
      </div>
    );
  }

  if (typeof value === 'object') {
    const entries = Object.entries(value as Record<string, unknown>);
    const count = entries.length;
    if (depth >= maxDepth) {
      return (
        <div className="jv-row" style={{ paddingLeft: depth * 18 }}>
          {name !== undefined && <span className="jv-key">{name}: </span>}
          <span className="jv-bracket">{`{${count} keys}`}</span>
        </div>
      );
    }
    return (
      <div>
        <div
          className="jv-row jv-collapsible"
          style={{ paddingLeft: depth * 18 }}
          onClick={() => setExpanded(!expanded)}
        >
          <span className="jv-toggle">{expanded ? '▾' : '▸'}</span>
          {name !== undefined && <span className="jv-key">{name}: </span>}
          <span className="jv-bracket">{'{'}</span>
          {!expanded && <span className="jv-ellipsis">{count} keys</span>}
          {!expanded && <span className="jv-bracket">{'}'}</span>}
        </div>
        {expanded && (
          <>
            {entries.map(([k, v]) => (
              <JsonNode key={k} name={k} value={v} depth={depth + 1} maxDepth={maxDepth} initialExpanded={initialExpanded} />
            ))}
            <div className="jv-row" style={{ paddingLeft: depth * 18 }}>
              <span className="jv-bracket">{'}'}</span>
            </div>
          </>
        )}
      </div>
    );
  }

  return (
    <div className="jv-row" style={{ paddingLeft: depth * 18 }}>
      {name !== undefined && <span className="jv-key">{name}: </span>}
      <span>{String(value)}</span>
    </div>
  );
}

export function JsonViewer({ data, initialExpanded = true, maxDepth = 6, className = '' }: JsonViewerProps) {
  return (
    <div className={`jv-container ${className}`}>
      <JsonNode value={data} depth={0} maxDepth={maxDepth} initialExpanded={initialExpanded} />
    </div>
  );
}
