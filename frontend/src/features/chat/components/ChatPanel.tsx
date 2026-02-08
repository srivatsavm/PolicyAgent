import React, { useState, useRef, useEffect } from 'react';
import { MessageCircle, X, Trash2, ChevronDown, ChevronUp } from 'lucide-react';
import { useAgUiStream } from '../hooks/useAgUiStream';
import { ChatMessage } from './ChatMessage';
import { ChatInput } from './ChatInput';
import { ThinkingPanel } from './ThinkingPanel';
import './chat.css';

export interface ChatPanelProps {
  documentId: string;
  documentTitle?: string;
  onClose: () => void;
}

export const ChatPanel: React.FC<ChatPanelProps> = ({
  documentId,
  documentTitle,
  onClose,
}) => {
  const { state, sendMessage, reset } = useAgUiStream();
  const [thinkingOpen, setThinkingOpen] = useState(true);
  const messagesEndRef = useRef<HTMLDivElement>(null);
  const containerRef = useRef<HTMLDivElement>(null);

  // Auto-scroll to bottom on new messages or streaming
  useEffect(() => {
    messagesEndRef.current?.scrollIntoView({ behavior: 'smooth' });
  }, [state.messages, state.currentMessage]);

  const handleSend = (message: string) => {
    if (state.status === 'running') return;
    sendMessage(documentId, message, state.messages);
  };

  const handleClear = () => {
    reset();
  };

  return (
    <div className="chat-panel" ref={containerRef}>
      {/* Header */}
      <div className="chat-header">
        <div className="chat-header-left">
          <MessageCircle size={16} />
          <span className="chat-header-title">
            Chat{documentTitle ? `: ${documentTitle}` : ''}
          </span>
        </div>
        <div className="chat-header-actions">
          <button
            className="chat-icon-btn"
            onClick={handleClear}
            title="Clear chat"
            disabled={state.status === 'running'}
          >
            <Trash2 size={14} />
          </button>
          <button className="chat-icon-btn" onClick={onClose} title="Close chat">
            <X size={14} />
          </button>
        </div>
      </div>

      {/* Thinking Panel (collapsible) */}
      {(state.steps.length > 0 || state.activities.length > 0) && (
        <div className="chat-thinking-container">
          <button
            className="chat-thinking-toggle"
            onClick={() => setThinkingOpen(!thinkingOpen)}
          >
            <span>🧠 Agent Thinking</span>
            {thinkingOpen ? <ChevronUp size={14} /> : <ChevronDown size={14} />}
          </button>
          {thinkingOpen && (
            <ThinkingPanel steps={state.steps} activities={state.activities} />
          )}
        </div>
      )}

      {/* Messages */}
      <div className="chat-messages">
        {state.messages.length === 0 && state.status === 'idle' && (
          <div className="chat-empty">
            <MessageCircle size={32} strokeWidth={1.5} />
            <p>Ask a question about this document</p>
            <div className="chat-suggestions">
              <button onClick={() => handleSend('What benefits does this policy cover?')}>
                What benefits does this policy cover?
              </button>
              <button onClick={() => handleSend('What are the key definitions?')}>
                What are the key definitions?
              </button>
              <button onClick={() => handleSend('What exclusions apply?')}>
                What exclusions apply?
              </button>
            </div>
          </div>
        )}

        {state.messages.map((msg) => (
          <ChatMessage key={msg.id} message={msg} />
        ))}

        {/* Streaming indicator */}
        {state.currentMessage && (
          <ChatMessage
            message={{
              id: 'streaming',
              role: 'assistant',
              content: state.currentMessage,
              timestamp: Date.now(),
            }}
            isStreaming
          />
        )}

        {/* Error display */}
        {state.status === 'error' && state.error && (
          <div className="chat-error">
            <span>⚠️ {state.error}</span>
          </div>
        )}

        <div ref={messagesEndRef} />
      </div>

      {/* Input */}
      <ChatInput
        onSend={handleSend}
        disabled={state.status === 'running'}
        placeholder={
          state.status === 'running'
            ? 'Agent is thinking...'
            : 'Ask about this document...'
        }
      />
    </div>
  );
};
