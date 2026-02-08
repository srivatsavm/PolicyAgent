// ─── AG-UI Event Types ──────────────────────────────────────────

export interface AgUiEvent {
  type: AgUiEventType;
  [key: string]: unknown;
}

export type AgUiEventType =
  | 'RunStarted'
  | 'RunFinished'
  | 'RunError'
  | 'StepStarted'
  | 'StepFinished'
  | 'ActivitySnapshot'
  | 'TextMessageStart'
  | 'TextMessageContent'
  | 'TextMessageEnd';

export interface RunStartedEvent extends AgUiEvent {
  type: 'RunStarted';
  threadId: string;
  runId: string;
}

export interface RunFinishedEvent extends AgUiEvent {
  type: 'RunFinished';
  threadId: string;
  runId: string;
}

export interface RunErrorEvent extends AgUiEvent {
  type: 'RunError';
  message: string;
  code?: string;
}

export interface StepStartedEvent extends AgUiEvent {
  type: 'StepStarted';
  stepName: string;
}

export interface StepFinishedEvent extends AgUiEvent {
  type: 'StepFinished';
  stepName: string;
}

export interface ActivitySnapshotEvent extends AgUiEvent {
  type: 'ActivitySnapshot';
  messageId: string;
  activityType: string;
  content: Record<string, unknown>;
}

export interface TextMessageStartEvent extends AgUiEvent {
  type: 'TextMessageStart';
  messageId: string;
  role: string;
}

export interface TextMessageContentEvent extends AgUiEvent {
  type: 'TextMessageContent';
  messageId: string;
  delta: string;
}

export interface TextMessageEndEvent extends AgUiEvent {
  type: 'TextMessageEnd';
  messageId: string;
}

// ─── Chat State Types ───────────────────────────────────────────

export interface ChatMessage {
  id: string;
  role: 'user' | 'assistant';
  content: string;
  timestamp: number;
}

export interface StepState {
  stepName: string;
  status: 'started' | 'finished';
  startedAt: number;
  finishedAt?: number;
}

export interface ActivityState {
  messageId: string;
  activityType: string;
  content: Record<string, unknown>;
}

export interface AgUiState {
  runId: string | null;
  status: 'idle' | 'running' | 'completed' | 'error';
  steps: StepState[];
  activities: ActivityState[];
  messages: ChatMessage[];
  currentMessage: string;
  error: string | null;
}

export type AgUiAction =
  | { type: 'RUN_START' }
  | { type: 'AG_UI_EVENT'; event: AgUiEvent }
  | { type: 'ADD_USER_MESSAGE'; message: ChatMessage }
  | { type: 'RESET' };

// ─── Step Name Formatting ───────────────────────────────────────

export const STEP_LABELS: Record<string, string> = {
  span_extraction: 'Extracting Key Terms',
  query_rewrite: 'Rewriting Query',
  query_decompose: 'Decomposing Query',
  retrieval: 'Retrieving Documents',
  context_assembly: 'Assembling Context',
  synthesis: 'Generating Answer',
  validation: 'Validating Evidence',
};

export const STEP_ICONS: Record<string, string> = {
  span_extraction: '🔍',
  query_rewrite: '✏️',
  query_decompose: '🧩',
  retrieval: '📄',
  context_assembly: '🏗️',
  synthesis: '💬',
  validation: '✅',
};

export function formatStepName(stepName: string): string {
  // Handle iteration suffixes like "retrieval_iteration_2"
  const base = stepName.replace(/_iteration_\d+$/, '');
  const iterMatch = stepName.match(/_iteration_(\d+)$/);
  const label = STEP_LABELS[base] || stepName.replace(/_/g, ' ').replace(/\b\w/g, c => c.toUpperCase());
  return iterMatch ? `${label} (Iteration ${iterMatch[1]})` : label;
}

export function getStepIcon(stepName: string): string {
  const base = stepName.replace(/_iteration_\d+$/, '');
  return STEP_ICONS[base] || '⚙️';
}
