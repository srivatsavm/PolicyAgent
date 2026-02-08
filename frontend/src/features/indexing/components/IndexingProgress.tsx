import React from 'react';
import type { IndexingStatus } from '../../../types/grounding';

interface IndexingProgressProps {
  status: IndexingStatus;
}

export const IndexingProgress: React.FC<IndexingProgressProps> = ({ status }) => {
  const calculateProgress = (): number => {
    if (status.status === 'indexed') return 100;
    if (status.status === 'failed') return 0;
    
    let progress = 10; // Started
    if (status.progress.structuralCompleted) progress += 40;
    if (status.progress.vocabularyCompleted) progress += 50;
    else if (status.currentStep.includes('Vocabulary')) {
      // Estimate vocabulary progress
      const vocabProgress = status.progress.vocabularyProgress;
      const estimated = (vocabProgress.canonicalTerms + vocabProgress.definitions + 
                        vocabProgress.synonyms + vocabProgress.anchors) / 4;
      progress += estimated * 0.5;
    }
    
    return Math.min(progress, 100);
  };

  const progress = calculateProgress();

  return (
    <div className="bg-white rounded-xl shadow-lg p-6 max-w-2xl mx-auto">
      <div className="mb-4">
        <div className="flex justify-between items-center mb-2">
          <h3 className="text-xl font-bold text-gray-800">
            {status.status === 'indexed' ? '✅ Indexing Complete' : '⏳ Indexing in Progress'}
          </h3>
          <span className="text-2xl font-bold text-purple-600">{progress}%</span>
        </div>
        
        {/* Progress Bar */}
        <div className="w-full bg-gray-200 rounded-full h-3 overflow-hidden">
          <div
            className="h-full bg-gradient-to-r from-purple-600 to-blue-600 transition-all duration-500 ease-out"
            style={{ width: `${progress}%` }}
          ></div>
        </div>
      </div>

      {/* Current Step */}
      <div className="mb-4 p-3 bg-blue-50 border border-blue-200 rounded-lg">
        <div className="text-sm font-semibold text-blue-900">Current Step:</div>
        <div className="text-blue-700">{status.currentStep}</div>
      </div>

      {/* Step Breakdown */}
      <div className="space-y-3">
        {/* Document Analysis */}
        <div className="flex items-center gap-3">
          <div className="text-2xl">
            {progress >= 10 ? '✅' : '⏳'}
          </div>
          <div className="flex-1">
            <div className="font-semibold text-gray-800">Document Analysis</div>
            <div className="text-sm text-gray-600">Loading document content</div>
          </div>
        </div>

        {/* Structural Grounding */}
        <div className="flex items-center gap-3">
          <div className="text-2xl">
            {status.progress.structuralCompleted ? '✅' : 
             status.currentStep.includes('Structural') ? '⏳' : '⏸️'}
          </div>
          <div className="flex-1">
            <div className="font-semibold text-gray-800">Structural Grounding</div>
            <div className="text-sm text-gray-600">
              Building section hierarchy and navigation maps
            </div>
            {status.progress.structuralCompleted && (
              <div className="text-xs text-green-600 font-medium">
                Completed in {status.progress.structuralProcessingTime.toFixed(1)}ms
              </div>
            )}
          </div>
        </div>

        {/* Vocabulary Grounding */}
        <div className="flex items-center gap-3">
          <div className="text-2xl">
            {status.progress.vocabularyCompleted ? '✅' : 
             status.currentStep.includes('Vocabulary') ? '⏳' : '⏸️'}
          </div>
          <div className="flex-1">
            <div className="font-semibold text-gray-800">Vocabulary Grounding</div>
            <div className="text-sm text-gray-600">
              Extracting terms, definitions, and synonyms
            </div>
            {!status.progress.vocabularyCompleted && status.currentStep.includes('Vocabulary') && (
              <div className="mt-2 space-y-1">
                <div className="flex justify-between text-xs">
                  <span>Canonical Terms:</span>
                  <span className="font-semibold">{status.progress.vocabularyProgress.canonicalTerms}</span>
                </div>
                <div className="flex justify-between text-xs">
                  <span>Definitions:</span>
                  <span className="font-semibold">{status.progress.vocabularyProgress.definitions}</span>
                </div>
                <div className="flex justify-between text-xs">
                  <span>Synonyms:</span>
                  <span className="font-semibold">{status.progress.vocabularyProgress.synonyms}</span>
                </div>
                <div className="flex justify-between text-xs">
                  <span>Anchors:</span>
                  <span className="font-semibold">{status.progress.vocabularyProgress.anchors}</span>
                </div>
              </div>
            )}
            {status.progress.vocabularyCompleted && (
              <div className="text-xs text-green-600 font-medium">
                Completed in {status.progress.vocabularyProcessingTime.toFixed(1)}ms
              </div>
            )}
          </div>
        </div>

        {/* Finalization */}
        <div className="flex items-center gap-3">
          <div className="text-2xl">
            {status.status === 'indexed' ? '✅' : '⏸️'}
          </div>
          <div className="flex-1">
            <div className="font-semibold text-gray-800">Finalization</div>
            <div className="text-sm text-gray-600">Saving grounding data</div>
          </div>
        </div>
      </div>

      {/* Error Message */}
      {status.status === 'failed' && status.errorMessage && (
        <div className="mt-4 p-3 bg-red-50 border border-red-200 rounded-lg">
          <div className="text-sm font-semibold text-red-900">❌ Error:</div>
          <div className="text-red-700 text-sm">{status.errorMessage}</div>
        </div>
      )}

      {/* Completion Summary */}
      {status.status === 'indexed' && (
        <div className="mt-4 p-4 bg-green-50 border border-green-200 rounded-lg">
          <div className="text-sm font-semibold text-green-900 mb-2">🎉 Indexing Successful!</div>
          <div className="grid grid-cols-2 gap-3 text-sm">
            <div>
              <span className="text-gray-600">Structural:</span>
              <span className="font-semibold text-green-700 ml-2">
                {status.progress.structuralProcessingTime.toFixed(1)}ms
              </span>
            </div>
            <div>
              <span className="text-gray-600">Vocabulary:</span>
              <span className="font-semibold text-green-700 ml-2">
                {status.progress.vocabularyProcessingTime.toFixed(1)}ms
              </span>
            </div>
          </div>
          <div className="mt-2 text-xs text-gray-600">
            Started: {status.startedDate ? new Date(status.startedDate).toLocaleString() : 'N/A'}
          </div>
          <div className="text-xs text-gray-600">
            Completed: {status.completedDate ? new Date(status.completedDate).toLocaleString() : 'N/A'}
          </div>
        </div>
      )}
    </div>
  );
};
