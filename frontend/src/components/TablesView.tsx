import { Table } from 'lucide-react';
import type { Table as TableType } from '../types';
import './TablesView.css';

interface TablesViewProps {
  tables: TableType[];
}

export default function TablesView({ tables }: TablesViewProps) {
  return (
    <div className="tables-view">
      <div className="tables-header">
        <h2>Tables</h2>
        <p>{tables.length} tables in this document</p>
      </div>

      <div className="tables-list">
        {tables.map(table => (
          <div key={table.tableId} className="table-card">
            <div className="table-card-header">
              <div className="table-icon">
                <Table size={20} />
              </div>
              <div>
                <h3>{table.title}</h3>
                <p>Page {table.pageNumber}</p>
              </div>
            </div>

            <div className="table-container">
              <table>
                <thead>
                  <tr>
                    {table.headers.map((header, index) => (
                      <th key={index}>{header}</th>
                    ))}
                  </tr>
                </thead>
                <tbody>
                  {table.rows.map((row, rowIndex) => (
                    <tr key={rowIndex}>
                      {row.map((cell, cellIndex) => (
                        <td key={cellIndex}>{cell}</td>
                      ))}
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </div>
        ))}
      </div>
    </div>
  );
}
