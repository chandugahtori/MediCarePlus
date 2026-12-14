import { useState, useEffect } from 'react';
import { Link } from 'react-router-dom';
import { AreaChart, Area, XAxis, YAxis, CartesianGrid, Tooltip, ResponsiveContainer, PieChart, Pie, Cell, Legend } from 'recharts';
import api from '../../api/client';
import { Icon } from '../../components/Icons';
import { StatusPill, Skeleton, SkeletonTable, ErrorState, PageHeader, EmptyState } from '../../components/ui';
import { timeAgo, lastNDays, dayNames } from '../../utils/date';

function SkeletonCard() {
  return (
    <div className="card kpi">
      <div style={{ width: 48, height: 48, borderRadius: 12, background: 'var(--border)', flexShrink: 0 }} />
      <div style={{ flex: 1, display: 'flex', flexDirection: 'column', gap: 8 }}>
        <Skeleton style={{ height: 28, width: '55%', borderRadius: 6 }} />
        <Skeleton style={{ height: 14, width: '70%', borderRadius: 4 }} />
      </div>
    </div>
  );
}

const TEAL = '#0d9488';
const BLUE = '#1e40af';

function normalizeDash(d) {
  return {
    totalPatients: d.totalPatients ?? d.totalPatientsCount ?? 0,
    registrationsToday: d.registrationsToday ?? d.todayRegistrations ?? 0,
    registrationsThisWeek: d.registrationsThisWeek ?? d.weekRegistrations ?? 0,
    pendingPreAuths: d.pendingPreAuths ?? d.pendingPreAuthorizations ?? 0,
    trend: d.trend || d.registrationTrend || [],
    gender: d.gender || d.genderSplit || { male: 0, female: 0, other: 0 },
    recent: d.recentRegistrations || d.recent || [],
  };
}

export default function FrontDeskDashboard() {
  const [data, setData] = useState(null);
  const [err, setErr] = useState(null);
  const [reload, setReload] = useState(0);

  useEffect(() => {
    let alive = true;
    api.get('/api/dashboard/frontdesk')
      .then((r) => alive && setData(normalizeDash(r.data || {})))
      .catch(() => alive && setErr(true));
    return () => { alive = false; };
  }, [reload]);

  const loading = !data && !err;

  const trendData = (data?.trend || []).map((t) => ({
    day: dayNames[new Date(t.date || t.day).getDay()] || t.date || t.day,
    count: t.count ?? t.value ?? t.registrations ?? 0,
  }));
  const gender = data?.gender || {};
  const genderData = [
    { name: 'Male', value: Number(gender.male ?? 0) },
    { name: 'Female', value: Number(gender.female ?? 0) },
    { name: 'Other', value: Number(gender.other ?? gender.other ?? 0) },
  ].filter((g) => g.value > 0);
  const GEND_COLORS = [BLUE, TEAL, '#7c3aed'];

  const kpis = [
    { icon: Icon.Users, cls: 'teal', label: 'Total Patients', value: data?.totalPatients },
    { icon: Icon.UserPlus, cls: 'blue', label: 'Registrations Today', value: data?.registrationsToday },
    { icon: Icon.Calendar, cls: 'green', label: 'This Week', value: data?.registrationsThisWeek },
    { icon: Icon.Shield, cls: 'amber', label: 'Pending Pre-Auths', value: data?.pendingPreAuths },
  ];

  return (
    <div className="page">
      <PageHeader
        title="Front Desk Dashboard"
        sub="Registration activity, patient volumes and pre-authorization workload at a glance."
        actions={<Link to="/frontdesk/register" className="btn btn-primary"><Icon.Plus /> Register Patient</Link>}
      />

      {loading ? (
        <div className="kpi-grid">
          {Array.from({ length: 4 }).map((_, i) => <SkeletonCard key={i} />)}
        </div>
      ) : err ? (
        <div className="card"><ErrorState message="The front desk dashboard could not be loaded." onRetry={() => { setErr(null); setReload((n) => n + 1); }} /></div>
      ) : (
        <>
          <div className="kpi-grid">
            {kpis.map((k) => (
              <div className="card kpi" key={k.label}>
                <div className={`kpi-icon ${k.cls}`}><k.icon /></div>
                <div>
                  <div className="kpi-value">{(k.value ?? 0).toLocaleString()}</div>
                  <div className="kpi-label">{k.label}</div>
                </div>
              </div>
            ))}
          </div>

          <div className="grid-2">
            <div className="card card-pad">
              <div className="card-title">7-Day Registration Trend
                <span className="pill pill-teal no-dot">{trendData.reduce((a, b) => a + b.count, 0)} this week</span>
              </div>
              {trendData.length ? (
                <div className="chart-box">
                  <ResponsiveContainer>
                    <AreaChart data={trendData} margin={{ top: 6, right: 8, left: -18, bottom: 0 }}>
                      <defs>
                        <linearGradient id="gT" x1="0" y1="0" x2="0" y2="1">
                          <stop offset="0%" stopColor={TEAL} stopOpacity={0.28} />
                          <stop offset="100%" stopColor={TEAL} stopOpacity={0.02} />
                        </linearGradient>
                      </defs>
                      <CartesianGrid strokeDasharray="3 3" stroke="#e6ecf2" vertical={false} />
                      <XAxis dataKey="day" tick={{ fontSize: 12, fill: '#8b96ab' }} axisLine={false} tickLine={false} />
                      <YAxis tick={{ fontSize: 12, fill: '#8b96ab' }} axisLine={false} tickLine={false} allowDecimals={false} />
                      <Tooltip contentStyle={{ borderRadius: 10, border: '1px solid #e6ecf2', fontSize: 13 }} />
                      <Area type="monotone" dataKey="count" stroke={TEAL} strokeWidth={2.4} fill="url(#gT)" />
                    </AreaChart>
                  </ResponsiveContainer>
                </div>
              ) : (
                <EmptyState title="No registration activity yet" icon={Icon.Chart}>New patient registrations will chart here.</EmptyState>
              )}
            </div>

            <div className="card card-pad">
              <div className="card-title">Patient Gender Split</div>
              {genderData.length ? (
                <div className="chart-box">
                  <ResponsiveContainer>
                    <PieChart>
                      <Pie data={genderData} dataKey="value" nameKey="name" innerRadius={58} outerRadius={84} paddingAngle={3} strokeWidth={0}>
                        {genderData.map((_, i) => <Cell key={i} fill={GEND_COLORS[i % GEND_COLORS.length]} />)}
                      </Pie>
                      <Tooltip contentStyle={{ borderRadius: 10, border: '1px solid #e6ecf2', fontSize: 13 }} />
                      <Legend iconType="circle" formatter={(v) => <span style={{ fontSize: 13, color: '#55627a' }}>{v}</span>} />
                    </PieChart>
                  </ResponsiveContainer>
                </div>
              ) : (
                <EmptyState title="No demographics data yet" icon={Icon.Users}>Gender distribution appears once patients are registered.</EmptyState>
              )}
            </div>
          </div>

          <div className="card section-gap">
            <div className="card-pad" style={{ paddingBottom: 8 }}>
              <div className="card-title" style={{ marginBottom: 0 }}>Recent Registrations</div>
            </div>
            {loading ? <SkeletonTable /> : data.recent.length ? (
              <div className="table-wrap">
                <table className="tbl">
                  <thead>
                    <tr><th>Patient</th><th>MRN</th><th>Gender</th><th>Phone</th><th>Registered</th><th>Status</th></tr>
                  </thead>
                  <tbody>
                    {data.recent.slice(0, 8).map((p, i) => (
                      <tr key={p.id ?? i}>
                        <td style={{ fontWeight: 600 }}>{p.fullName || `${p.firstName ?? ''} ${p.lastName ?? ''}`.trim() || p.name || '—'}</td>
                        <td className="mono">{p.mrn || p.mrnNumber || '—'}</td>
                        <td>{p.gender || '—'}</td>
                        <td>{p.phone || p.phoneNumber || '—'}</td>
                        <td className="muted">{timeAgo(p.registeredAt || p.createdAt || p.created)}</td>
                        <td><StatusPill status={p.status || 'active'} /></td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            ) : (
              <EmptyState title="No recent registrations" icon={Icon.Inbox}
                action={<Link to="/frontdesk/register" className="btn btn-primary btn-sm">Register the first patient</Link>} />
            )}
          </div>
        </>
      )}
    </div>
  );
}
