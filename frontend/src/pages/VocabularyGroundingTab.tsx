import { useParams } from 'react-router-dom';
import { VocabularyGroundingViewer } from '../features/indexing/components/VocabularyGroundingViewer';

/** Wrapper for embedding VocabularyGroundingViewer inside GroundingLayout (no header/back button). */
export default function VocabularyGroundingTab() {
  const { documentId } = useParams<{ documentId: string }>();
  if (!documentId) return <div>Invalid document ID</div>;
  return <VocabularyGroundingViewer docId={documentId} />;
}
