import { useParams } from 'react-router-dom';
import { StructuralGroundingViewer } from '../features/indexing/components/StructuralGroundingViewer';

/** Wrapper for embedding StructuralGroundingViewer inside GroundingLayout (no header/back button). */
export default function StructuralGroundingTab() {
  const { documentId } = useParams<{ documentId: string }>();
  if (!documentId) return <div>Invalid document ID</div>;
  return <StructuralGroundingViewer docId={documentId} />;
}
