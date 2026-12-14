import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import api from '../../api/client';
import { Icon } from '../../components/Icons';
import { PageHeader, SkeletonCard, EmptyState, StatusPill } from '../../components/ui';
import { timeAgo } from '../../utils/date';

export default function AdminDashboard() {
  const [stats, setStats] = useState(null);
  const [pending, setPending] = useState([]);
  const [users, setUsers] = useState([]);

  useEffect(() => {
    let alive = true;
    api.get('/api/dashboard/frontdesk')
      .then((r) => alive && setStats(r.data || {}))
      .catch(() => alive && setStats({}));
    api.get('/api/preauth?status=Submitted')
      .then((r) => {
        if (!alive) return;
        const d = r.data || {};
        const list = d.items || d.preAuths || (Array.isArray(d) ? d : []);
        const norm = list.filter((p) => ['submitted', 'pending', 'under review'].includes(String(p.status || '').toLowerCase()));
        setPending(norm.slice(0, 6));
      })
      .catch(() => alive && setPending([]));
    api.get('/api/users')
      .then((r) => {
        if (!alive) return;
        const d = r.data || {};
        setUsers(d.items || d.users || (Array.isArray(d) ? d : []));
      })
      .catch(() => alive && setUsers([]));
    return () => { alive = false; };
  }, []);

  const totalUsers = users.length;
  const activeUsers = users.filter((u) => (u.status || (u.isActive ? 'active' : 'inactive')).toLowerCase() === 'active').length;

  const kpis = [
    { icon: Icon.Users, cls: 'teal', label: 'Total Patients', value: stats?.totalPatients ?? stats?.totalPatientsCount ?? 0 },
    { icon: Icon.Building, cls: 'blue', label: 'System Users', value: totalUsers || (stats?.totalUsers ?? 0) },
    { icon: Icon.Check, cls: 'green', label: 'Active Users', value: activeUsers },
    { icon: Icon.Shield, cls: 'amber', label: 'Pre-Auths Awaiting Decision', value: pending.length },
  ];

  return (
    <div className="page">
      <PageHeader
        title="Admin Dashboard"
        sub="Global statistics, user administration and pre-authorization decisions."
        actions={<Link to="/admin/users" className="btn btn-secondary"><Icon.Users /> Manage users</Link>}
      />

      {stats === null ? (
        <div className="kpi-grid">{[0, 1, 2, 3].map((i) => <SkeletonCard key={i} />)}</div>
      ) : (
        <div className="kpi-grid">
          {kpis.map((k) => (
            <div className="card kpi" key={k.label}>
              <div className={`kpi-icon ${k.cls}`}><k.icon /></div>
              <div>
                <div className="kpi-value">{Number(k.value).toLocaleString()}</div>
                <div className="kpi-label">{k.label}</div>
              </div>
            </div>
          ))}
        </div>
      )}

      <div className="grid-2">
        <div className="card card-pad">
          <div className="card-title">
            Pre-Auths Awaiting Decision
            <Link to="/admin/preauth" className="btn btn-secondary btn-sm">Review all <Icon.ArrowRight /></Link>
          </div>
          {pending.length ? (
            <div className="detail-rows">
              {pending.map((pa, i) => (
                <div key={pa.id ?? i} style={{ padding: '10px 0', borderBottom: '1px dashed var(--border)' }}>
                  <div className="spread">
                    <div style={{ fontWeight: 600 }}>{pa.patientName || pa.patient?.name || 'Patient'}</div>
                    <StatusPill status={pa.status} />
                  </div>
                  <div className="muted" style={{ marginTop: 3 }}>{pa.procedure || pa.procedureName} · ₹{Number(pa.estimatedCost || 0).toLocaleString('en-IN')}</div>
                </div>
              ))}
            </div>
          ) : (
            <EmptyState title="Nothing awaiting decision" icon={Icon.Check}>All submitted pre-authorizations have been processed.</EmptyState>
          )}
        </div>

        <div className="card card-pad">
          <div className="card-title">Recently Active Users</div>
          {users.length ? (
            <div className="detail-rows">
              {users.slice(0, 6).map((u, i) => (
                <div key={u.id ?? i} style={{ padding: '10px 0', borderBottom: '1px dashed var(--border)' }}>
                  <div className="spread">
                    <div style={{ fontWeight: 600 }}>{u.name || u.fullName || u.email}</div>
                    <StatusPill status={u.isActive === false ? 'inactive' : (u.status || 'active')} />
                  </div>
                  <div className="muted" style={{ marginTop: 3 }}>
                    <span className="badge-role" style={{ background: 'var(--blue-50)', color: 'var(--blue-700)' }}>{u.role || '—'}</span>
                    {' '}· {timeAgo(u.lastLoginAt || u.updatedAt || u.createdAt) || 'recent'}
                  </div>
                </div>
              ))}
            </div>
          ) : (
            <EmptyState title="No users loaded" icon={Icon.Users}>GET /api/users did not return users.</EmptyState>
          )}
        </div>
      </div>
    </div>
  );
}
