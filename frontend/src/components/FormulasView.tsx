import { Calculator } from 'lucide-react';
import type { Formula } from '../types';
import './FormulasView.css';

interface FormulasViewProps {
  formulas: Formula[];
}

export default function FormulasView({ formulas }: FormulasViewProps) {
  return (
    <div className="formulas-view">
      <div className="formulas-header">
        <h2>Formulas</h2>
        <p>{formulas.length} formulas in this document</p>
      </div>

      <div className="formulas-grid">
        {formulas.map(formula => (
          <div key={formula.formulaId} className="formula-card">
            <div className="formula-header">
              <div className="formula-icon">
                <Calculator size={20} />
              </div>
              <div>
                <h3>{formula.title}</h3>
                <p>Page {formula.pageNumber}</p>
              </div>
            </div>

            <div className="formula-expression">
              <code>{formula.expression}</code>
            </div>

            <p className="formula-description">{formula.description}</p>

            {formula.variables.length > 0 && (
              <div className="variables-section">
                <h4>Variables:</h4>
                <div className="variables-list">
                  {formula.variables.map((variable, index) => (
                    <div key={index} className="variable-item">
                      <span className="variable-name">{variable.name}</span>
                      <span className="variable-type">{variable.type}</span>
                      <p className="variable-description">{variable.description}</p>
                      {variable.defaultValue && (
                        <span className="variable-default">Default: {variable.defaultValue}</span>
                      )}
                    </div>
                  ))}
                </div>
              </div>
            )}
          </div>
        ))}
      </div>
    </div>
  );
}
