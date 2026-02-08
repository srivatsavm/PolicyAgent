import React, { useState, useEffect, useCallback, useRef } from 'react';
import { indexingApi } from '@/services/indexingApi';
import type { FullIndexingStatus, StepStatus } from '@/types/grounding';
import {
  Database, BookOpen, Network, Zap, MessageSquare,
  Search, BookText, CheckCircle2, XCircle, Loader2,
  Clock, AlertTriangle, RotateCcw
} from 'lucide-react';

interface FullIndexButtonProps {
  docId: string;
  groundingStatus?: string;
  onIndexStart?: () => void;
  onIndexComplete?: () => void;
}

interface StepInfo {
  key: string;
  label: string;
  icon: React.ReactNode;
  getStatus: (status: FullIndexingStatus) => StepStatus;
  getTime?: (status: FullIndexingStatus) => number | null;
  getDetail?: (status: FullIndexingStatus) => string | null;
}

const STEPS: StepInfo[] = [
  {
    key: 'structural',
    label: 'Structural Grounding',
    icon: <Database size={16} />,
    getStatus: (s) => s.progress.structuralCompleted ? 'completed' :
      s.phase === 'grounding' && s.status === 'indexing' ? 'running' : 'pending',
    getTime: (s) => s.progress.structuralProcessingTime || null,
  },
  {
    key: 'vocabulary',
    label: 'Vocabulary Grounding',
    icon: <BookOpen size={16} />,
    getStatus: (s) => s.progress.vocabularyCompleted ? 'completed' :
      s.phase === 'grounding' && s.status === 'indexing' ? 'running' : 'pending',
    getTime: (s) => s.progress.vocabularyProcessingTime || null,
  },
  {
    key: 'dependency',
    label: 'Section Dependency Graph',
    icon: <Network size={16} />,
    getStatus: (s) => s.progress.dependencyGraphCompleted ? 'completed' :
      s.phase === 'grounding' && s.status === 'indexing' ? 'running' : 'pending',
    getTime: (s) => s.progress.dependencyGraphProcessingTime || null,
  },
  {
    key: 'vocabMicro',
    label: 'Vocabulary Micro',
    icon: <Zap size={16} />,
    getStatus: (s) => s.progress.vocabularyMicroCompleted ? 'completed' :
      s.phase === 'derived' && s.status === 'indexing' ? 'running' : 'pending',
  },
  {
    key: 'chatPrompt',
    label: 'Chat System Prompt',
    icon: <MessageSquare size={16} />,
    getStatus: (s) => s.progress.chatPromptCompleted ? 'completed' :
      s.phase === 'derived' && s.status === 'indexing' ? 'running' : 'pending',
  },
  {
    key: 'knowledgeIndex',
    label: 'Knowledge Index',
    icon: <Search size={16} />,
    getStatus: (s) => s.progress.knowledgeIndexCompleted ? 'completed' :
      s.phase === 'ai_search' && s.status === 'indexing' ? 'running' : 'pending',
    getTime: (s) => s.progress.knowledgeIndexProcessingTime || null,
    getDetail: (s) => s.progress.knowledgeIndexDocCount > 0
      ? `${s.progress.knowledgeIndexUploaded}/${s.progress.knowledgeIndexDocCount} docs`
      : null,
  },
  {
    key: 'vocabIndex',
    label: 'Vocabulary Index',
    icon: <BookText size={16} />,
    getStatus: (s) => s.progress.vocabIndexCompleted ? 'completed' :
      s.phase === 'ai_search' && s.status === 'indexing' ? 'running' : 'pending',
    getTime: (s) => s.progress.vocabIndexProcessingTime || null,
    getDetail: (s) => s.progress.vocabIndexDocCount > 0
      ? `${s.progress.vocabIndexUploaded}/${s.progress.vocabIndexDocCount} docs`
      : null,
  },
];

function getStepStatusIcon(stepStatus: StepStatus) {
  switch (stepStatus) {
    case 'completed':
      return <CheckCircle2 size={16} className="text-green-500" />;
    case 'running':
      return <Loader2 size={16} className="text-blue-500 animate-spin" />;
    case 'failed':
      return <XCircle size={16} className="text-red-500" />;
    case 'skipped':
      return <span className="text-gray-400">—</span>;
    default:
      return <span className="w-4 h-4 rounded-full border-2 border-gray-300 inline-block" />;
  }
}

function formatTime(ms: number | null | undefined): string {
  if (!ms) return '';
  if (ms < 1000) return `${Math.round(ms)}ms`;
  return `${(ms / 1000).toFixed(1)}s`;
}

export const FullIndexButton: React.FC<FullIndexButtonProps> = ({
  docId,
  groundingStatus = 'not_indexed',
  onIndexStart,
  onIndexComplete,
}) => {
  const [isIndexing, setIsIndexing] = useState(false);
  const [showProgress, setShowProgress] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [fullStatus, setFullStatus] = useState<FullIndexingStatus | null>(null);
  const pollRef = useRef<ReturnType<typeof setInterval> | null>(null);
  const timeoutRef = useRef<ReturnType<typeof setTimeout> | null>(null);

  const stopPolling = useCallback(() => {
    if (pollRef.current) {
      clearInterval(pollRef.current);
      pollRef.current = null;
    }
    if (timeoutRef.current) {
      clearTimeout(timeoutRef.current);
      timeoutRef.current = null;
    }
  }, []);

  useEffect(() => {
    return () => stopPolling();
  }, [stopPolling]);

  const startPolling = useCallback(() => {
    pollRef.current = setInterval(async () => {
      try {
        const status = await indexingApi.getFullIndexingStatus(docId);
        setFullStatus(status);

        if (status.status === 'indexed') {
          stopPolling();
          setIsIndexing(false);
          onIndexComplete?.();
        } else if (status.status === 'failed') {
          stopPolling();
          setIsIndexing(false);
          setError(status.errorMessage || 'Full indexing failed');
        }
      } catch (err) {
        // Silently continue polling on transient errors
      }
    }, 2000);

    // Timeout after 10 minutes
    timeoutRef.current = setTimeout(() => {
      stopPolling();
      setIsIndexing(false);
      setError('Full indexing timeout (10 minutes)');
    }, 600000);
  }, [docId, stopPolling, onIndexComplete]);

  const handleFullIndex = async () => {
    try {
      setIsIndexing(true);
      setShowProgress(true);
      setError(null);
      setFullStatus(null);
      onIndexStart?.();

      // Fire and forget — polling handles completion
      await indexingApi.fullIndexDocument(docId);

      // The endpoint returns when complete, so we can update directly
      const finalStatus = await indexingApi.getFullIndexingStatus(docId);
      setFullStatus(finalStatus);
      setIsIndexing(false);

      if (finalStatus.status === 'indexed') {
        onIndexComplete?.();
      } else if (finalStatus.status === 'failed') {
        setError(finalStatus.errorMessage || 'Indexing failed');
      }
    } catch (err: any) {
      // If the request is still processing (timeout), start polling
      if (err.code === 'ECONNABORTED' || err.message?.includes('timeout')) {
        startPolling();
        return;
      }
      setIsIndexing(false);
      setError(err.response?.data?.error || err.message);
    }
  };

  const handleReFullIndex = async () => {
    if (!confirm('Re-index this document? This will regenerate all grounding artefacts and rebuild AI Search indexes.')) {
      return;
    }
    await handleFullIndex();
  };

  const phaseLabels: Record<string, string> = {
    none: '',
    grounding: 'Phase 1: Generating grounding artefacts',
    derived: 'Phase 2: Generating derived artefacts',
    ai_search: 'Phase 3: AI Search ETL',
    complete: 'Complete',
    failed: 'Failed',
  };

  return (
    <div className="w-full">
      {/* Action Buttons */}
      <div className="flex gap-2 items-center">
        {groundingStatus === 'indexed' ? (
          <button
            onClick={handleReFullIndex}
            disabled={isIndexing}
            className="px-4 py-2 bg-gradient-to-r from-indigo-600 to-purple-600 text-white rounded-lg hover:from-indigo-700 hover:to-purple-700 disabled:opacity-50 disabled:cursor-not-allowed transition-all shadow-md hover:shadow-lg flex items-center gap-2 text-sm font-medium"
          >
            {isIndexing ? (
              <>
                <Loader2 size={16} className="animate-spin" />
                Re-indexing...
              </>
            ) : (
              <>
                <RotateCcw size={16} />
                Full Re-Index
              </>
            )}
          </button>
        ) : (
          <button
            onClick={handleFullIndex}
            disabled={isIndexing}
            className="px-5 py-2.5 bg-gradient-to-r from-indigo-600 to-purple-600 text-white rounded-lg hover:from-indigo-700 hover:to-purple-700 disabled:opacity-50 disabled:cursor-not-allowed transition-all shadow-md hover:shadow-lg flex items-center gap-2 font-medium"
          >
            {isIndexing ? (
              <>
                <Loader2 size={18} className="animate-spin" />
                Full Indexing...
              </>
            ) : (
              <>
                <Database size={18} />
                Full Index
              </>
            )}
          </button>
        )}

        {!isIndexing && groundingStatus !== 'indexed' && (
          <span className="text-xs text-gray-500 ml-1">
            Generates all artefacts + AI Search indexes
          </span>
        )}
      </div>

      {/* Error Display */}
      {error && (
        <div className="mt-3 p-3 bg-red-50 border border-red-200 rounded-lg flex items-start gap-2">
          <AlertTriangle size={16} className="text-red-500 mt-0.5 flex-shrink-0" />
          <div className="text-red-700 text-sm">{error}</div>
        </div>
      )}

      {/* Progress Panel */}
      {showProgress && fullStatus && (
        <div className="mt-4 bg-white border border-gray-200 rounded-xl shadow-sm overflow-hidden">
          {/* Header */}
          <div className="px-4 py-3 bg-gradient-to-r from-indigo-50 to-purple-50 border-b border-gray-200">
            <div className="flex items-center justify-between">
              <h3 className="text-sm font-semibold text-gray-800">Full Index Pipeline</h3>
              <span className={`text-xs px-2 py-0.5 rounded-full font-medium ${
                fullStatus.status === 'indexed' ? 'bg-green-100 text-green-700' :
                fullStatus.status === 'failed' ? 'bg-red-100 text-red-700' :
                fullStatus.status === 'indexing' ? 'bg-blue-100 text-blue-700' :
                'bg-gray-100 text-gray-600'
              }`}>
                {fullStatus.status === 'indexed' ? 'Complete' :
                 fullStatus.status === 'failed' ? 'Failed' :
                 phaseLabels[fullStatus.phase] || fullStatus.currentStep}
              </span>
            </div>
          </div>

          {/* Steps */}
          <div className="p-4 space-y-2">
            {STEPS.map((step) => {
              const stepStatus = step.getStatus(fullStatus);
              const time = step.getTime?.(fullStatus);
              const detail = step.getDetail?.(fullStatus);

              return (
                <div key={step.key} className="flex items-center gap-3 py-1.5">
                  <div className="flex-shrink-0 w-5">
                    {getStepStatusIcon(stepStatus)}
                  </div>
                  <div className="flex-shrink-0 text-gray-400">
                    {step.icon}
                  </div>
                  <div className="flex-1 text-sm font-medium text-gray-700">
                    {step.label}
                  </div>
                  {detail && (
                    <div className="text-xs text-gray-500">{detail}</div>
                  )}
                  {time ? (
                    <div className="flex items-center gap-1 text-xs text-gray-400">
                      <Clock size={12} />
                      {formatTime(time)}
                    </div>
                  ) : null}
                </div>
              );
            })}
          </div>

          {/* Overall Progress Bar */}
          <div className="px-4 pb-4">
            <div className="flex items-center gap-3">
              <div className="flex-1 bg-gray-100 rounded-full h-2 overflow-hidden">
                <div
                  className={`h-full rounded-full transition-all duration-500 ${
                    fullStatus.status === 'indexed' ? 'bg-green-500' :
                    fullStatus.status === 'failed' ? 'bg-red-500' :
                    'bg-gradient-to-r from-indigo-500 to-purple-500'
                  }`}
                  style={{ width: `${fullStatus.overallProgress}%` }}
                />
              </div>
              <span className="text-sm font-medium text-gray-600 w-10 text-right">
                {fullStatus.overallProgress}%
              </span>
            </div>
          </div>

          {/* Summary when complete */}
          {fullStatus.status === 'indexed' && (
            <div className="px-4 pb-4">
              <div className="bg-green-50 border border-green-200 rounded-lg p-3 text-sm text-green-800">
                <div className="font-semibold mb-1">Indexing Complete</div>
                <div className="grid grid-cols-2 gap-1 text-xs">
                  <div>Knowledge Index: {fullStatus.progress.knowledgeIndexUploaded} docs</div>
                  <div>Vocab Index: {fullStatus.progress.vocabIndexUploaded} docs</div>
                  <div>Structural: {formatTime(fullStatus.progress.structuralProcessingTime)}</div>
                  <div>Vocabulary: {formatTime(fullStatus.progress.vocabularyProcessingTime)}</div>
                </div>
              </div>
            </div>
          )}
        </div>
      )}

      {/* Info box when not yet indexed */}
      {!isIndexing && !showProgress && groundingStatus === 'not_indexed' && (
        <div className="mt-3 p-3 bg-indigo-50 border border-indigo-200 rounded-lg text-sm">
          <div className="font-semibold text-indigo-900 mb-1">Full Index Pipeline</div>
          <div className="text-indigo-700 text-xs space-y-1">
            <p>Generates all 8 artefacts: structural grounding, vocabulary grounding, dependency graph, vocabulary micro, chat prompt, knowledge search index, vocabulary search index, and embedding vectors.</p>
            <p className="font-medium">Creates AI Search indexes for semantic search and query rewriting.</p>
          </div>
        </div>
      )}
    </div>
  );
};
