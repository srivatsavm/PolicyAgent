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
  groundingStatus?: string;
  hasGrounding?: boolean;
  indexedDate?: string;
  // Enhanced metadata fields
  lineOfBusiness?: string;
  businessUnit?: string;
  l400Codes?: string[];
  customCodes?: string[];
  fundNames?: string[];
  contractName?: string;
  description?: string;
  policyReplacementDate?: string;
}

export interface DocumentStatistics {
  totalSections: number;
  totalTocItems: number;
  totalTables: number;
  totalFormulas: number;
  totalDefinitions: number;
}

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
  sectionText?: string | null;
  references: SectionReference[];
}

export interface SectionReference {
  section_ref_id: string;
  reference_type: 'section' | 'definition-section' | 'definition-term';
  explicit_page_mentions: number[];
  definition_term: string | null;
  reference_quotes: string[];
}

export interface PageRange {
  start: number;
  end: number;
}

export interface Table {
  tableId: string;
  title: string | null;
  sectionId: string;
  headers: string[];
  rows: string[][];
  pageNumber: number;
  pdfPage?: number;
  printedPageRange?: { start: number; end: number };
}

export interface Formula {
  formulaId: string;
  title: string | null;
  expression: string;
  formulaText?: string;       // raw JSON field name
  description: string;
  context?: string;           // raw JSON field name
  sectionId: string;
  variables: FormulaVariable[];
  pageNumber: number;
  pdfPage?: number;
  printedPage?: number;
}

export interface FormulaVariable {
  name: string;
  variable?: string;          // raw JSON field name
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
  category: string;
}

export interface ProcessingStatus {
  documentId: string;
  status: string;
  progress: number;
  currentStep: string;
  estimatedTimeRemaining: number;
  message: string;
}

export interface UploadResponse {
  documentId: string;
  status: string;
  storageUrl: string;
  message: string;
}

export interface ErrorResponse {
  error: string;
  message: string;
  details?: string;
}

export type BusinessUnit = 'All' | 'Retail' | 'Group' | 'Health';

export interface UploadDocumentData {
  file: File;
  title?: string;
  contractName?: string;
  description?: string;
  lineOfBusiness?: string;
  businessUnit?: string;
  l400Codes?: string[];
  customCodes?: string[];
  fundNames?: string[];
  policyReplacementDate?: string;
}

export interface FilterState {
  lineOfBusiness: string;
  statuses: string[];
  l400Codes: string[];
  customCodes: string[];
  fundNames: string[];
  dateFrom: string;
  dateTo: string;
}
