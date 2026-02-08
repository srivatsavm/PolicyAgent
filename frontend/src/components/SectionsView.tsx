import { useState } from 'react';
import { Link } from 'react-router-dom';
import { Edit, FileText, Eye, X, ChevronRight } from 'lucide-react';
import type { Section, Table, DefinitionTerm } from '../types';
import './SectionsView.css';

interface SectionsViewProps {
  sections: Section[];
  documentId: string;
  tables?: Table[];
  definitions?: DefinitionTerm[];
}

export default function SectionsView({ sections, documentId, tables = [], definitions = [] }: SectionsViewProps) {
  const [selectedSection, setSelectedSection] = useState<Section | null>(null);
  const [searchQuery, setSearchQuery] = useState('');
  const [levelFilter, setLevelFilter] = useState<number | null>(null);

  const filteredSections = sections.filter(section => {
    const matchesSearch = section.title.toLowerCase().includes(searchQuery.toLowerCase()) ||
      section.keywords.some(k => k.toLowerCase().includes(searchQuery.toLowerCase()));
    const matchesLevel = levelFilter === null || section.level === levelFilter;
    return matchesSearch && matchesLevel;
  });

  const getSectionTables = (sectionId: string) => {
    return tables.filter(t => t.sectionId === sectionId);
  };

  const getRelatedDefinitions = (section: Section) => {
    // Find definitions that might relate to this section's keywords
    return definitions.filter(def => 
      section.keywords.some(kw => 
        def.term.toLowerCase().includes(kw.toLowerCase()) ||
        kw.toLowerCase().includes(def.term.toLowerCase())
      )
    );
  };

  const getChildSections = (parentId: string) => {
    return sections.filter(s => s.parentSectionId === parentId);
  };

  const levels = [...new Set(sections.map(s => s.level))].sort();

  return (
    <div className="sections-view">
      <div className="sections-header">
        <h2>Sections</h2>
        <p>{sections.length} sections in this document</p>
      </div>

      <div className="sections-filters">
        <input
          type="text"
          placeholder="Search sections..."
          value={searchQuery}
          onChange={(e) => setSearchQuery(e.target.value)}
          className="search-input"
        />
        <select 
          value={levelFilter ?? ''} 
          onChange={(e) => setLevelFilter(e.target.value ? Number(e.target.value) : null)}
          className="level-select"
        >
          <option value="">All Levels</option>
          {levels.map(level => (
            <option key={level} value={level}>Level {level}</option>
          ))}
        </select>
      </div>

      <div className="sections-grid">
        {filteredSections.map(section => (
          <div key={section.sectionId} className="section-card">
            <div className="section-card-header">
              <div className="section-icon">
                <FileText size={20} />
              </div>
              <span className={`level-badge level-${section.level}`}>
                Level {section.level}
              </span>
            </div>

            <h3 className="section-title">{section.title}</h3>
            <p className="section-path">{section.sectionPath}</p>

            {section.keywords.length > 0 && (
              <div className="keywords">
                {section.keywords.slice(0, 3).map((keyword, index) => (
                  <span key={index} className="keyword-tag">{keyword}</span>
                ))}
                {section.keywords.length > 3 && (
                  <span className="keyword-tag more">+{section.keywords.length - 3}</span>
                )}
              </div>
            )}

            {/* Section Text Preview */}
            {section.sectionText && (
              <div className="section-text-preview">
                <p>{section.sectionText.substring(0, 150)}{section.sectionText.length > 150 ? '...' : ''}</p>
              </div>
            )}

            <div className="section-meta">
              <span>Pages: {section.pageRange.start}-{section.pageRange.end}</span>
              {section.childSectionIds.length > 0 && (
                <span>Subsections: {section.childSectionIds.length}</span>
              )}
            </div>

            <div className="section-actions">
              <button
                className="view-btn"
                onClick={() => setSelectedSection(section)}
              >
                <Eye size={16} />
                <span>View</span>
              </button>
              <Link
                to={`/documents/${documentId}/sections/${section.sectionId}/edit`}
                className="edit-btn"
              >
                <Edit size={16} />
                <span>Edit</span>
              </Link>
            </div>
          </div>
        ))}
      </div>

      {/* Section Detail Modal */}
      {selectedSection && (
        <div className="section-detail-overlay" onClick={() => setSelectedSection(null)}>
          <div className="section-detail-modal" onClick={e => e.stopPropagation()}>
            <div className="modal-header">
              <h2>{selectedSection.title}</h2>
              <button className="close-btn" onClick={() => setSelectedSection(null)}>
                <X size={24} />
              </button>
            </div>
            
            <div className="modal-body">
              {/* Basic Info */}
              <div className="detail-section">
                <h3>Basic Information</h3>
                <div className="detail-grid">
                  <div className="detail-item">
                    <label>Section ID</label>
                    <code>{selectedSection.sectionId}</code>
                  </div>
                  <div className="detail-item">
                    <label>Level</label>
                    <span className={`level-badge level-${selectedSection.level}`}>
                      Level {selectedSection.level}
                    </span>
                  </div>
                  <div className="detail-item">
                    <label>Page Range</label>
                    <span>Pages {selectedSection.pageRange.start} - {selectedSection.pageRange.end}</span>
                  </div>
                  <div className="detail-item">
                    <label>PDF Pages</label>
                    <span>{selectedSection.pdfPages.join(', ')}</span>
                  </div>
                </div>
                <div className="detail-item full-width">
                  <label>Section Path</label>
                  <span className="section-path-full">{selectedSection.sectionPath}</span>
                </div>
              </div>

              {/* Keywords */}
              {selectedSection.keywords.length > 0 && (
                <div className="detail-section">
                  <h3>Keywords</h3>
                  <div className="tags-container">
                    {selectedSection.keywords.map((kw, i) => (
                      <span key={i} className="tag keyword-tag">{kw}</span>
                    ))}
                  </div>
                </div>
              )}

              {/* Canonical Terms */}
              {selectedSection.canonicalTerms.length > 0 && (
                <div className="detail-section">
                  <h3>Canonical Terms</h3>
                  <div className="tags-container">
                    {selectedSection.canonicalTerms.map((term, i) => (
                      <span key={i} className="tag canonical-tag">{term}</span>
                    ))}
                  </div>
                </div>
              )}

              {/* Guide Hints */}
              {selectedSection.guideHints.length > 0 && (
                <div className="detail-section">
                  <h3>Guide Hints</h3>
                  <ul className="hints-list">
                    {selectedSection.guideHints.map((hint, i) => (
                      <li key={i}>{hint}</li>
                    ))}
                  </ul>
                </div>
              )}

              {/* Related Tables */}
              {getSectionTables(selectedSection.sectionId).length > 0 && (
                <div className="detail-section">
                  <h3>Tables in this Section</h3>
                  <div className="related-items">
                    {getSectionTables(selectedSection.sectionId).map(table => (
                      <div key={table.tableId} className="related-item table-item">
                        <span className="item-icon">📊</span>
                        <div className="item-info">
                          <strong>{table.title || 'Untitled Table'}</strong>
                          <span>Page {table.pageNumber} • {table.headers.length} columns</span>
                        </div>
                      </div>
                    ))}
                  </div>
                </div>
              )}

              {/* Related Definitions */}
              {getRelatedDefinitions(selectedSection).length > 0 && (
                <div className="detail-section">
                  <h3>Related Definitions</h3>
                  <div className="related-items">
                    {getRelatedDefinitions(selectedSection).map((def, i) => (
                      <div key={i} className="related-item definition-item">
                        <span className="item-icon">📖</span>
                        <div className="item-info">
                          <strong>{def.term}</strong>
                          <span className="definition-preview">{def.definition.substring(0, 100)}...</span>
                        </div>
                      </div>
                    ))}
                  </div>
                </div>
              )}

              {/* Child Sections */}
              {getChildSections(selectedSection.sectionId).length > 0 && (
                <div className="detail-section">
                  <h3>Child Sections</h3>
                  <div className="child-sections">
                    {getChildSections(selectedSection.sectionId).map(child => (
                      <button
                        key={child.sectionId}
                        className="child-section-btn"
                        onClick={() => setSelectedSection(child)}
                      >
                        <ChevronRight size={16} />
                        <span>{child.title}</span>
                      </button>
                    ))}
                  </div>
                </div>
              )}

              {/* Parent Section */}
              {selectedSection.parentSectionId && (
                <div className="detail-section">
                  <h3>Parent Section</h3>
                  {(() => {
                    const parent = sections.find(s => s.sectionId === selectedSection.parentSectionId);
                    return parent ? (
                      <button
                        className="parent-section-btn"
                        onClick={() => setSelectedSection(parent)}
                      >
                        ← {parent.title}
                      </button>
                    ) : null;
                  })()}
                </div>
              )}

              {/* Content Preview */}
              {selectedSection.content && (
                <div className="detail-section">
                  <h3>Content</h3>
                  <div className="content-preview">
                    {selectedSection.content}
                  </div>
                </div>
              )}

              {/* Section Text (full text) */}
              {selectedSection.sectionText && (
                <div className="detail-section">
                  <h3>Section Text</h3>
                  <div className="section-text-full">
                    {selectedSection.sectionText.split('\n\n').map((paragraph, i) => (
                      <p key={i} className="section-paragraph">
                        {paragraph.split('\n').map((line, j) => (
                          <span key={j}>
                            {line}
                            {j < paragraph.split('\n').length - 1 && <br />}
                          </span>
                        ))}
                      </p>
                    ))}
                  </div>
                </div>
              )}
            </div>

            <div className="modal-footer">
              <Link
                to={`/documents/${documentId}/sections/${selectedSection.sectionId}/edit`}
                className="btn btn-primary"
              >
                <Edit size={16} />
                Edit Section
              </Link>
            </div>
          </div>
        </div>
      )}
    </div>
  );
}
