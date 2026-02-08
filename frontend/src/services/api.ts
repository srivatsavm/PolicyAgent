import axios from 'axios';
import type {
  DocumentMetadata,
  DocumentContent,
  Section,
  Table,
  Formula,
  DefinitionTerm,
  TocItem,
  ProcessingStatus,
  UploadResponse,
  UploadDocumentData,
} from '../types';

const API_BASE_URL = '/api';

const api = axios.create({
  baseURL: API_BASE_URL,
  headers: {
    'Content-Type': 'application/json',
  },
});

export const documentsApi = {
  // Upload document with metadata
  uploadDocument: async (data: UploadDocumentData): Promise<UploadResponse> => {
    const formData = new FormData();
    formData.append('file', data.file);
    if (data.title) formData.append('title', data.title);
    if (data.contractName) formData.append('contractName', data.contractName);
    if (data.description) formData.append('description', data.description);
    if (data.lineOfBusiness) formData.append('lineOfBusiness', data.lineOfBusiness);
    if (data.businessUnit) formData.append('businessUnit', data.businessUnit);
    if (data.l400Codes && data.l400Codes.length > 0) formData.append('l400Codes', data.l400Codes.join(','));
    if (data.customCodes && data.customCodes.length > 0) formData.append('customCodes', data.customCodes.join(','));
    if (data.fundNames && data.fundNames.length > 0) formData.append('fundNames', data.fundNames.join(','));
    if (data.policyReplacementDate) formData.append('policyReplacementDate', data.policyReplacementDate);

    const response = await api.post<UploadResponse>('/documents/upload', formData, {
      headers: {
        'Content-Type': 'multipart/form-data',
      },
    });
    return response.data;
  },

  // Get all documents
  getDocuments: async (status?: string): Promise<DocumentMetadata[]> => {
    const params = status ? { status } : {};
    const response = await api.get<DocumentMetadata[]>('/documents', { params });
    return response.data;
  },

  // Get document metadata
  getMetadata: async (documentId: string): Promise<DocumentMetadata> => {
    const response = await api.get<DocumentMetadata>(`/documents/${documentId}/metadata`);
    return response.data;
  },

  // Process document
  processDocument: async (documentId: string): Promise<ProcessingStatus> => {
    const response = await api.post<ProcessingStatus>(`/documents/${documentId}/process`);
    return response.data;
  },

  // Get processing status
  getProcessingStatus: async (documentId: string): Promise<ProcessingStatus> => {
    const response = await api.get<ProcessingStatus>(`/documents/${documentId}/process-status`);
    return response.data;
  },

  // Get full document
  getDocument: async (documentId: string): Promise<DocumentContent> => {
    const response = await api.get<DocumentContent>(`/documents/${documentId}`);
    return response.data;
  },

  // Delete document
  deleteDocument: async (documentId: string): Promise<void> => {
    await api.delete(`/documents/${documentId}`);
  },

  // Get TOC
  getTOC: async (documentId: string): Promise<TocItem[]> => {
    const response = await api.get<TocItem[]>(`/documents/${documentId}/toc`);
    return response.data;
  },

  // Get sections
  getSections: async (documentId: string, filters?: { level?: number; parentId?: string }): Promise<Section[]> => {
    const response = await api.get<Section[]>(`/documents/${documentId}/sections`, {
      params: filters,
    });
    return response.data;
  },

  // Get single section
  getSection: async (documentId: string, sectionId: string): Promise<Section> => {
    const response = await api.get<Section>(`/documents/${documentId}/sections/${sectionId}`);
    return response.data;
  },

  // Update section
  updateSection: async (documentId: string, sectionId: string, section: Section): Promise<Section> => {
    const response = await api.put<Section>(`/documents/${documentId}/sections/${sectionId}`, section);
    return response.data;
  },

  // Get tables
  getTables: async (documentId: string): Promise<Table[]> => {
    const response = await api.get<Table[]>(`/documents/${documentId}/tables`);
    return response.data;
  },

  // Update table
  updateTable: async (documentId: string, tableId: string, table: Table): Promise<Table> => {
    const response = await api.put<Table>(`/documents/${documentId}/tables/${tableId}`, table);
    return response.data;
  },

  // Get formulas
  getFormulas: async (documentId: string): Promise<Formula[]> => {
    const response = await api.get<Formula[]>(`/documents/${documentId}/formulas`);
    return response.data;
  },

  // Get definitions
  getDefinitions: async (documentId: string): Promise<DefinitionTerm[]> => {
    const response = await api.get<DefinitionTerm[]>(`/documents/${documentId}/definitions`);
    return response.data;
  },

  // Update definitions
  updateDefinitions: async (documentId: string, terms: DefinitionTerm[]): Promise<DefinitionTerm[]> => {
    const response = await api.put<DefinitionTerm[]>(`/documents/${documentId}/definitions`, terms);
    return response.data;
  },

  // Search document
  searchDocument: async (documentId: string, query: string, types?: string[]): Promise<any> => {
    const params = {
      q: query,
      type: types?.join(','),
    };
    const response = await api.get(`/documents/${documentId}/search`, { params });
    return response.data;
  },
};
