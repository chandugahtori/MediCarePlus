import { useCallback, useEffect, useState } from 'react';
import api from '../../api/client';
import { Icon } from '../../components/Icons';
import { PageHeader, StatusPill, SkeletonTable, EmptyState, ErrorState, ConfirmDialog } from '../../components/ui';
import { useToast } from '../../components/Toast';
import { timeAgo } from '../../utils/date';

const ROLE_COLORS = { Admin: 'var(--purple)', Doctor: 'var(--blue-700)', FrontDesk: 'var(--teal-700)', Patient: 'var(--text-2)' };

export default function UserManagement() {
  const [rows, setRows] = useState([]);
  const [loading, setLoading] = useState(true);
  const [err, setErr] = useState(false);
  const [reload, setReload] = useState(0);
  const [confirm, setConfirm] = useState(null);
  const [busy, setBusy] = useState(false);
  const toast = useToast();

  const load = useCallback(() => {
    setLoading(true);
    setErr(false);
    api.get('/api/users')
      .then((r) => {
        const d = r.data || {};
        setRows(d.items || d.users || d.data || (Array.isArray(d) ? d : []));
      })
      .catch(() => setErr(true))
      .finally(() => setLoading(false));
  }, []);

  useEffect(() => { load(); }, [load, reload]);

  const isActive = (u) => (u.isActive === false || String(u.status || '').toLowerCase() === 'inactive' ? false : true);

  const toggle = async () => {
    const u = confirm;
    setBusy(true);
    const active = isActive(u);
    try {
      await api.put(`/api/users/${u.id}/status`, { isActive: !active });
      toast.success('User updated', `${u.name || u.email} is now ${!active ? 'active' : 'inactive'}.`);
      setRows((rs) => rs.map((x) => (x.id === u.id ? { ...x, isActive: !active, status: !active ? 'active' : 'inactive' } : x)));
    } catch (e) {
      toast.error('Could not update user', e.response?.data?.message || 'The backend rejected the change or is unreachable.');
    } finally {
      setBusy(false);
      setConfirm(null);
    }
  };

  return (
    <div className="page">
      <PageHeader title="User Management" sub="Activate or deactivate staff and patient accounts." />

      <div className="card">
        {loading ? <SkeletonTable rows={6} /> : err ? (
          <div style={{ padding: '0 0 8px' }}><ErrorState message="Could not load users." onRetry={() => setReload((n) => n + 1)} /></div>
        ) : rows.length === 0 ? (
          <EmptyState title="No users found" icon={Icon.Users}>GET /api/users returned no users.</EmptyState>
        ) : (
          <div className="table-wrap">
            <table className="tbl">
              <thead><tr><th>User</th><th>Role</th><th>Status</th><th>Last login</th><th>Actions</th></tr></thead>
              <tbody>
                {rows.map((u, i) => {
                  const active = isActive(u);
                  return (
                    <tr key={u.id ?? i}>
                      <td>
                        <div style={{ fontWeight: 600 }}>{u.name || u.fullName || '—'}</div>
                        <div className="muted">{u.email || '—'}</div>
                      </td>
                      <td><span className="badge-role" style={{ background: 'var(--bg)', color: ROLE_COLORS[u.role] || 'var(--text-2)' }}>{u.role || '—'}</span></td>
                      <td><StatusPill status={active ? 'active' : 'inactive'} /></td>
                      <td className="muted">{timeAgo(u.lastLoginAt || u.lastLogin) || '—'}</td>
                      <td>
                        <button className={`btn btn-sm ${active ? 'btn-danger' : 'btn-primary'}`} onClick={() => setConfirm(u)}>
                          {active ? 'Deactivate' : 'Activate'}
                        </button>
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>
        )}
      </div>

      <ConfirmDialog
        open={!!confirm}
        title={`${confirm && isActive(confirm) ? 'Deactivate' : 'Activate'} user?`}
        message={`${confirm?.name || confirm?.email} will ${confirm && isActive(confirm) ? 'lose access immediately' : 'regain access to the system'}.`}
        confirmLabel={confirm && isActive(confirm) ? 'Deactivate' : 'Activate'}
        danger={!!(confirm && isActive(confirm))}
        busy={busy}
        onCancel={() => setConfirm(null)}
        onConfirm={toggle}
      />
    </div>
  );
}
