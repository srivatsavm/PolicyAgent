/**
 * API service for the Grounding Explorer screens.
 * All endpoints follow the pattern from the design doc.
 * Uses the same base URL pattern as indexingApi.
 */

import axios from 'axios';
import type {
  GroundingSummaryData,
  ChatPromptData,
  DependencyGraphData,
  SearchIndexBrowseResult,
  SearchQueryResult,
  EmbeddingData,
  NearestAnchorResult,
  SynonymMapData,
  SynonymEntry,
  PromptTemplateConfig,
} from '../types/groundingExplorer';
import type {
  DocumentGrounding,
} from '../types/grounding';

const API_BASE_URL = import.meta.env.VITE_API_BASE_URL || '/api';

/**
 * Validates that a 200-OK response doesn't actually contain an error payload.
 * The backend returns `{ error: "..." }` with HTTP 200 for unknown grounding
 * types, which would otherwise silently bypass catch blocks.
 */
function assertNotErrorPayload<T>(data: T): T {
  if (data && typeof data === 'object' && 'error' in data && Object.keys(data).length <= 2) {
    throw new Error((data as any).error || 'API returned error payload');
  }
  return data;
}

export const groundingExplorerApi = {
  // ─── Summary ─────────────────────────────────────────────
  async getSummary(docId: string): Promise<GroundingSummaryData> {
    const response = await axios.get(`${API_BASE_URL}/grounding/${docId}/summary`);
    return assertNotErrorPayload(response.data);
  },

  // ─── Chat Prompt ─────────────────────────────────────────
  async getChatPrompt(docId: string): Promise<ChatPromptData> {
    const response = await axios.get(`${API_BASE_URL}/grounding/${docId}/chat_prompt`);
    return assertNotErrorPayload(response.data);
  },

  async updateChatPrompt(docId: string, prompt: string): Promise<void> {
    await axios.put(`${API_BASE_URL}/grounding/${docId}/chat_prompt`, { userEdited: prompt });
  },

  // ─── Dependency Graph ────────────────────────────────────
  async getDependencyGraph(docId: string): Promise<DependencyGraphData> {
    const response = await axios.get(`${API_BASE_URL}/grounding/${docId}/dependency_graph`);
    return assertNotErrorPayload(response.data);
  },

  // ─── Search Index ────────────────────────────────────────
  async browseSearchIndex(
    indexName: string,
    params?: { docId?: string; type?: string; top?: number; skip?: number }
  ): Promise<SearchIndexBrowseResult> {
    const response = await axios.get(`${API_BASE_URL}/search/${indexName}/browse`, { params });
    return assertNotErrorPayload(response.data);
  },

  async testSearchQuery(
    indexName: string,
    query: string,
    top: number = 10
  ): Promise<SearchQueryResult> {
    const response = await axios.post(`${API_BASE_URL}/search/${indexName}/query`, { query, top });
    return response.data;
  },

  // ─── Embeddings ──────────────────────────────────────────
  async getEmbeddings(docId: string): Promise<EmbeddingData> {
    const response = await axios.get(`${API_BASE_URL}/grounding/${docId}/embeddings`);
    return assertNotErrorPayload(response.data);
  },

  async findNearestAnchors(
    docId: string,
    query: string,
    top: number = 5
  ): Promise<NearestAnchorResult[]> {
    const response = await axios.post(`${API_BASE_URL}/embeddings/nearest`, {
      docId,
      query,
      top,
    });
    return response.data;
  },

  // ─── Synonyms ────────────────────────────────────────────
  async getSynonyms(docId: string): Promise<SynonymMapData> {
    const response = await axios.get(`${API_BASE_URL}/grounding/${docId}/synonyms`);
    return assertNotErrorPayload(response.data);
  },

  async updateSynonyms(docId: string, entries: SynonymEntry[]): Promise<void> {
    await axios.put(`${API_BASE_URL}/grounding/${docId}/synonyms`, { entries });
  },

  // ─── Prompt Templates ────────────────────────────────────
  async getPromptTemplates(docId: string): Promise<PromptTemplateConfig> {
    const response = await axios.get(`${API_BASE_URL}/grounding/${docId}/prompt_templates`);
    return assertNotErrorPayload(response.data);
  },

  async updatePromptTemplates(docId: string, config: PromptTemplateConfig): Promise<void> {
    await axios.put(`${API_BASE_URL}/grounding/${docId}/prompt_templates`, config);
  },

  // ─── Vocabulary Micro (reuse existing) ───────────────────
  async getVocabularyMicro(docId: string): Promise<DocumentGrounding> {
    const response = await axios.get(`${API_BASE_URL}/grounding/${docId}/vocabulary_micro`);
    return response.data;
  },

  // ─── Structural Grounding (reuse existing) ───────────────
  async getStructuralGrounding(docId: string): Promise<DocumentGrounding> {
    const response = await axios.get(`${API_BASE_URL}/grounding/${docId}/structural`);
    return response.data;
  },

  // ─── Vocabulary Full (reuse existing) ────────────────────
  async getVocabularyGrounding(docId: string): Promise<DocumentGrounding> {
    const response = await axios.get(`${API_BASE_URL}/grounding/${docId}/vocabulary`);
    return response.data;
  },
};
