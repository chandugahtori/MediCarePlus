import { Navigate, Outlet, useLocation } from 'react-router-dom';

export default function ProtectedRoute({ roles }) {
  const token = localStorage.getItem('mcp_token');
  let user = null;
  try {
    user = JSON.parse(localStorage.getItem('mcp_user') || 'null');
  } catch { /* ignore */ }

  const location = useLocation();
  if (!token || !user) {
    return <Navigate to="/login" replace state={{ from: location.pathname }} />;
  }
  if (roles && !roles.includes(user.role)) {
    return <Navigate to="/" replace />;
  }
  return <Outlet />;
}
