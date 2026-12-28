import { useEffect, useState } from 'react';
import api from '../../api/client';
import { Icon } from '../../components/Icons';
import { Field, PageHeader, StatusPill, SkeletonTable, EmptyState, ErrorState, Modal } from '../../components/ui';
import { useToast } from '../../components/Toast';
import { fmtDate, fmtDateTime } from '../../utils/date';
import PayslipModal, { inr } from './PayslipModal';

const TODAY_ISO = new Date().toISOString().slice(0, 10);
const LEAVE_TYPES = ['Casual', 'Sick', 'Earned', 'Unpaid', 'Emergency'];

function errMsg(er, fallback) {
  return er.response?.data?.error || er.response?.data?.message || er.response?.data?.title || fallback;
}

export default function MyHr() {
  const [profile, setProfile] = useState(null);
  const [attendance, setAttendance] = useState([]);
  const [leaves, setLeaves] = useState([]);
  const [payslips, setPayslips] = useState([]);
  const [viewSlip, setViewSlip] = useState(null);
  const [clockText, setClockText] = useState(() => new Date().toLocaleTimeString('en-GB', { hour12: false }));

  const [loading, setLoading] = useState(true);
  const [err, setErr] = useState(null);
  const [reload, setReload] = useState(0);
  const [clockBusy, setClockBusy] = useState(false);

  const [leaveModal, setLeaveModal] = useState(false);
  const [leaveForm, setLeaveForm] = useState({ leaveType: 'Casual', startDate: TODAY_ISO, endDate: TODAY_ISO, reason: '' });
  const [savingLeave, setSavingLeave] = useState(false);
  const toast = useToast();

  useEffect(() => {
    const id = setInterval(() => setClockText(new Date().toLocaleTimeString('en-GB', { hour12: false })), 1000);
    return () => clearInterval(id);
  }, []);

  useEffect(() => {
    let alive = true;
    Promise.all([
      api.get('/api/hrm/me'),
      api.get('/api/hrm/me/attendance'),
      api.get('/api/hrm/me/leaves'),
      api.get('/api/hrm/me/payslips').catch(() => ({ data: [] })),
    ])
      .then(([p, a, l, ps]) => {
        if (!alive) return;
        setProfile(p.data);
        setAttendance(a.data || []);
        setLeaves(l.data || []);
        setPayslips(ps.data || []);
        setErr(null);
      })
      .catch((er) => alive && setErr(errMsg(er, 'Could not load your HR profile.')))
      .finally(() => alive && setLoading(false));
    return () => { alive = false; };
  }, [reload]);

  const todayRecord = attendance.find((a) => String(a.date).slice(0, 10) === TODAY_ISO);
  const checkedIn = !!todayRecord?.checkIn;
  const checkedOut = !!todayRecord?.checkOut;

  const checkIn = async () => {
    setClockBusy(true);
    try {
      await api.post('/api/hrm/me/check-in', {});
      toast.success('Punched in', 'Your attendance for today has been marked.');
      setReload((n) => n + 1);
    } catch (er) {
      toast.error('Punch-in failed', errMsg(er, 'Could not punch in.'));
    } finally {
      setClockBusy(false);
    }
  };

  const checkOut = async () => {
    setClockBusy(true);
    try {
      await api.post('/api/hrm/me/check-out', {});
      toast.success('Punched out', 'Shift completed.');
      setReload((n) => n + 1);
    } catch (er) {
      toast.error('Punch-out failed', errMsg(er, 'Could not punch out.'));
    } finally {
      setClockBusy(false);
    }
  };

  const applyLeave = async () => {
    if (!leaveForm.reason.trim()) return toast.error('Reason required', 'Please enter a reason for your leave.');
    setSavingLeave(true);
    try {
      await api.post('/api/hrm/me/leaves', leaveForm);
      toast.success('Leave applied', 'Your request has been sent to HR Admin.');
      setLeaveModal(false);
      setLeaveForm({ leaveType: 'Casual', startDate: TODAY_ISO, endDate: TODAY_ISO, reason: '' });
      setReload((n) => n + 1);
    } catch (er) {
      toast.error('Apply failed', errMsg(er, 'Could not submit leave request.'));
    } finally {
      setSavingLeave(false);
    }
  };

  const cancelLeave = async (lv) => {
    try {
      await api.put(`/api/hrm/me/leaves/${lv.id}/cancel`);
      toast.success('Leave cancelled', 'Your pending leave request was cancelled.');
      setReload((n) => n + 1);
    } catch (er) {
      toast.error('Cancel failed', errMsg(er, 'Could not cancel leave.'));
    }
  };

  return (
    <div className="page">
      <PageHeader
        title="My HR, Attendance & Payslips"
        sub="Punch in/out, apply for leave, and view your approved payslips."
        actions={profile ? <button className="btn btn-primary" onClick={() => setLeaveModal(true)}><Icon.Plus /> Apply for Leave</button> : null}
      />

      {loading ? <SkeletonTable /> : err ? (
        <div className="card"><ErrorState message={err} onRetry={() => setReload((n) => n + 1)} /></div>
      ) : (
        <>
          <div className="grid-2" style={{ marginBottom: 18 }}>
            <div className="card card-pad">
              <div className="spread" style={{ marginBottom: 12 }}>
                <div>
                  <div style={{ fontSize: 17, fontWeight: 700 }}>{profile.fullName}</div>
                  <div className="muted">{profile.designation} · {profile.departmentName}</div>
                </div>
                <StatusPill status={profile.status} />
              </div>
              <div className="detail-rows">
                <div className="detail-row"><span className="k">Employee ID</span><span className="v mono">{profile.employeeCode}</span></div>
                <div className="detail-row"><span className="k">Shift</span><span className="v">{profile.shift} ({profile.employmentType})</span></div>
                <div className="detail-row"><span className="k">Monthly Gross</span><span className="v">{inr(profile.monthlyGross)}</span></div>
                <div className="detail-row"><span className="k">Joined</span><span className="v">{fmtDate(profile.joinDate)}</span></div>
              </div>
            </div>

            <div className="card card-pad" style={{ display: 'flex', flexDirection: 'column', alignItems: 'center', justifyContent: 'center', textAlign: 'center' }}>
              <div style={{ fontWeight: 700, marginBottom: 6 }}>My attendance today</div>
              <div style={{ fontSize: 30, fontWeight: 800, letterSpacing: 1, marginBottom: 4 }}>{clockText}</div>
              <div className="muted" style={{ marginBottom: 14 }}>
                {checkedIn
                  ? `In ${fmtDateTime(todayRecord.checkIn)}${checkedOut ? ` · Out ${fmtDateTime(todayRecord.checkOut)}` : ''}`
                  : 'You have not punched in today yet.'}
              </div>
              <div className="row">
                <button className="btn btn-primary" disabled={clockBusy || checkedIn} onClick={checkIn}>
                  <Icon.Clock /> {checkedIn ? 'Punched In' : 'Punch In'}
                </button>
                <button className="btn btn-secondary" disabled={clockBusy || !checkedIn || checkedOut} onClick={checkOut}>
                  {checkedOut ? 'Punched Out' : 'Punch Out'}
                </button>
              </div>
            </div>
          </div>

          <div className="card" style={{ marginBottom: 18 }}>
            <div className="card-pad" style={{ paddingBottom: 10 }}><div className="card-title" style={{ marginBottom: 0 }}>My Leave Requests</div></div>
            {leaves.length === 0 ? (
              <EmptyState title="No leave requests yet" icon={Icon.Calendar} />
            ) : (
              <div className="table-wrap">
                <table className="tbl">
                  <thead><tr><th>Type</th><th>Dates</th><th>Days</th><th>Reason</th><th>Status</th><th>Review Note</th><th /></tr></thead>
                  <tbody>
                    {leaves.map((l) => (
                      <tr key={l.id}>
                        <td style={{ fontWeight: 600 }}>{l.leaveType}</td>
                        <td className="muted">{fmtDate(l.startDate)} → {fmtDate(l.endDate)}</td>
                        <td>{l.totalDays}</td>
                        <td style={{ maxWidth: 240 }}>{l.reason}</td>
                        <td><StatusPill status={l.status} /></td>
                        <td className="muted">{l.reviewNotes || '—'}</td>
                        <td>
                          {l.status === 'Pending' ? <button className="btn btn-secondary btn-sm" onClick={() => cancelLeave(l)}>Cancel</button> : null}
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </div>

          {payslips.length > 0 ? (
            <div className="card" style={{ marginBottom: 18 }}>
              <div className="card-pad" style={{ paddingBottom: 10 }}><div className="card-title" style={{ marginBottom: 0 }}>My Approved Payslips</div></div>
              <div className="table-wrap">
                <table className="tbl">
                  <thead><tr><th>Month</th><th>Paid Days</th><th>Gross</th><th>Deductions</th><th>Net Pay</th><th>Status</th><th /></tr></thead>
                  <tbody>
                    {payslips.map((s) => (
                      <tr key={s.id}>
                        <td className="mono" style={{ fontWeight: 600 }}>{s.month}</td>
                        <td>{s.paidDays}/{s.workingDays}</td>
                        <td>{inr(s.grossEarnings)}</td>
                        <td>{inr(s.totalDeductions)}</td>
                        <td style={{ fontWeight: 700 }}>{inr(s.netPay)}</td>
                        <td><StatusPill status={s.runStatus} /></td>
                        <td><button className="btn btn-secondary btn-sm" onClick={() => setViewSlip(s)}>View Payslip</button></td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </div>
          ) : null}

          <div className="card">
            <div className="card-pad" style={{ paddingBottom: 10 }}><div className="card-title" style={{ marginBottom: 0 }}>Recent Attendance History</div></div>
            {attendance.length === 0 ? (
              <EmptyState title="No attendance records yet" icon={Icon.Clock} />
            ) : (
              <div className="table-wrap">
                <table className="tbl">
                  <thead><tr><th>Date</th><th>Check In</th><th>Check Out</th><th>Status</th><th>Notes</th></tr></thead>
                  <tbody>
                    {attendance.slice(0, 15).map((a) => (
                      <tr key={a.id}>
                        <td className="muted">{fmtDate(a.date)}</td>
                        <td>{a.checkIn ? fmtDateTime(a.checkIn) : '—'}</td>
                        <td>{a.checkOut ? fmtDateTime(a.checkOut) : '—'}</td>
                        <td><StatusPill status={a.status} /></td>
                        <td className="muted">{a.notes || '—'}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </div>
        </>
      )}

      {leaveModal ? (
        <Modal title="Apply for Leave" onClose={() => setLeaveModal(false)} footer={
          <>
            <button className="btn btn-secondary" onClick={() => setLeaveModal(false)} disabled={savingLeave}>Cancel</button>
            <button className="btn btn-primary" onClick={applyLeave} disabled={savingLeave}>{savingLeave ? 'Submitting…' : 'Submit Request'}</button>
          </>
        }>
          <div className="form-grid" style={{ gridTemplateColumns: '1fr' }}>
            <Field label="Leave Type" required>
              <select value={leaveForm.leaveType} onChange={(e) => setLeaveForm((f) => ({ ...f, leaveType: e.target.value }))}>
                {LEAVE_TYPES.map((t) => <option key={t} value={t}>{t}</option>)}
              </select>
            </Field>
            <div className="form-grid" style={{ gridTemplateColumns: '1fr 1fr' }}>
              <Field label="Start Date" required><input type="date" value={leaveForm.startDate} onChange={(e) => setLeaveForm((f) => ({ ...f, startDate: e.target.value }))} /></Field>
              <Field label="End Date" required><input type="date" value={leaveForm.endDate} onChange={(e) => setLeaveForm((f) => ({ ...f, endDate: e.target.value }))} /></Field>
            </div>
            <Field label="Reason" required>
              <textarea value={leaveForm.reason} onChange={(e) => setLeaveForm((f) => ({ ...f, reason: e.target.value }))} placeholder="Reason for leave…" />
            </Field>
          </div>
        </Modal>
      ) : null}

      <PayslipModal slip={viewSlip} onClose={() => setViewSlip(null)} />
    </div>
  );
}
