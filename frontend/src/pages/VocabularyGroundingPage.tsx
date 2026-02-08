import { useParams, Link } from 'react-router-dom';
import { ArrowLeft } from 'lucide-react';
import { VocabularyGroundingViewer } from '../features/indexing/components/VocabularyGroundingViewer';

export default function VocabularyGroundingPage() {
  const { documentId } = useParams<{ documentId: string }>();

  if (!documentId) {
    return <div>Invalid document ID</div>;
  }

  return (
    <div className="min-h-screen">
      <div className="p-4 bg-white shadow-md">
        <Link to={`/documents/${documentId}`} className="inline-flex items-center gap-2 text-pink-600 hover:text-pink-800">
          <ArrowLeft size={20} />
          <span>Back to Document</span>
        </Link>
      </div>
      <VocabularyGroundingViewer docId={documentId} />
    </div>
  );
}
