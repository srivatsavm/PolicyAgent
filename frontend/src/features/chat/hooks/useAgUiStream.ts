import { useReducer, useCallback, useRef } from 'react';
import type {
  AgUiState,
  AgUiAction,
  AgUiEvent,
  ChatMessage,
} from '../types';

const initialState: AgUiState = {
  runId: null,
  status: 'idle',
  steps: [],
  activities: [],
  messages: [],
  currentMessage: '',
  error: null,
};

function agUiReducer(state: AgUiState, action: AgUiAction): AgUiState {
  switch (action.type) {
    case 'RUN_START':
      return { ...initialState, messages: state.messages, status: 'running' };

    case 'ADD_USER_MESSAGE':
      return { ...state, messages: [...state.messages, action.message] };

    case 'RESET':
      return initialState;

    case 'AG_UI_EVENT': {
      const event = action.event;
      switch (event.type) {
        case 'RunStarted':
          return {
            ...state,
            runId: String(event['runId'] ?? ''),
            status: 'running',
            steps: [],
            activities: [],
            currentMessage: '',
            error: null,
          };

        case 'StepStarted':
          return {
            ...state,
            steps: [
              ...state.steps,
              {
                stepName: String(event['stepName'] ?? ''),
                status: 'started',
                startedAt: Date.now(),
              },
            ],
          };

        case 'StepFinished': {
          const stepName = String(event['stepName'] ?? '');
          return {
            ...state,
            steps: state.steps.map((s) =>
              s.stepName === stepName
                ? { ...s, status: 'finished' as const, finishedAt: Date.now() }
                : s
            ),
          };
        }

        case 'ActivitySnapshot': {
          const messageId = String(event['messageId'] ?? '');
          const activityType = String(event['activityType'] ?? '');
          const content = (event['content'] as Record<string, unknown>) ?? {};
          return {
            ...state,
            activities: [
              ...state.activities.filter((a) => a.messageId !== messageId),
              { messageId, activityType, content },
            ],
          };
        }

        case 'TextMessageStart':
          return { ...state, currentMessage: '' };

        case 'TextMessageContent':
          return {
            ...state,
            currentMessage:
              state.currentMessage + (String(event['delta'] ?? '')),
          };

        case 'TextMessageEnd':
          return {
            ...state,
            messages: [
              ...state.messages,
              {
                id: String(event['messageId'] ?? `msg-${Date.now()}`),
                role: 'assistant',
                content: state.currentMessage,
                timestamp: Date.now(),
              },
            ],
            currentMessage: '',
          };

        case 'RunFinished':
          return { ...state, status: 'completed' };

        case 'RunError':
          return {
            ...state,
            status: 'error',
            error: String(event['message'] ?? 'Unknown error'),
          };

        default:
          return state;
      }
    }

    default:
      return state;
  }
}

/**
 * Custom hook that consumes SSE stream from the chat backend
 * and dispatches AG-UI events to state.
 */
export function useAgUiStream() {
  const [state, dispatch] = useReducer(agUiReducer, initialState);
  const abortRef = useRef<AbortController | null>(null);

  const sendMessage = useCallback(
    async (docId: string, message: string, history: ChatMessage[]) => {
      // Cancel any in-progress request
      abortRef.current?.abort();
      const controller = new AbortController();
      abortRef.current = controller;

      // Add user message to state
      dispatch({
        type: 'ADD_USER_MESSAGE',
        message: {
          id: `user-${Date.now()}`,
          role: 'user',
          content: message,
          timestamp: Date.now(),
        },
      });

      dispatch({ type: 'RUN_START' });

      try {
        const response = await fetch(`/api/chat/${encodeURIComponent(docId)}`, {
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify({
            message,
            history: history.map((m) => ({ role: m.role, content: m.content })),
          }),
          signal: controller.signal,
        });

        if (!response.ok) {
          const errorText = await response.text();
          dispatch({
            type: 'AG_UI_EVENT',
            event: { type: 'RunError', message: `HTTP ${response.status}: ${errorText}` },
          });
          return;
        }

        const reader = response.body?.getReader();
        if (!reader) {
          dispatch({
            type: 'AG_UI_EVENT',
            event: { type: 'RunError', message: 'No response stream' },
          });
          return;
        }

        const decoder = new TextDecoder();
        let buffer = '';

        while (true) {
          const { done, value } = await reader.read();
          if (done) break;

          buffer += decoder.decode(value, { stream: true });
          const lines = buffer.split('\n');
          buffer = lines.pop() || '';

          for (const line of lines) {
            const trimmed = line.trim();
            if (trimmed.startsWith('data: ')) {
              try {
                const event: AgUiEvent = JSON.parse(trimmed.slice(6));
                dispatch({ type: 'AG_UI_EVENT', event });
              } catch {
                // Skip malformed events
              }
            }
          }
        }

        // Process remaining buffer
        if (buffer.trim().startsWith('data: ')) {
          try {
            const event: AgUiEvent = JSON.parse(buffer.trim().slice(6));
            dispatch({ type: 'AG_UI_EVENT', event });
          } catch {
            // ignore
          }
        }
      } catch (err: unknown) {
        if (err instanceof DOMException && err.name === 'AbortError') return;
        const message = err instanceof Error ? err.message : 'Unknown error';
        dispatch({
          type: 'AG_UI_EVENT',
          event: { type: 'RunError', message },
        });
      }
    },
    []
  );

  const reset = useCallback(() => {
    abortRef.current?.abort();
    dispatch({ type: 'RESET' });
  }, []);

  return { state, sendMessage, reset };
}
