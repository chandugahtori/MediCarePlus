import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import api from '../../api/client';
import { Icon } from '../../components/Icons';
import { PageHeader, StatusPill, SkeletonTable, EmptyState, ErrorState, SkeletonCard } from '../../components/ui';
import { useAuth } from '../../auth/AuthContext';
import { isToday, fmtDate, fmtDateTime } from '../../utils/date';

function nameOf(p) { return p?.fullName || `${p?.firstName ?? ''} ${p?.lastName ?? ''}`.trim() || p?.name || '—'; }

function AppointmentCard({ a }) {
  const dt = new Date(a.appointmentDate || a.date || a.scheduledAt || a.start);
  const time = isNaN(dt) ? (a.time || '—') : dt.toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' });
  const day = isNaN(dt) ? (a.date || '—') : dt.toLocaleDateString([], { day: 'numeric', month: 'short' });
  const patient = a.patient?.name || a.patientName || nameOf(a.patient) || 'Patient';
  return (
    <div className="appt-card">
      <div className="appt-time">
        <div className="t">{time}</div>
        <div className="d">{day}</div>
      </div>
      <div style={{ flex: 1 }}>
        <div className="spread">
          <div style={{ fontWeight: 600 }}>{patient}</div>
          <StatusPill status={a.status || 'scheduled'} />
        </div>
        <div className="muted" style={{ marginTop: 3 }}>
          {a.reason || a.type || a.specialty || 'Consultation'}
          {a.patient?.mrn || a.mrn ? ` · MRN ${a.patient?.mrn || a.mrn}` : ''}
        </div>
      </div>
    </div>
  );
}

export default function DoctorDashboard() {
  const { user } = useAuth();
  const [appts, setAppts] = useState(null);
  const [apptsErr, setApptsErr] = useState(false);
  const [patients, setPatients] = useState(null);
  const [patientsErr, setPatientsErr] = useState(false);
  const [reload, setReload] = useState(0);

  useEffect(() => {
    let alive = true;
    api.get('/api/appointments')
      .then((r) => {
        if (!alive) return;
        const d = r.data || {};
        setAppts(d.items || d.appointments || d.data || (Array.isArray(d) ? d : []));
      })
      .catch(() => alive && setApptsErr(true));
    api.get('/api/patients')
      .then((r) => {
        if (!alive) return;
        const d = r.data || {};
        setPatients(d.items || d.patients || d.data || (Array.isArray(d) ? d : []));
      })
      .catch(() => alive && setPatientsErr(true));
    return () => { alive = false; };
  }, [reload]);

  const apptList = Array.isArray(appts) ? appts : [];
  const todays = apptList.filter((a) => isToday(a.appointmentDate || a.date || a.scheduledAt));
  const upcoming = apptList.filter((a) => !isToday(a.appointmentDate || a.date || a.scheduledAt)).slice(0, 5);
  const patientList = Array.isArray(patients) ? patients : [];

  return (
    <div className="page">
      <PageHeader
        title={`Good day, Dr. ${String(user?.name || '').replace(/^Dr\.?\s*/i, '')}`}
        sub="Your clinic day at a glance."
      />

      <div className="kpi-grid">
        <div className="card kpi"><div className="kpi-icon teal"><Icon.Calendar /></div><div><div className="kpi-value">{todays.length}</div><div className="kpi-label">Appointments today</div></div></div>
        <div className="card kpi"><div className="kpi-icon blue"><Icon.Users /></div><div><div className="kpi-value">{patientList.length}</div><div className="kpi-label">My patients</div></div></div>
        <div className="card kpi"><div className="kpi-icon green"><Icon.Check /></div><div><div className="kpi-value">{apptList.filter((a) => (a.status || '').toLowerCase() === 'completed').length}</div><div className="kpi-label">Completed visits</div></div></div>
        <div className="card kpi"><div className="kpi-icon amber"><Icon.Clock /></div><div><div className="kpi-value">{upcoming.length}</div><div className="kpi-label">Upcoming this week</div></div></div>
      </div>

      <div className="grid-2">
        <div className="card card-pad">
          <div className="card-title">Today's Appointments</div>
          {appts === null && !apptsErr ? (
            <div>{[0, 1, 2].map((i) => <div key={i} className="skeleton" style={{ height: 72, marginBottom: 10, borderRadius: 12 }} />)}</div>
          ) : apptsErr ? (
            <ErrorState message="Appointments could not be loaded." onRetry={() => { setApptsErr(false); setPatientsErr(false); setReload((n) => n + 1); }} />
          ) : todays.length ? (
            todays.map((a, i) => <AppointmentCard key={a.id ?? i} a={a} />)
          ) : (
            <EmptyState title="No appointments today" icon={Icon.Calendar}>Your schedule is clear. Enjoy the breather.</EmptyState>
          )}
        </div>

        <div className="card card-pad">
          <div className="card-title">My Patients</div>
          {patients === null && !patientsErr ? (
            <div>{[0, 1, 2, 3].map((i) => <div key={i} className="skeleton sk-line" style={{ height: 40 }} />)}</div>
          ) : patientsErr ? (
            <EmptyState title="Patient list unavailable" icon={Icon.Users}>Could not reach /api/patients.</EmptyState>
          ) : patientList.length ? (
            <div className="table-wrap">
              <table className="tbl">
                <thead><tr><th>Patient</th><th>MRN</th><th>Last visit</th></tr></thead>
                <tbody>
                  {patientList.slice(0, 7).map((p, i) => (
                    <tr key={p.id ?? i}>
                      <td style={{ fontWeight: 600 }}>{nameOf(p)}</td>
                      <td className="mono">{p.mrn || p.mrnNumber || '—'}</td>
                      <td className="muted">{fmtDate(p.lastVisitAt || p.updatedAt || p.createdAt)}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          ) : (
            <EmptyState title="No patients yet" icon={Icon.Users}>Patients appear here as they're assigned to you.</EmptyState>
          )}
        </div>
      </div>

      {upcoming.length ? (
        <div className="card card-pad section-gap">
          <div className="card-title">Coming Up</div>
          {upcoming.map((a, i) => <AppointmentCard key={a.id ?? i} a={a} />)}
        </div>
      ) : null}
    </div>
  );
}
