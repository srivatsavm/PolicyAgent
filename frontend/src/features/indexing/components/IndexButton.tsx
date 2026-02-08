import React from 'react';
import { indexingApi } from '@/services/indexingApi';

interface IndexButtonProps {
  docId: string;
  groundingStatus?: string;
  onIndexStart?: () => void;
  onIndexComplete?: () => void;
}

export const IndexButton: React.FC<IndexButtonProps> = ({
  docId,
  groundingStatus = 'not_indexed',
  onIndexStart,
  onIndexComplete,
}) => {
  const [isIndexing, setIsIndexing] = React.useState(false);
  const [error, setError] = React.useState<string | null>(null);

  const handleIndex = async () => {
    try {
      setIsIndexing(true);
      setError(null);
      onIndexStart?.();

      await indexingApi.indexDocument(docId);

      // Poll for completion
      const pollInterval = setInterval(async () => {
        const status = await indexingApi.getIndexingStatus(docId);
        if (status.status === 'indexed') {
          clearInterval(pollInterval);
          setIsIndexing(false);
          onIndexComplete?.();
        } else if (status.status === 'failed') {
          clearInterval(pollInterval);
          setIsIndexing(false);
          setError(status.errorMessage || 'Indexing failed');
        }
      }, 2000);

      // Timeout after 5 minutes
      setTimeout(() => {
        clearInterval(pollInterval);
        if (isIndexing) {
          setIsIndexing(false);
          setError('Indexing timeout');
        }
      }, 300000);
    } catch (err: any) {
      setIsIndexing(false);
      setError(err.response?.data?.error || err.message);
    }
  };

  const handleReIndex = async () => {
    if (!confirm('Are you sure you want to re-index this document? This will replace existing grounding data.')) {
      return;
    }

    try {
      setIsIndexing(true);
      setError(null);
      onIndexStart?.();

      await indexingApi.reIndexDocument(docId);
      setIsIndexing(false);
      onIndexComplete?.();
    } catch (err: any) {
      setIsIndexing(false);
      setError(err.response?.data?.error || err.message);
    }
  };

  if (groundingStatus === 'indexed') {
    return (
      <div className="flex gap-2">
        <button
          onClick={handleReIndex}
          disabled={isIndexing}
          className="px-4 py-2 bg-orange-500 text-white rounded-lg hover:bg-orange-600 disabled:opacity-50 disabled:cursor-not-allowed transition-colors"
        >
          {isIndexing ? '🔄 Re-indexing...' : '🔄 Re-index Document'}
        </button>
        {error && (
          <div className="text-red-600 text-sm mt-2">
            ⚠️ {error}
          </div>
        )}
      </div>
    );
  }

  if (groundingStatus === 'indexing') {
    return (
      <div className="flex items-center gap-2">
        <div className="animate-spin rounded-full h-5 w-5 border-b-2 border-blue-600"></div>
        <span className="text-blue-600 font-medium">Indexing in progress...</span>
      </div>
    );
  }

  return (
    <div>
      <button
        onClick={handleIndex}
        disabled={isIndexing}
        className="px-6 py-3 bg-gradient-to-r from-purple-600 to-blue-600 text-white rounded-lg hover:from-purple-700 hover:to-blue-700 disabled:opacity-50 disabled:cursor-not-allowed transition-all shadow-lg hover:shadow-xl"
      >
        {isIndexing ? '⏳ Indexing...' : '📐 Index Document'}
      </button>
      {error && (
        <div className="text-red-600 text-sm mt-2">
          ⚠️ {error}
        </div>
      )}
      {!isIndexing && groundingStatus === 'not_indexed' && (
        <div className="mt-3 p-3 bg-blue-50 border border-blue-200 rounded-lg text-sm">
          <div className="font-semibold text-blue-900 mb-1">📚 What is indexing?</div>
          <div className="text-blue-700">
            Indexing generates smart navigation maps, synonym recognition, and semantic search capabilities for this document.
          </div>
        </div>
      )}
    </div>
  );
};
