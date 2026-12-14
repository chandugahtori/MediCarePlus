import { useEffect, useState } from 'react';
import api from '../../api/client';
import { Icon } from '../../components/Icons';
import { PageHeader, StatusPill, EmptyState, ErrorState, Skeleton } from '../../components/ui';
import { useAuth } from '../../auth/AuthContext';
import { fmtDate, fmtDateTime, timeAgo } from '../../utils/date';

export default function PatientDashboard() {
  const { user } = useAuth();
  const [appts, setAppts] = useState(null);
  const [apptsErr, setApptsErr] = useState(false);
  const [preauths, setPreauths] = useState(null);
  const [preErr, setPreErr] = useState(false);
  const [reload, setReload] = useState(0);

  useEffect(() => {
    let alive = true;
    api.get('/api/appointments/mine')
      .then((r) => { if (alive) { const d = r.data || {}; setAppts(d.items || d.appointments || (Array.isArray(d) ? d : [])); } })
      .catch(() => alive && setApptsErr(true));
    api.get('/api/preauth/mine')
      .then((r) => { if (alive) { const d = r.data || {}; setPreauths(d.items || d.preAuths || (Array.isArray(d) ? d : [])); } })
      .catch(() => alive && setPreErr(true));
    return () => { alive = false; };
  }, [reload]);

  const firstName = String(user?.name || 'there').split(' ')[0];

  return (
    <div className="page">
      <PageHeader title={`Hello, ${firstName}`} sub="Your appointments and insurance pre-authorization status." />

      <div className="grid-2-eq">
        <div className="card card-pad">
          <div className="card-title">My Appointments <Icon.Calendar style={{ color: 'var(--text-3)' }} /></div>
          {appts === null && !apptsErr ? (
            <div>{[0, 1, 2].map((i) => <div key={i} className="skeleton" style={{ height: 68, marginBottom: 10, borderRadius: 12 }} />)}</div>
          ) : apptsErr ? (
            <ErrorState message="Your appointments could not be loaded." onRetry={() => { setApptsErr(false); setPreErr(false); setReload((n) => n + 1); }} />
          ) : (appts || []).length ? (
            (appts || []).map((a, i) => (
              <div className="appt-card" key={a.id ?? i}>
                <div className="appt-time">
                  <div className="t">{fmtDateTime(a.appointmentDate || a.date).split(',').pop()}</div>
                  <div className="d">{fmtDate(a.appointmentDate || a.date).slice(0, 6)}</div>
                </div>
                <div style={{ flex: 1 }}>
                  <div className="spread">
                    <div style={{ fontWeight: 600 }}>{a.doctorName || a.doctor?.name || 'Consultation'}</div>
                    <StatusPill status={a.status || 'scheduled'} />
                  </div>
                  <div className="muted" style={{ marginTop: 3 }}>{a.reason || a.type || 'General visit'} · {a.location || 'Main campus'}</div>
                </div>
              </div>
            ))
          ) : (
            <EmptyState title="No appointments scheduled" icon={Icon.Calendar}>When you book a visit it will show up here.</EmptyState>
          )}
        </div>

        <div className="card card-pad">
          <div className="card-title">My Pre-Authorizations <Icon.Shield style={{ color: 'var(--text-3)' }} /></div>
          {preauths === null && !preErr ? (
            <Skeleton lines={4} />
          ) : preErr ? (
            <EmptyState title="Pre-auth status unavailable" icon={Icon.Shield}>Could not reach /api/preauth/mine.</EmptyState>
          ) : (preauths || []).length ? (
            <div className="detail-rows">
              {(preauths || []).map((pa, i) => (
                <div key={pa.id ?? i} style={{ padding: '10px 0', borderBottom: '1px dashed var(--border)' }}>
                  <div className="spread">
                    <div style={{ fontWeight: 600 }}>{pa.procedure || pa.procedureName || 'Pre-authorization'}</div>
                    <StatusPill status={pa.status || 'pending'} />
                  </div>
                  <div className="muted" style={{ marginTop: 3 }}>
                    {pa.insuranceProvider || 'Insurance'} · updated {timeAgo(pa.updatedAt || pa.createdAt)}
                  </div>
                </div>
              ))}
            </div>
          ) : (
            <EmptyState title="No pre-authorizations" icon={Icon.Shield}>Insurance requests raised for you will appear here.</EmptyState>
          )}
        </div>
      </div>
    </div>
  );
}
