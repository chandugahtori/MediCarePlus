import { useState } from 'react';
import { useNavigate, useLocation } from 'react-router-dom';
import api from '../api/client';
import { normalizeLoginResponse, homeForRole } from '../auth/AuthContext';
import { Field } from '../components/ui';
import { Icon } from '../components/Icons';
import { useToast } from '../components/Toast';

export default function Login({ onLogin }) {
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [errors, setErrors] = useState({});
  const [busy, setBusy] = useState(false);
  const navigate = useNavigate();
  const location = useLocation();
  const toast = useToast();

  const validate = () => {
    const e = {};
    if (!/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(email)) e.email = 'Enter a valid email address';
    if (password.length < 6) e.password = 'Password must be at least 6 characters';
    setErrors(e);
    return Object.keys(e).length === 0;
  };

  const submit = async (ev) => {
    ev.preventDefault();
    if (!validate()) return;
    setBusy(true);
    try {
      const res = await api.post('/api/auth/login', { email, password });
      const { token, user } = normalizeLoginResponse(res.data || {});
      if (!token) throw new Error('No token in response');
      localStorage.setItem('mcp_token', token);
      localStorage.setItem('mcp_user', JSON.stringify(user));
      onLogin(user);
      toast.success('Welcome back', `Signed in as ${user.role}`);
      const from = location.state?.from;
      navigate(from || homeForRole(user.role), { replace: true });
    } catch (err) {
      const msg = err.response?.data?.message || err.response?.data?.title || (err.response ? 'Invalid email or password' : 'Cannot reach the server. Is the backend running on port 5073?');
      toast.error('Sign-in failed', msg);
    } finally {
      setBusy(false);
    }
  };

  return (
    <div className="login-wrap">
      <div className="login-hero">
        <div className="hero-content">
          <div className="hero-brand">
            <div className="hero-logo"><Icon.Heart width="24" height="24" style={{ color: '#fff' }} /></div>
            <div>
              <div className="name">MediCarePlus</div>
              <div className="tag">Hospital Management Suite</div>
            </div>
          </div>
          <h1 className="hero-title">Care that moves at the speed of your front desk.</h1>
          <p className="hero-sub">
            One workspace for patient registration, demographics, insurance
            pre-authorization and clinical coordination.
          </p>
          <ul className="hero-points">
            <li><span className="tick"><Icon.Check /></span> AI-assisted patient registration from ID documents</li>
            <li><span className="tick"><Icon.Check /></span> Insurance pre-authorization with full status tracking</li>
            <li><span className="tick"><Icon.Check /></span> Role-aware dashboards for desk, clinical and admin teams</li>
            <li><span className="tick"><Icon.Check /></span> Secure JWT-based access, HIPAA-minded workflows</li>
          </ul>
        </div>
      </div>
      <div className="login-form-side">
        <form className="login-box" onSubmit={submit} noValidate>
          <h2 className="login-title">Sign in</h2>
          <p className="login-sub">Use your MediCarePlus account</p>
          <div style={{ display: 'flex', flexDirection: 'column', gap: 15 }}>
            <Field label="Email" required error={errors.email}>
              <input type="email" value={email} onChange={(e) => setEmail(e.target.value)} placeholder="you@medicareplus.com" autoComplete="email" />
            </Field>
            <Field label="Password" required error={errors.password}>
              <input type="password" value={password} onChange={(e) => setPassword(e.target.value)} placeholder="••••••••" autoComplete="current-password" />
            </Field>
            <button type="submit" className="btn btn-primary btn-block" disabled={busy} style={{ padding: '11px', fontSize: 14.5 }}>
              {busy ? <span className="spinner" /> : null}
              {busy ? 'Signing in…' : 'Sign in'}
            </button>
          </div>
        </form>
      </div>
    </div>
  );
}
