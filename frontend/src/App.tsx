import { BrowserRouter, Routes, Route, Navigate } from 'react-router-dom';
import Layout from './components/Layout';
import Dashboard from './pages/Dashboard';
import Upload from './pages/Upload';
import DocumentList from './pages/DocumentList';
import DocumentViewer from './pages/DocumentViewer';
import SectionEditor from './pages/SectionEditor';


// Grounding explorer screens
import GroundingLayout from './pages/GroundingLayout';
import GroundingSummary from './features/grounding/GroundingSummary';
import SystemPromptEditor from './features/prompt/SystemPromptEditor';
import DependencyGraphPage from './features/dependencies/DependencyGraphPage';
import StructuralGroundingTab from './pages/StructuralGroundingTab';
import VocabularyGroundingTab from './pages/VocabularyGroundingTab';
import SearchIndexInspector from './features/search/SearchIndexInspector';
import EmbeddingVisualiser from './features/embeddings/EmbeddingVisualiser';
import SynonymManager from './features/synonyms/SynonymManager';
import PromptTemplateGallery from './features/prompt/PromptTemplateGallery';

function App() {
  return (
    <BrowserRouter>
      <Routes>
        <Route path="/" element={<Layout />}>
          <Route index element={<Navigate to="/dashboard" replace />} />
          <Route path="dashboard" element={<Dashboard />} />
          <Route path="upload" element={<Upload />} />
          <Route path="documents" element={<DocumentList />} />
          <Route path="documents/:documentId" element={<DocumentViewer />} />
          <Route path="documents/:documentId/sections/:sectionId/edit" element={<SectionEditor />} />

          {/* Grounding explorer – tabbed layout with 9 screens */}
          <Route path="grounding/:documentId" element={<GroundingLayout />}>
            <Route index element={<Navigate to="summary" replace />} />
            <Route path="summary" element={<GroundingSummary />} />
            <Route path="prompt" element={<SystemPromptEditor />} />
            <Route path="dependencies" element={<DependencyGraphPage />} />
            <Route path="structural" element={<StructuralGroundingTab />} />
            <Route path="vocabulary" element={<VocabularyGroundingTab />} />
            <Route path="search-index" element={<SearchIndexInspector />} />
            <Route path="embeddings" element={<EmbeddingVisualiser />} />
            <Route path="synonyms" element={<SynonymManager />} />
            <Route path="templates" element={<PromptTemplateGallery />} />
          </Route>
        </Route>
      </Routes>
    </BrowserRouter>
  );
}

export default App;
