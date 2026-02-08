import axios from 'axios';
import type {
  IndexingStatus,
  DocumentGrounding,
  StructuralGrounding,
  VocabularyGrounding,
  FullIndexingStatus,
} from '../types/grounding';

const API_BASE_URL = import.meta.env.VITE_API_BASE_URL || '/api';

export const indexingApi = {
  // Start indexing a document (basic grounding only)
  async indexDocument(docId: string): Promise<{ message: string; docId: string; status: string }> {
    const response = await axios.post(`${API_BASE_URL}/index/${docId}`);
    return response.data;
  },

  // Full index: grounding + AI Search ETL
  async fullIndexDocument(docId: string): Promise<{ message: string; docId: string; status: string }> {
    const response = await axios.post(`${API_BASE_URL}/index/${docId}/full`);
    return response.data;
  },

  // Get basic indexing status
  async getIndexingStatus(docId: string): Promise<IndexingStatus> {
    const response = await axios.get(`${API_BASE_URL}/index/status/${docId}`);
    return response.data;
  },

  // Get full indexing status (includes AI Search progress)
  async getFullIndexingStatus(docId: string): Promise<FullIndexingStatus> {
    const response = await axios.get(`${API_BASE_URL}/index/${docId}/full-status`);
    return response.data;
  },

  // Get structural grounding
  async getStructuralGrounding(docId: string): Promise<DocumentGrounding> {
    const response = await axios.get(`${API_BASE_URL}/grounding/${docId}/structural`);
    return response.data;
  },

  // Get vocabulary grounding
  async getVocabularyGrounding(docId: string): Promise<DocumentGrounding> {
    const response = await axios.get(`${API_BASE_URL}/grounding/${docId}/vocabulary`);
    return response.data;
  },

  // Get vocabulary micro
  async getVocabularyMicro(docId: string): Promise<DocumentGrounding> {
    const response = await axios.get(`${API_BASE_URL}/grounding/${docId}/vocabulary_micro`);
    return response.data;
  },

  // Get dependency graph
  async getDependencyGraph(docId: string): Promise<DocumentGrounding> {
    const response = await axios.get(`${API_BASE_URL}/grounding/${docId}/dependency_graph`);
    return response.data;
  },

  // Get chat prompt
  async getChatPrompt(docId: string): Promise<DocumentGrounding> {
    const response = await axios.get(`${API_BASE_URL}/grounding/${docId}/chat_prompt`);
    return response.data;
  },

  // Update structural grounding
  async updateStructuralGrounding(docId: string, data: StructuralGrounding): Promise<void> {
    await axios.put(`${API_BASE_URL}/grounding/${docId}/structural`, data);
  },

  // Update vocabulary grounding
  async updateVocabularyGrounding(docId: string, data: VocabularyGrounding): Promise<void> {
    await axios.put(`${API_BASE_URL}/grounding/${docId}/vocabulary`, data);
  },

  // Delete all grounding for a document
  async deleteGrounding(docId: string): Promise<void> {
    await axios.delete(`${API_BASE_URL}/grounding/${docId}`);
  },

  // Re-index a document
  async reIndexDocument(docId: string): Promise<{ message: string; docId: string; status: string }> {
    const response = await axios.post(`${API_BASE_URL}/index/${docId}/reindex`);
    return response.data;
  },
};
