import { Outlet, NavLink, useLocation } from 'react-router-dom';
import { LayoutDashboard, Upload, FileText, Settings, Layers } from 'lucide-react';
import './Layout.css';

export default function Layout() {
  const location = useLocation();
  const isViewerOrEditor =
    (location.pathname.includes('/documents/') && location.pathname !== '/documents') ||
    location.pathname.includes('/grounding/');

  return (
    <div className="layout">
      {!isViewerOrEditor && (
        <aside className="sidebar">
          <div className="sidebar-header">
            <div className="logo-icon">
              <Layers size={20} />
            </div>
            <div>
              <h1 className="app-title">PolicyAgent</h1>
              <p className="app-subtitle">Document Management</p>
            </div>
          </div>
          <nav className="nav">
            <NavLink to="/dashboard" className={({ isActive }) => `nav-link ${isActive ? 'active' : ''}`}>
              <LayoutDashboard size={18} />
              <span>Dashboard</span>
            </NavLink>
            <NavLink to="/upload" className={({ isActive }) => `nav-link ${isActive ? 'active' : ''}`}>
              <Upload size={18} />
              <span>Upload</span>
            </NavLink>
            <NavLink to="/documents" className={({ isActive }) => `nav-link ${isActive ? 'active' : ''}`}>
              <FileText size={18} />
              <span>Documents</span>
            </NavLink>
          </nav>
          <div className="sidebar-footer">
            <button className="settings-btn">
              <Settings size={18} />
              <span>Settings</span>
            </button>
            <div className="user-pill">
              <div className="user-avatar">SJ</div>
              <div className="user-info">
                <span className="user-name">Admin</span>
              </div>
            </div>
          </div>
        </aside>
      )}
      <main className={`main-content ${isViewerOrEditor ? 'full-width' : ''}`}>
        <Outlet />
      </main>
    </div>
  );
}
