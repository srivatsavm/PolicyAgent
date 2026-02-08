import { useState } from 'react';
import { BookOpen, Search } from 'lucide-react';
import type { DefinitionTerm } from '../types';
import './DefinitionsView.css';

interface DefinitionsViewProps {
  definitions: DefinitionTerm[];
}

export default function DefinitionsView({ definitions }: DefinitionsViewProps) {
  const [searchQuery, setSearchQuery] = useState('');
  const [categoryFilter, setCategoryFilter] = useState('');

  const categories = [...new Set(definitions.map(d => d.category))];

  const filteredDefinitions = definitions.filter(def => {
    const matchesSearch =
      def.term.toLowerCase().includes(searchQuery.toLowerCase()) ||
      def.definition.toLowerCase().includes(searchQuery.toLowerCase()) ||
      def.aliases.some(alias => alias.toLowerCase().includes(searchQuery.toLowerCase()));
    const matchesCategory = !categoryFilter || def.category === categoryFilter;
    return matchesSearch && matchesCategory;
  });

  return (
    <div className="definitions-view">
      <div className="definitions-header">
        <div>
          <h2>Definitions</h2>
          <p>{definitions.length} terms defined in this document</p>
        </div>
      </div>

      <div className="definitions-filters">
        <div className="search-box">
          <Search size={20} />
          <input
            type="text"
            placeholder="Search definitions..."
            value={searchQuery}
            onChange={(e) => setSearchQuery(e.target.value)}
          />
        </div>
        <select value={categoryFilter} onChange={(e) => setCategoryFilter(e.target.value)}>
          <option value="">All Categories</option>
          {categories.map(category => (
            <option key={category} value={category}>{category}</option>
          ))}
        </select>
      </div>

      <div className="definitions-list">
        {filteredDefinitions.map((def, index) => (
          <div key={index} className="definition-card">
            <div className="definition-header">
              <div className="definition-icon">
                <BookOpen size={20} />
              </div>
              <div className="definition-title-section">
                <h3>{def.term}</h3>
                {def.aliases.length > 0 && (
                  <div className="aliases">
                    {def.aliases.map((alias, i) => (
                      <span key={i} className="alias-tag">{alias}</span>
                    ))}
                  </div>
                )}
              </div>
              <span className="category-badge">{def.category}</span>
            </div>
            <p className="definition-text">{def.definition}</p>
          </div>
        ))}
      </div>

      {definitions.length === 0 && (
        <div className="empty-message">
          <BookOpen size={48} className="empty-icon" />
          <h3>No Definitions Found</h3>
          <p>This document doesn't contain a definitions section.</p>
          <p className="empty-hint">Definitions are typically found in the "Key Terms" or "Definitions" section of policy documents.</p>
        </div>
      )}

      {definitions.length > 0 && filteredDefinitions.length === 0 && (
        <div className="empty-message">
          <p>No definitions found matching your search.</p>
        </div>
      )}
    </div>
  );
}
