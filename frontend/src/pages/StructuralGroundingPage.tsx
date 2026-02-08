import { useParams, Link } from 'react-router-dom';
import { ArrowLeft } from 'lucide-react';
import { StructuralGroundingViewer } from '../features/indexing/components/StructuralGroundingViewer';

export default function StructuralGroundingPage() {
  const { documentId } = useParams<{ documentId: string }>();

  if (!documentId) {
    return <div>Invalid document ID</div>;
  }

  return (
    <div className="min-h-screen">
      <div className="p-4 bg-white shadow-md">
        <Link to={`/documents/${documentId}`} className="inline-flex items-center gap-2 text-purple-600 hover:text-purple-800">
          <ArrowLeft size={20} />
          <span>Back to Document</span>
        </Link>
      </div>
      <StructuralGroundingViewer docId={documentId} />
    </div>
  );
}
