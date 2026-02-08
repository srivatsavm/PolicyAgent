import React from 'react';
import { formatStepName, getStepIcon } from '../types';
import type { StepState, ActivityState } from '../types';

interface ThinkingPanelProps {
  steps: StepState[];
  activities: ActivityState[];
}

export const ThinkingPanel: React.FC<ThinkingPanelProps> = ({ steps, activities }) => {
  // Map activities to their corresponding step
  const getActivityForStep = (stepName: string): ActivityState | undefined => {
    const base = stepName.replace(/_iteration_\d+$/, '');
    const iterMatch = stepName.match(/_iteration_(\d+)$/);
    const iteration = iterMatch ? parseInt(iterMatch[1]) : 1;

    // Match activity by step type and iteration
    const activityMap: Record<string, string> = {
      span_extraction: 'SPANS',
      query_rewrite: 'REWRITE',
      query_decompose: 'DECOMPOSE',
      retrieval: 'RETRIEVE',
      context_assembly: 'CONTEXT',
      synthesis: 'SYNTHESIZE',
      validation: 'VALIDATE',
    };

    const actType = activityMap[base];
    if (!actType) return undefined;

    return activities.find(
      (a) =>
        a.activityType === actType &&
        (a.messageId.includes(`-${iteration}`) || (!iterMatch && !a.messageId.includes('-2')))
    );
  };

  return (
    <div className="thinking-panel">
      {steps.map((step) => (
        <div
          key={step.stepName}
          className={`thinking-step ${step.status === 'finished' ? 'thinking-step-done' : 'thinking-step-active'}`}
        >
          <div className="thinking-step-header">
            <span className="thinking-step-icon">
              {step.status === 'started' ? '⏳' : '✅'}
            </span>
            <span className="thinking-step-name">
              {getStepIcon(step.stepName)} {formatStepName(step.stepName)}
            </span>
            {step.finishedAt && step.startedAt && (
              <span className="thinking-step-time">
                {((step.finishedAt - step.startedAt) / 1000).toFixed(1)}s
              </span>
            )}
          </div>

          {/* Activity detail */}
          <ActivityDetail activity={getActivityForStep(step.stepName)} />
        </div>
      ))}
    </div>
  );
};

const ActivityDetail: React.FC<{ activity?: ActivityState }> = ({ activity }) => {
  if (!activity) return null;

  const { activityType, content } = activity;

  switch (activityType) {
    case 'SPANS':
      return (
        <div className="thinking-activity">
          <div className="thinking-tags">
            {(content.spans as string[] | undefined)?.map((span: string, i: number) => (
              <span key={i} className="thinking-tag">
                {String(span)}
              </span>
            ))}
          </div>
        </div>
      );

    case 'REWRITE':
      return (
        <div className="thinking-activity">
          {!!content.rewrittenQuery && (
            <div className="thinking-detail">
              <span className="thinking-detail-label">Rewritten:</span>
              <span>{String(content.rewrittenQuery)}</span>
            </div>
          )}
          {(content.entities as Array<{ raw: string; resolvedAs: string; confidence: number }>)?.length > 0 && (
            <div className="thinking-entities">
              {(content.entities as Array<{ raw: string; resolvedAs: string; confidence: number }>).map(
                (e, i) => (
                  <span key={i} className="thinking-entity">
                    {e.raw} → {e.resolvedAs}{' '}
                    <small>({Math.round(e.confidence * 100)}%)</small>
                  </span>
                )
              )}
            </div>
          )}
        </div>
      );

    case 'DECOMPOSE':
      return (
        <div className="thinking-activity">
          <div className="thinking-detail">
            <span className="thinking-detail-label">Sub-queries:</span>
            <span>{String(content.subQueryCount)}</span>
          </div>
          {(content.subQueries as Array<{ id: string; question: string }>)?.map((sq, i) => (
            <div key={i} className="thinking-subquery">
              <span className="thinking-sq-id">{sq.id}</span>
              <span>{sq.question}</span>
            </div>
          ))}
        </div>
      );

    case 'RETRIEVE':
      return (
        <div className="thinking-activity">
          <div className="thinking-detail">
            <span className="thinking-detail-label">Documents:</span>
            <span>{String(content.totalDocuments)}</span>
          </div>
          {(content.subQueryResults as Array<{
            subQueryId: string;
            documentsRetrieved: number;
            documents: Array<{ type: string; title: string; pages: number[] }>;
          }>)?.map((r, i) => (
            <div key={i} className="thinking-retrieval-group">
              <span className="thinking-sq-id">{r.subQueryId}</span>
              <span className="thinking-doc-count">({r.documentsRetrieved} docs)</span>
              {r.documents?.slice(0, 3).map((d, j) => (
                <div key={j} className="thinking-doc-item">
                  <span className={`thinking-doc-type thinking-doc-type-${d.type}`}>
                    {d.type}
                  </span>
                  <span>{d.title}</span>
                  {d.pages?.length > 0 && (
                    <span className="thinking-doc-pages">p{d.pages.join('-')}</span>
                  )}
                </div>
              ))}
            </div>
          ))}
        </div>
      );

    case 'CONTEXT':
      return (
        <div className="thinking-activity">
          <div className="thinking-detail">
            <span className="thinking-detail-label">Blocks:</span>
            <span>{String(content.totalBlocks)}</span>
          </div>
          <div className="thinking-detail">
            <span className="thinking-detail-label">Tokens:</span>
            <span>~{String(content.tokenEstimate)}</span>
          </div>
          {!!content.breakdown && (
            <div className="thinking-breakdown">
              {Object.entries(content.breakdown as Record<string, number>).map(([type, count]) => (
                <span key={type} className="thinking-breakdown-item">
                  {type}: {count}
                </span>
              ))}
            </div>
          )}
        </div>
      );

    case 'VALIDATE':
      return (
        <div className="thinking-activity">
          <div className={`thinking-validation ${content.isComplete ? 'thinking-valid' : 'thinking-incomplete'}`}>
            {content.isComplete ? '✅ Complete' : '⚠️ Gaps detected'}
          </div>
          {(content.gaps as string[] | undefined)?.length && (content.gaps as string[] | undefined)!.length > 0 && (
            <div className="thinking-gaps">
              {(content.gaps as string[]).map((gap: string, i: number) => (
                <span key={i} className="thinking-gap-item">
                  {String(gap)}
                </span>
              ))}
            </div>
          )}
        </div>
      );

    default:
      return null;
  }
};
