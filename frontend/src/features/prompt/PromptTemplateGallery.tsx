import React, { useState } from 'react';
import { useParams } from 'react-router-dom';
import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query';
import Editor from '@monaco-editor/react';
import { FileStack, Save, Eye, ToggleLeft, ToggleRight, Pencil, Hash, X } from 'lucide-react';
import { groundingExplorerApi } from '../../services/groundingExplorerApi';
import type { PromptModule, PromptTemplateConfig } from '../../types/groundingExplorer';
import './PromptTemplateGallery.css';

const DEFAULT_MODULES: PromptModule[] = [
  {
    id: 'core',
    name: 'Core Instructions',
    description: 'Base system prompt with product context and answer rules.',
    content: 'You are an expert insurance policy assistant for this Product Disclosure Statement (PDS).\n\nINSTRUCTIONS:\n1. Answer questions ONLY from the retrieved PDS context\n2. Cite page numbers in [p##] format for every factual claim\n3. If information is not found in context, say so explicitly\n4. Be precise, thorough, and helpful',
    tokenEstimate: 800,
    enabled: true,
    isBase: true,
  },
  {
    id: 'table_handling',
    name: 'Table Handling Module',
    description: 'Instructions for presenting table data in responses.',
    content: 'When tables are relevant to the question:\n- Present specific rows and columns from the table\n- Format as a markdown table when multiple rows are involved\n- Always cite the table source section and page',
    tokenEstimate: 300,
    enabled: true,
    isBase: false,
  },
  {
    id: 'formula_handling',
    name: 'Formula Handling Module',
    description: 'Instructions for presenting formulas and calculations.',
    content: 'When formulas appear in responses:\n- Show the full formula expression\n- Define each variable in the formula\n- Provide an example calculation if the user\'s question involves specific numbers',
    tokenEstimate: 250,
    enabled: true,
    isBase: false,
  },
  {
    id: 'definition_handling',
    name: 'Definition Handling Module',
    description: 'Instructions for quoting and referencing defined terms.',
    content: 'When defined terms are referenced:\n- Quote the exact definition from the PDS definitions section\n- Note any aliases or alternative names for the term\n- Cite the definitions page number',
    tokenEstimate: 200,
    enabled: true,
    isBase: false,
  },
  {
    id: 'comparison_mode',
    name: 'Comparison Mode Module',
    description: 'Instructions for comparing across sections or products.',
    content: 'When comparing across sections or products:\n- Create a structured comparison table\n- Highlight key differences and similarities\n- Note any exclusions or conditions that differ',
    tokenEstimate: 350,
    enabled: false,
    isBase: false,
  },
  {
    id: 'strict_citation',
    name: 'Strict Citation Mode',
    description: 'Every sentence must have a page citation.',
    content: 'STRICT CITATION MODE:\nEvery single sentence in your response must have a page citation in [p##] format.\nIf a statement cannot be directly cited, prefix it with "Based on context:" and cite the most relevant page.',
    tokenEstimate: 150,
    enabled: false,
    isBase: false,
  },
];

export default function PromptTemplateGallery() {
  const { documentId } = useParams<{ documentId: string }>();
  const queryClient = useQueryClient();

  const [editingModule, setEditingModule] = useState<PromptModule | null>(null);
  const [showPreview, setShowPreview] = useState(false);
  const [isDirty, setIsDirty] = useState(false);

  // Fetch templates or use defaults
  const { data: config } = useQuery({
    queryKey: ['promptTemplates', documentId],
    queryFn: async (): Promise<PromptTemplateConfig> => {
      try {
        return await groundingExplorerApi.getPromptTemplates(documentId!);
      } catch {
        return {
          docId: documentId!,
          modules: DEFAULT_MODULES,
          totalTokens: DEFAULT_MODULES.filter(m => m.enabled).reduce((sum, m) => sum + m.tokenEstimate, 0),
          assembledPrompt: DEFAULT_MODULES.filter(m => m.enabled).map(m => m.content).join('\n\n---\n\n'),
        };
      }
    },
    enabled: !!documentId,
  });

  const [modules, setModules] = useState<PromptModule[]>([]);

  React.useEffect(() => {
    if (config?.modules) {
      setModules(config.modules.map(m => ({ ...m })));
      setIsDirty(false);
    }
  }, [config]);

  const saveMutation = useMutation({
    mutationFn: () => {
      const totalTokens = modules.filter(m => m.enabled).reduce((sum, m) => sum + m.tokenEstimate, 0);
      const assembledPrompt = modules.filter(m => m.enabled).map(m => m.content).join('\n\n---\n\n');
      return groundingExplorerApi.updatePromptTemplates(documentId!, {
        docId: documentId!,
        modules,
        totalTokens,
        assembledPrompt,
      });
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['promptTemplates', documentId] });
      setIsDirty(false);
    },
  });

  const toggleModule = (moduleId: string) => {
    setModules(prev => prev.map(m =>
      m.id === moduleId && !m.isBase ? { ...m, enabled: !m.enabled } : m
    ));
    setIsDirty(true);
  };

  const handleSaveEdit = (updatedContent: string) => {
    if (!editingModule) return;
    setModules(prev => prev.map(m =>
      m.id === editingModule.id
        ? { ...m, content: updatedContent, tokenEstimate: Math.ceil(updatedContent.length / 4) }
        : m
    ));
    setEditingModule(null);
    setIsDirty(true);
  };

  const activeCount = modules.filter(m => m.enabled).length;
  const totalTokens = modules.filter(m => m.enabled).reduce((sum, m) => sum + m.tokenEstimate, 0);
  const assembledPrompt = modules.filter(m => m.enabled).map(m => m.content).join('\n\n---\n\n');

  return (
    <div className="ptg-container">
      <div className="ptg-header">
        <h2 className="ptg-title">
          <FileStack size={22} />
          Chat Prompt Templates
        </h2>
        <button
          className="btn btn-primary btn-sm"
          onClick={() => saveMutation.mutate()}
          disabled={!isDirty || saveMutation.isPending}
        >
          <Save size={14} />
          {saveMutation.isPending ? 'Saving...' : 'Save Configuration'}
        </button>
      </div>

      <p className="ptg-desc">
        The system prompt is composed of a base template + optional modules.
        Toggle modules on/off and preview the assembled prompt.
      </p>

      {/* Module Edit Modal */}
      {editingModule && (
        <div className="ptg-modal-overlay" onClick={() => setEditingModule(null)}>
          <div className="ptg-modal" onClick={e => e.stopPropagation()}>
            <div className="ptg-modal-header">
              <h3>Edit: {editingModule.name}</h3>
              <button className="btn btn-ghost btn-sm" onClick={() => setEditingModule(null)}>
                <X size={16} />
              </button>
            </div>
            <ModuleEditor
              module={editingModule}
              onSave={handleSaveEdit}
              onCancel={() => setEditingModule(null)}
            />
          </div>
        </div>
      )}

      {/* Modules List */}
      <div className="ptg-modules">
        {modules.map(mod => (
          <div key={mod.id} className={`ptg-module ${mod.enabled ? '' : 'ptg-module-disabled'}`}>
            <div className="ptg-module-header">
              <button
                className="ptg-toggle"
                onClick={() => toggleModule(mod.id)}
                disabled={mod.isBase}
                title={mod.isBase ? 'Base module is always included' : `Toggle ${mod.name}`}
              >
                {mod.enabled ? (
                  <ToggleRight size={22} className="ptg-toggle-on" />
                ) : (
                  <ToggleLeft size={22} className="ptg-toggle-off" />
                )}
              </button>
              <div className="ptg-module-info">
                <span className="ptg-module-name">
                  {mod.name}
                  {mod.isBase && <span className="ptg-base-tag">always included</span>}
                </span>
                <span className="ptg-module-desc">{mod.description}</span>
              </div>
              <div className="ptg-module-actions">
                <span className="ptg-module-tokens">
                  <Hash size={12} />
                  ~{mod.tokenEstimate} tokens
                </span>
                <button className="btn btn-secondary btn-sm" onClick={() => setEditingModule(mod)}>
                  <Pencil size={13} /> Edit
                </button>
              </div>
            </div>
            <div className="ptg-module-preview">
              {mod.content.slice(0, 120)}{mod.content.length > 120 ? '...' : ''}
            </div>
          </div>
        ))}
      </div>

      {/* Assembled Preview */}
      <div className="ptg-assembled">
        <div className="ptg-assembled-header">
          <h3 className="ptg-assembled-title">Assembled Preview</h3>
          <div className="ptg-assembled-meta">
            <span>Total tokens: ~{totalTokens.toLocaleString()}</span>
            <span>&middot;</span>
            <span>{activeCount} modules active</span>
          </div>
        </div>
        <button
          className={`btn btn-sm ${showPreview ? 'btn-primary' : 'btn-secondary'}`}
          onClick={() => setShowPreview(!showPreview)}
          style={{ marginBottom: 12 }}
        >
          <Eye size={14} />
          {showPreview ? 'Hide Preview' : 'Preview Full Prompt'}
        </button>
        {showPreview && (
          <div className="ptg-preview-content">
            <Editor
              height="400px"
              defaultLanguage="markdown"
              value={assembledPrompt}
              theme="vs"
              options={{
                readOnly: true,
                minimap: { enabled: false },
                wordWrap: 'on',
                fontSize: 13,
                lineNumbers: 'on',
                scrollBeyondLastLine: false,
                automaticLayout: true,
                padding: { top: 12, bottom: 12 },
              }}
            />
          </div>
        )}
      </div>
    </div>
  );
}

/** Inline editor component for a single module */
function ModuleEditor({ module, onSave, onCancel }: {
  module: PromptModule;
  onSave: (content: string) => void;
  onCancel: () => void;
}) {
  const [content, setContent] = useState(module.content);
  const tokenEstimate = Math.ceil(content.length / 4);

  return (
    <div className="ptg-editor">
      <Editor
        height="350px"
        defaultLanguage="markdown"
        value={content}
        onChange={v => setContent(v || '')}
        theme="vs"
        options={{
          wordWrap: 'on',
          fontSize: 13,
          lineNumbers: 'on',
          scrollBeyondLastLine: false,
          automaticLayout: true,
          minimap: { enabled: false },
          padding: { top: 12, bottom: 12 },
        }}
      />
      <div className="ptg-editor-footer">
        <span className="ptg-editor-tokens">~{tokenEstimate} tokens</span>
        <div className="ptg-editor-actions">
          <button className="btn btn-secondary btn-sm" onClick={onCancel}>Cancel</button>
          <button className="btn btn-primary btn-sm" onClick={() => onSave(content)}>
            <Save size={14} /> Save
          </button>
        </div>
      </div>
    </div>
  );
}
