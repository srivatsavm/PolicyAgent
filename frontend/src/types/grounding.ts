export interface DocumentMetadata {
  id: string;
  type: string;
  docId: string;
  status: 'uploaded' | 'processing' | 'processed' | 'failed';
  documentType: string;
  title: string;
  issuer: string;
  version: string;
  storageUrl: string;
  uploadedBy: string;
  uploadedDate: string;
  processedDate?: string;
  fileSize: number;
  errorMessage?: string;
  statistics: DocumentStatistics;
  groundingStatus?: 'not_indexed' | 'indexing' | 'indexed' | 'failed';
  hasGrounding?: boolean;
  indexedDate?: string;
}

export interface DocumentStatistics {
  totalSections: number;
  totalTocItems: number;
  totalTables: number;
  totalFormulas: number;
  totalDefinitions: number;
}

export interface DocumentGrounding {
  id: string;
  docId: string;
  type: string;
  groundingType: 'structural' | 'vocabulary';
  version: string;
  generatedDate: string;
  processingTimeMs: number;
  data: StructuralGrounding | VocabularyGrounding;
}

export interface StructuralGrounding {
  meta: StructuralMeta;
  section_hierarchy: HierarchyNode[];
  navigation_map: NavigationMap;
  section_index: Record<string, SectionIndexEntry>;
  cross_references: CrossReference[];
  table_section_map: Record<string, TableSectionMapping>;
}

export interface StructuralMeta {
  version: string;
  generated: string;
  sourceFile: string;
  sourceSha256: string;
  processingTime: string;
  counts: StructuralCounts;
}

export interface StructuralCounts {
  total_sections: number;
  level_1: number;
  level_2: number;
  level_3: number;
  cross_references: number;
  tables: number;
}

export interface HierarchyNode {
  sectionId: string;
  title: string;
  level: number;
  parentId?: string;
  children: string[];
  order: number;
}

export interface NavigationMap {
  by_intent: Record<string, string[]>;
  by_keyword: Record<string, string[]>;
  quick_access: QuickAccessItem[];
}

export interface QuickAccessItem {
  label: string;
  sectionId: string;
  icon: string;
}

export interface SectionIndexEntry {
  title: string;
  pageRange: string;
  keywords: string[];
  relatedSections: string[];
  tableIds: string[];
}

export interface CrossReference {
  fromSection: string;
  toSection: string;
  type: 'parent_child' | 'definition_reference' | 'exclusion_reference' | 'process_reference';
  context: string;
  referencedTerms: string[];
}

export interface TableSectionMapping {
  title: string;
  sectionId: string;
  purpose: string;
}

export interface VocabularyGrounding {
  meta: VocabularyMeta;
  benefit_names: string[];
  canonical_terms: CanonicalTerm[];
  definition_terms: DefinitionTermGrounding[];
  table_catalog: TableCatalog[];
  table_entity_index: TableEntity[];
  synonym_map: Record<string, string[]>;
  normalization: NormalizationRules;
  intent_hints: Record<string, IntentHint>;
  embedding_anchors: EmbeddingAnchor[];
}

export interface VocabularyMeta {
  version: string;
  generated: string;
  counts: VocabularyCounts;
  embeddingPolicy: string;
}

export interface VocabularyCounts {
  canonical_terms: number;
  definitions: number;
  synonyms: number;
  embedding_anchors: number;
}

export interface CanonicalTerm {
  term: string;
  normalized: string;
  sectionIds: string[];
  intentHint: string;
  examples: string[];
}

export interface DefinitionTermGrounding {
  term: string;
  normalized: string;
  definition: string;
  aliases: string[];
  category: string;
  sectionId: string;
  intentHint: string;
}

export interface TableCatalog {
  tableId: string;
  title: string;
  headers: string[];
  entityCount: number;
  intentHint: string;
}

export interface TableEntity {
  entityText: string;
  tableId: string;
  sectionId: string;
  confidence: number;
  intentHint: string;
}

export interface NormalizationRules {
  lowercase: boolean;
  remove_punctuation: boolean;
  collapse_whitespace: boolean;
}

export interface IntentHint {
  description: string;
  exampleQueries: string[];
}

export interface EmbeddingAnchor {
  anchorId: string;
  anchorText: string;
  conceptType: string;
  sectionId: string;
  purpose: string;
}

export interface IndexingStatus {
  docId: string;
  status: 'not_indexed' | 'indexing' | 'indexed' | 'failed';
  startedDate?: string;
  completedDate?: string;
  currentStep: string;
  progress: IndexingProgress;
  errorMessage?: string;
}

export interface IndexingProgress {
  structuralCompleted: boolean;
  structuralProcessingTime: number;
  vocabularyCompleted: boolean;
  vocabularyProcessingTime: number;
  vocabularyProgress: VocabularyProgress;
}

export interface VocabularyProgress {
  canonicalTerms: number;
  definitions: number;
  synonyms: number;
  anchors: number;
}

// ═══════════════════════════════════════════
// Full Indexing Pipeline Types
// ═══════════════════════════════════════════

export interface FullIndexingProgress {
  structuralCompleted: boolean;
  structuralProcessingTime: number;
  vocabularyCompleted: boolean;
  vocabularyProcessingTime: number;
  dependencyGraphCompleted: boolean;
  dependencyGraphProcessingTime: number;
  vocabularyMicroCompleted: boolean;
  chatPromptCompleted: boolean;
  knowledgeIndexCompleted: boolean;
  knowledgeIndexDocCount: number;
  knowledgeIndexUploaded: number;
  knowledgeIndexProcessingTime: number;
  vocabIndexCompleted: boolean;
  vocabIndexDocCount: number;
  vocabIndexUploaded: number;
  vocabIndexProcessingTime: number;
}

export interface FullIndexingStatus {
  docId: string;
  status: 'not_indexed' | 'indexing' | 'indexed' | 'failed';
  phase: 'none' | 'grounding' | 'derived' | 'ai_search' | 'complete' | 'failed';
  startedDate?: string;
  completedDate?: string;
  currentStep: string;
  overallProgress: number;
  progress: FullIndexingProgress;
  errorMessage?: string;
}

export type StepStatus = 'pending' | 'running' | 'completed' | 'failed' | 'skipped';

export interface DocumentContent {
  id: string;
  docId: string;
  type: string;
  toc: TocItem[];
  sections: Section[];
  tables: Table[];
  formulas: Formula[];
  definitions: DefinitionsSection;
}

export interface TocItem {
  tocId: string;
  title: string;
  level: number;
  order: number;
  sectionId: string;
  page: number;
  pdfPages: number[];
  printedPages: string[];
  children: TocItem[];
}

export interface Section {
  sectionId: string;
  title: string;
  level: number;
  sectionPath: string;
  parentSectionId?: string;
  childSectionIds: string[];
  canonicalTerms: string[];
  keywords: string[];
  guideHints: string[];
  pageRange: PageRange;
  pdfPages: number[];
  printedPages: string[];
  content: string;
}

export interface PageRange {
  start: number;
  end: number;
}

export interface Table {
  tableId: string;
  title: string;
  sectionId: string;
  headers: string[];
  rows: string[][];
  pageNumber: number;
}

export interface Formula {
  formulaId: string;
  title: string;
  expression: string;
  description: string;
  sectionId: string;
  variables: FormulaVariable[];
  pageNumber: number;
}

export interface FormulaVariable {
  name: string;
  description: string;
  type: string;
  defaultValue?: string;
}

export interface DefinitionsSection {
  definitionsSectionId: string;
  terms: DefinitionTerm[];
}

export interface DefinitionTerm {
  term: string;
  definition: string;
  sectionId: string;
  aliases: string[];
}
