import { useState } from 'react';
import { ChevronRight, ChevronDown, ExternalLink } from 'lucide-react';
import type { TocItem, Section, Table, DefinitionTerm } from '../types';
import './TOCView.css';

interface TOCViewProps {
  toc: TocItem[];
  sections?: Section[];
  tables?: Table[];
  definitions?: DefinitionTerm[];
  onSectionClick?: (sectionId: string) => void;
}

export default function TOCView({ toc, sections = [], tables = [], definitions: _definitions = [], onSectionClick }: TOCViewProps) {
  const [expandedItems, setExpandedItems] = useState<Set<string>>(new Set());
  const [selectedSection, setSelectedSection] = useState<Section | null>(null);

  const toggleExpand = (tocId: string, e: React.MouseEvent) => {
    e.stopPropagation();
    const newExpanded = new Set(expandedItems);
    if (newExpanded.has(tocId)) {
      newExpanded.delete(tocId);
    } else {
      newExpanded.add(tocId);
    }
    setExpandedItems(newExpanded);
  };

  const handleTocClick = (sectionId: string) => {
    const section = sections.find(s => s.sectionId === sectionId);
    if (section) {
      setSelectedSection(section);
      if (onSectionClick) {
        onSectionClick(sectionId);
      }
    }
  };

  const closeModal = () => {
    setSelectedSection(null);
  };

  const getSectionTables = (sectionId: string) => {
    return tables.filter(t => t.sectionId === sectionId);
  };

  const renderTocItem = (item: TocItem) => {
    const hasChildren = item.children && item.children.length > 0;
    const isExpanded = expandedItems.has(item.tocId);
    const section = sections.find(s => s.sectionId === item.sectionId);

    return (
      <div key={item.tocId} className="toc-item-container">
        <div 
          className={`toc-item level-${item.level} ${section ? 'clickable' : ''}`}
          onClick={() => section && handleTocClick(item.sectionId)}
        >
          {hasChildren && (
            <button className="expand-btn" onClick={(e) => toggleExpand(item.tocId, e)}>
              {isExpanded ? <ChevronDown size={18} /> : <ChevronRight size={18} />}
            </button>
          )}
          {!hasChildren && <div className="spacer" />}
          <div className="toc-content">
            <span className="toc-title">{item.title}</span>
            <span className="toc-page">Page {item.page}</span>
          </div>
          {section && <ExternalLink size={16} className="toc-link-icon" />}
        </div>
        {hasChildren && isExpanded && (
          <div className="toc-children">{item.children.map(renderTocItem)}</div>
        )}
      </div>
    );
  };

  return (
    <div className="toc-view">
      <h2>Table of Contents</h2>
      <p className="toc-hint">Click on any section to view its details</p>
      <div className="toc-tree">{toc.map(renderTocItem)}</div>

      {/* Section Detail Modal */}
      {selectedSection && (
        <div className="section-modal-overlay" onClick={closeModal}>
          <div className="section-modal" onClick={e => e.stopPropagation()}>
            <div className="section-modal-header">
              <h2>{selectedSection.title}</h2>
              <button className="close-btn" onClick={closeModal}>×</button>
            </div>
            <div className="section-modal-body">
              <div className="section-detail-row">
                <label>Section ID:</label>
                <code>{selectedSection.sectionId}</code>
              </div>
              <div className="section-detail-row">
                <label>Path:</label>
                <span>{selectedSection.sectionPath}</span>
              </div>
              <div className="section-detail-row">
                <label>Level:</label>
                <span className={`level-badge level-${selectedSection.level}`}>Level {selectedSection.level}</span>
              </div>
              <div className="section-detail-row">
                <label>Pages:</label>
                <span>PDF: {selectedSection.pdfPages.join(', ')} | Printed: {selectedSection.printedPages.join(', ')}</span>
              </div>
              
              {selectedSection.keywords.length > 0 && (
                <div className="section-detail-section">
                  <label>Keywords:</label>
                  <div className="tags-list">
                    {selectedSection.keywords.map((kw, i) => (
                      <span key={i} className="tag keyword-tag">{kw}</span>
                    ))}
                  </div>
                </div>
              )}

              {selectedSection.canonicalTerms.length > 0 && (
                <div className="section-detail-section">
                  <label>Canonical Terms:</label>
                  <div className="tags-list">
                    {selectedSection.canonicalTerms.map((term, i) => (
                      <span key={i} className="tag canonical-tag">{term}</span>
                    ))}
                  </div>
                </div>
              )}

              {selectedSection.guideHints.length > 0 && (
                <div className="section-detail-section">
                  <label>Guide Hints:</label>
                  <ul className="guide-hints-list">
                    {selectedSection.guideHints.map((hint, i) => (
                      <li key={i}>{hint}</li>
                    ))}
                  </ul>
                </div>
              )}

              {selectedSection.childSectionIds.length > 0 && (
                <div className="section-detail-section">
                  <label>Child Sections ({selectedSection.childSectionIds.length}):</label>
                  <div className="child-sections-list">
                    {selectedSection.childSectionIds.map((childId, i) => {
                      const child = sections.find(s => s.sectionId === childId);
                      return (
                        <button
                          key={i}
                          className="child-section-link"
                          onClick={() => child && setSelectedSection(child)}
                        >
                          {child?.title || childId}
                        </button>
                      );
                    })}
                  </div>
                </div>
              )}

              {/* Tables in this section */}
              {getSectionTables(selectedSection.sectionId).length > 0 && (
                <div className="section-detail-section">
                  <label>Tables in this Section:</label>
                  <div className="related-tables">
                    {getSectionTables(selectedSection.sectionId).map(table => (
                      <div key={table.tableId} className="related-table-card">
                        <strong>{table.title || table.tableId}</strong>
                        <span>Page {table.pageNumber}</span>
                      </div>
                    ))}
                  </div>
                </div>
              )}

              {selectedSection.content && (
                <div className="section-detail-section">
                  <label>Content:</label>
                  <div className="section-content-preview">
                    {selectedSection.content}
                  </div>
                </div>
              )}
            </div>
          </div>
        </div>
      )}
    </div>
  );
}
