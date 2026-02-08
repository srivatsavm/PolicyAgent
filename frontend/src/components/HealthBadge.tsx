
import './HealthBadge.css';

type HealthStatus = 'healthy' | 'warning' | 'error' | 'missing';

interface HealthBadgeProps {
  status: HealthStatus;
  label?: string;
}

const statusConfig: Record<HealthStatus, { icon: string; text: string; className: string }> = {
  healthy: { icon: '✅', text: 'Healthy', className: 'hb-healthy' },
  warning: { icon: '⚠️', text: 'Warning', className: 'hb-warning' },
  error:   { icon: '❌', text: 'Error',   className: 'hb-error' },
  missing: { icon: '⭕', text: 'Missing', className: 'hb-missing' },
};

export function HealthBadge({ status, label }: HealthBadgeProps) {
  const config = statusConfig[status];
  return (
    <span className={`hb-badge ${config.className}`}>
      <span className="hb-icon">{config.icon}</span>
      <span className="hb-text">{label || config.text}</span>
    </span>
  );
}
