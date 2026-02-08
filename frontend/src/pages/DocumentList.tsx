import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { Link } from 'react-router-dom';
import { documentsApi } from '../services/api';
import { Search, FileText, Trash2, Eye } from 'lucide-react';
import './DocumentList.css';

export default function DocumentList() {
  const [statusFilter, setStatusFilter] = useState<string>('');
  const [searchQuery, setSearchQuery] = useState('');

  const { data: documents = [], isLoading, refetch } = useQuery({
    queryKey: ['documents', statusFilter],
    queryFn: () => documentsApi.getDocuments(statusFilter || undefined),
  });

  const handleDelete = async (documentId: string) => {
    if (confirm('Are you sure you want to delete this document?')) {
      await documentsApi.deleteDocument(documentId);
      refetch();
    }
  };

  const filteredDocuments = documents.filter(doc =>
    doc.title.toLowerCase().includes(searchQuery.toLowerCase()) ||
    doc.issuer.toLowerCase().includes(searchQuery.toLowerCase())
  );

  if (isLoading) {
    return (
      <div className="loading-container">
        <div className="spinner"></div>
        <p>Loading documents...</p>
      </div>
    );
  }

  return (
    <div className="document-list-page">
      <div className="page-header">
        <div>
          <h1>Documents</h1>
          <p>Manage your policy documents</p>
        </div>
        <Link to="/upload" className="btn btn-primary">
          <FileText size={20} />
          <span>Upload New</span>
        </Link>
      </div>

      <div className="filters-bar">
        <div className="search-box">
          <Search size={20} />
          <input
            type="text"
            placeholder="Search documents..."
            value={searchQuery}
            onChange={(e) => setSearchQuery(e.target.value)}
          />
        </div>

        <div className="filter-group">
          <label>Status:</label>
          <select value={statusFilter} onChange={(e) => setStatusFilter(e.target.value)}>
            <option value="">All</option>
            <option value="uploaded">Uploaded</option>
            <option value="processing">Processing</option>
            <option value="processed">Processed</option>
            <option value="failed">Failed</option>
          </select>
        </div>
      </div>

      {filteredDocuments.length === 0 ? (
        <div className="empty-state">
          <FileText size={64} />
          <h2>No documents found</h2>
          <p>Upload your first document to get started</p>
          <Link to="/upload" className="btn btn-primary">Upload Document</Link>
        </div>
      ) : (
        <div className="documents-table">
          <table>
            <thead>
              <tr>
                <th>Title</th>
                <th>Issuer</th>
                <th>Version</th>
                <th>Status</th>
                <th>Uploaded</th>
                <th>Sections</th>
                <th>Actions</th>
              </tr>
            </thead>
            <tbody>
              {filteredDocuments.map(doc => (
                <tr key={doc.id}>
                  <td className="title-cell">
                    <FileText size={18} />
                    <span>{doc.title}</span>
                  </td>
                  <td>{doc.issuer}</td>
                  <td>v{doc.version}</td>
                  <td>
                    <span className={`status-badge ${doc.status}`}>
                      {doc.status}
                    </span>
                  </td>
                  <td>{new Date(doc.uploadedDate).toLocaleDateString()}</td>
                  <td>{doc.statistics.totalSections || '-'}</td>
                  <td className="actions-cell">
                    <Link to={`/documents/${doc.docId}`} className="icon-btn" title="View">
                      <Eye size={18} />
                    </Link>
                    <button
                      onClick={() => handleDelete(doc.docId)}
                      className="icon-btn delete"
                      title="Delete"
                    >
                      <Trash2 size={18} />
                    </button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </div>
  );
}
