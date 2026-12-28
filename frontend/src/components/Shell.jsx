import { useState } from 'react';
import { NavLink, useNavigate } from 'react-router-dom';
import { Icon } from './Icons';

const NAV = [
  { to: '/frontdesk', label: 'Dashboard', icon: Icon.Home, roles: ['FrontDesk'] },
  { to: '/frontdesk/register', label: 'Registration', icon: Icon.UserPlus, roles: ['FrontDesk'] },
  { to: '/frontdesk/patients', label: 'Patients', icon: Icon.Users, roles: ['FrontDesk'] },
  { to: '/frontdesk/preauth', label: 'Pre-Authorization', icon: Icon.Shield, roles: ['FrontDesk'] },
  { to: '/frontdesk/my-hr', label: 'My HR', icon: Icon.Clock, roles: ['FrontDesk'] },
  { to: '/doctor', label: 'Dashboard', icon: Icon.Stethoscope, roles: ['Doctor'] },
  { to: '/doctor/my-hr', label: 'My HR', icon: Icon.Clock, roles: ['Doctor'] },
  { to: '/doctor', label: 'My Schedule', icon: Icon.Calendar, roles: ['Doctor'], exact: false, hide: true },
  { to: '/portal', label: 'My Health', icon: Icon.Heart, roles: ['Patient'] },
  { to: '/admin', label: 'Dashboard', icon: Icon.Chart, roles: ['Admin'] },
  { to: '/admin/users', label: 'User Management', icon: Icon.Users, roles: ['Admin'] },
  { to: '/admin/preauth', label: 'Pre-Auth Approvals', icon: Icon.Shield, roles: ['Admin'] },
  { to: '/admin/hrm', label: 'HRM', icon: Icon.Building, roles: ['Admin'] },
];

const SECTIONS = {
  FrontDesk: 'Front Desk',
  Doctor: 'Clinical',
  Patient: 'Patient Portal',
  Admin: 'Administration',
};

export function Sidebar({ user }) {
  const role = user?.role;
  const items = NAV.filter((n) => n.roles.includes(role) && !n.hide);
  const section = SECTIONS[role] || 'Workspace';
  return (
    <aside className="sidebar">
      <div className="sidebar-brand">
        <div className="logo"><Icon.Heart width="19" height="19" style={{ color: '#fff' }} /></div>
        <div>
          <div className="name">MediCarePlus</div>
          <div className="tag">Hospital Suite</div>
        </div>
      </div>
      <div className="nav-section">{section}</div>
      <nav className="nav">
        {items.map((n) => (
          <NavLink key={n.to + n.label} to={n.to} end={n.to === '/frontdesk' || n.to === '/doctor' || n.to === '/portal' || n.to === '/admin'}
            className={({ isActive }) => `nav-item${isActive ? ' active' : ''}`}>
            <n.icon />
            {n.label}
          </NavLink>
        ))}
      </nav>
      <div className="sidebar-footer">
        <div style={{ display: 'flex', alignItems: 'center', gap: 7, color: '#5eead4' }}>
          <Icon.Shield width="13" height="13" /> HIPAA-compliant workflow
        </div>
      </div>
    </aside>
  );
}

export function Topbar({ user, onLogout }) {
  const navigate = useNavigate();
  const [menuOpen, setMenuOpen] = useState(false);
  const initials = (user?.name || 'U').split(' ').map((w) => w[0]).slice(0, 2).join('').toUpperCase();
  return (
    <header className="topbar">
      <div className="topbar-left">
        <div className="topbar-search">
          <Icon.Search />
          <input
            placeholder="Search patients, MRNs…"
            onKeyDown={(e) => e.key === 'Enter' && user?.role === 'FrontDesk' && navigate(`/frontdesk/patients?search=${encodeURIComponent(e.target.value)}`)}
            style={{ border: 'none', outline: 'none', flex: 1, background: 'transparent', fontFamily: 'inherit', fontSize: 13.5 }}
          />
        </div>
      </div>
      <div className="topbar-user">
        <button className="icon-btn" aria-label="Notifications"><Icon.Bell /></button>
        <div className="user-meta">
          <div className="user-name">{user?.name}</div>
          <div className="user-role">{user?.role}</div>
        </div>
        <div className="avatar">{initials}</div>
        <button className="btn btn-secondary btn-sm" onClick={onLogout}>
          <Icon.Logout /> Logout
        </button>
      </div>
    </header>
  );
}
