import { createContext, useContext, useMemo } from 'react';

const AuthContext = createContext(null);

export function parseJwt(token) {
  try {
    const base64 = token.split('.')[1].replace(/-/g, '+').replace(/_/g, '/');
    return JSON.parse(atob(base64));
  } catch {
    return null;
  }
}

export function getStoredUser() {
  try {
    const raw = localStorage.getItem('mcp_user');
    return raw ? JSON.parse(raw) : null;
  } catch {
    return null;
  }
}

export function normalizeLoginResponse(data) {
  const token = data.token || data.accessToken || data.jwt;
  let user = data.user || data;
  if (typeof user === 'string') user = { name: user };
  let role = user.role || user.roles?.[0] || '';
  role = String(role).toLowerCase().replace(/[\s_-]/g, '');
  const alias = { frontdesk: 'FrontDesk', reception: 'FrontDesk', receptionist: 'FrontDesk', doctor: 'Doctor', physician: 'Doctor', patient: 'Patient', admin: 'Admin', administrator: 'Admin' };
  role = alias[role] || (role ? role[0].toUpperCase() + role.slice(1) : '');
  const jwt = token ? parseJwt(token) : null;
  if (!role && jwt) {
    const jr = String(jwt.role || jwt.roles?.[0] || '').toLowerCase();
    role = alias[jr.replace(/[\s_-]/g, '')] || '';
  }
  const name = user.name || user.fullName || (jwt && (jwt.name || jwt.unique_name || jwt.sub)) || user.email || 'User';
  return {
    token: token || null,
    user: {
      name,
      role,
      email: user.email || (jwt && (jwt.email || jwt.sub)) || '',
      id: user.id || (jwt && (jwt.sub || jwt.nameid)) || null,
    },
  };
}

export function homeForRole(role) {
  switch (role) {
    case 'Admin': return '/admin';
    case 'Doctor': return '/doctor';
    case 'Patient': return '/portal';
    default: return '/frontdesk';
  }
}

export function AuthProvider({ children, value }) {
  const ctx = useMemo(() => value, [value]);
  return <AuthContext.Provider value={ctx}>{children}</AuthContext.Provider>;
}

export function useAuth() {
  return useContext(AuthContext);
}
