import { useState } from 'react';
import { BrowserRouter, Routes, Route, Navigate, Outlet } from 'react-router-dom';
import { AuthProvider, useAuth, getStoredUser, homeForRole } from './auth/AuthContext';
import { Sidebar, Topbar } from './components/Shell';
import { ToastProvider } from './components/Toast';
import ProtectedRoute from './components/ProtectedRoute';
import Login from './pages/Login';
import FrontDeskDashboard from './pages/frontdesk/FrontDeskDashboard';
import PatientRegistration from './pages/frontdesk/PatientRegistration';
import PatientDemographics from './pages/frontdesk/PatientDemographics';
import PreAuth from './pages/frontdesk/PreAuth';
import DoctorDashboard from './pages/doctor/DoctorDashboard';
import PatientDashboard from './pages/patient/PatientDashboard';
import AdminDashboard from './pages/admin/AdminDashboard';
import UserManagement from './pages/admin/UserManagement';
import HrmAdmin from './pages/hrm/HrmAdmin';
import MyHr from './pages/hrm/MyHr';

function Shell() {
  const { user, logout } = useAuth();
  return (
    <div className="app-shell">
      <Sidebar user={user} />
      <div className="main">
        <Topbar user={user} onLogout={logout} />
        <Outlet />
      </div>
    </div>
  );
}

function RootRedirect() {
  const user = getStoredUser();
  return <Navigate to={user ? homeForRole(user.role) : '/login'} replace />;
}

export default function App() {
  const [user, setUser] = useState(getStoredUser());

  const logout = () => {
    localStorage.removeItem('mcp_token');
    localStorage.removeItem('mcp_user');
    setUser(null);
  };

  return (
    <BrowserRouter>
      <ToastProvider>
        <AuthProvider value={{ user, login: setUser, logout }}>
          <Routes>
            <Route path="/login" element={user ? <Navigate to={homeForRole(user.role)} replace /> : <Login onLogin={setUser} />} />
            <Route path="/" element={<RootRedirect />} />

            <Route element={<ProtectedRoute roles={['FrontDesk']} />}>
              <Route element={<Shell />}>
                <Route path="/frontdesk" element={<FrontDeskDashboard />} />
                <Route path="/frontdesk/register" element={<PatientRegistration />} />
                <Route path="/frontdesk/patients" element={<PatientDemographics />} />
                <Route path="/frontdesk/preauth" element={<PreAuth role="FrontDesk" />} />
                <Route path="/frontdesk/my-hr" element={<MyHr />} />
              </Route>
            </Route>

            <Route element={<ProtectedRoute roles={['Doctor']} />}>
              <Route element={<Shell />}>
                <Route path="/doctor" element={<DoctorDashboard />} />
                <Route path="/doctor/my-hr" element={<MyHr />} />
              </Route>
            </Route>

            <Route element={<ProtectedRoute roles={['Patient']} />}>
              <Route element={<Shell />}>
                <Route path="/portal" element={<PatientDashboard />} />
              </Route>
            </Route>

            <Route element={<ProtectedRoute roles={['Admin']} />}>
              <Route element={<Shell />}>
                <Route path="/admin" element={<AdminDashboard />} />
                <Route path="/admin/users" element={<UserManagement />} />
                <Route path="/admin/preauth" element={<PreAuth role="Admin" />} />
                <Route path="/admin/hrm" element={<HrmAdmin />} />
              </Route>
            </Route>

            <Route path="*" element={<RootRedirect />} />
          </Routes>
        </AuthProvider>
      </ToastProvider>
    </BrowserRouter>
  );
}
