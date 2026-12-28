import { useCallback, useEffect, useRef, useState } from 'react';
import api from '../../api/client';
import { Icon } from '../../components/Icons';
import { Field, PageHeader, StatusPill, SkeletonTable, EmptyState, ErrorState, Modal } from '../../components/ui';
import { useToast } from '../../components/Toast';
import PayslipModal, { inr } from './PayslipModal';

const TODAY_ISO = new Date().toISOString().slice(0, 10);
const CURRENT_MONTH = TODAY_ISO.slice(0, 7);
const PREV_MONTH = (() => {
  const d = new Date();
  d.setMonth(d.getMonth() - 1);
  return d.toISOString().slice(0, 7);
})();

const CYCLE_ORDER = ['P', 'H', 'L', 'A'];
const DAY_LETTERS = ['S', 'M', 'T', 'W', 'T', 'F', 'S'];

function errMsg(er, fallback) {
  return er.response?.data?.error || er.response?.data?.message || er.response?.data?.title || fallback;
}

function monthOptions() {
  const opts = [];
  const d = new Date();
  for (let i = -2; i <= 1; i++) {
    const dt = new Date(d.getFullYear(), d.getMonth() + i, 1);
    const val = `${dt.getFullYear()}-${String(dt.getMonth() + 1).padStart(2, '0')}`;
    const label = dt.toLocaleDateString('en-US', { month: 'long', year: 'numeric' });
    opts.push({ val, label });
  }
  return opts.reverse();
}

export default function HrmAdmin() {
  const [tab, setTab] = useState('dashboard');
  const [reload, setReload] = useState(0);
  const [loading, setLoading] = useState(true);
  const [err, setErr] = useState(false);
  const toast = useToast();

  // Shared state
  const [dash, setDash] = useState(null);
  const [myAtt, setMyAtt] = useState([]);
  const [clockText, setClockText] = useState(() => new Date().toLocaleTimeString('en-GB', { hour12: false }));
  const [departments, setDepartments] = useState([]);

  // Attendance matrix state
  const [attMonth, setAttMonth] = useState(CURRENT_MONTH);
  const [attDept, setAttDept] = useState('');
  const [attSearch, setAttSearch] = useState('');
  const [matrix, setMatrix] = useState(null);
  const csvInputRef = useRef(null);

  // Leaves state
  const [leaves, setLeaves] = useState([]);
  const [rejectModal, setRejectModal] = useState(null);
  const [rejectReason, setRejectReason] = useState('');

  // Payroll state
  const [payMonth, setPayMonth] = useState(PREV_MONTH);
  const [payroll, setPayroll] = useState(null);
  const [viewSlip, setViewSlip] = useState(null);

  // Salary setup state
  const [salarySetup, setSalarySetup] = useState(null);
  const [newComp, setNewComp] = useState({ name: '', type: 'Earning', calculation: 'Fixed', value: '' });

  // Employees state
  const [employees, setEmployees] = useState([]);
  const [empModal, setEmpModal] = useState(null);
  const [aiTab, setAiTab] = useState('manual'); // manual | ai
  const [aiMode, setAiMode] = useState('image');
  const [aiFile, setAiFile] = useState(null);
  const [aiText, setAiText] = useState('');
  const [aiBusy, setAiBusy] = useState(false);
  const aiFileRef = useRef(null);

  const [saving, setSaving] = useState(false);
  const months = monthOptions();

  // Live clock for Dashboard My Attendance card
  useEffect(() => {
    const id = setInterval(() => setClockText(new Date().toLocaleTimeString('en-GB', { hour12: false })), 1000);
    return () => clearInterval(id);
  }, []);

  const loadData = useCallback(() => {
    setLoading(true);
    setErr(false);
    const attQs = new URLSearchParams({ month: attMonth });
    if (attDept) attQs.set('departmentId', attDept);
    if (attSearch.trim()) attQs.set('search', attSearch.trim());

    Promise.all([
      api.get('/api/hrm/dashboard'),
      api.get('/api/hrm/departments'),
      api.get(`/api/hrm/attendance/matrix?${attQs.toString()}`),
      api.get('/api/hrm/leaves'),
      api.get(`/api/hrm/payroll?month=${payMonth}`),
      api.get('/api/hrm/salary-setup'),
      api.get('/api/hrm/employees?pageSize=100'),
      api.get('/api/hrm/me/attendance').catch(() => ({ data: [] })),
    ])
      .then(([d, depts, mat, lvs, pay, sal, emps, ma]) => {
        setDash(d.data);
        setDepartments(depts.data || []);
        setMatrix(mat.data);
        setLeaves(lvs.data || []);
        setPayroll(pay.data);
        setSalarySetup(sal.data);
        setEmployees(emps.data?.items || []);
        setMyAtt(ma.data || []);
      })
      .catch(() => setErr(true))
      .finally(() => setLoading(false));
  }, [attMonth, attDept, attSearch, payMonth]);

  useEffect(() => {
    const t = setTimeout(loadData, 150);
    return () => clearTimeout(t);
  }, [loadData, reload]);

  // -------- Punch In / Out --------
  const todaySelf = myAtt.find((a) => String(a.date).slice(0, 10) === TODAY_ISO);
  const punchedIn = !!todaySelf?.checkIn;
  const punchedOut = !!todaySelf?.checkOut;

  const handlePunch = async () => {
    try {
      if (!punchedIn) {
        await api.post('/api/hrm/me/check-in', {});
        toast.success('Punched in', 'Attendance recorded for today.');
      } else {
        await api.post('/api/hrm/me/check-out', {});
        toast.success('Punched out', 'Shift completed.');
      }
      setReload((n) => n + 1);
    } catch (er) {
      toast.error('Punch failed', errMsg(er, 'Could not update attendance.'));
    }
  };

  // -------- Attendance Matrix Regularize --------
  const cycleDay = async (row, day) => {
    const cur = row.days?.[day];
    if (cur === 'WO' || cur === 'HO') return;
    const idx = CYCLE_ORDER.indexOf(cur);
    const next = CYCLE_ORDER[(idx + 1) % CYCLE_ORDER.length];
    const [yr, mo] = attMonth.split('-');
    const dateStr = `${yr}-${mo}-${String(day).padStart(2, '0')}`;
    try {
      await api.put('/api/hrm/attendance/regularize', { employeeId: row.employeeId, date: dateStr, status: next });
      toast.success('Updated', `${row.employeeName} (${dateStr}) → ${next}`);
      setReload((n) => n + 1);
    } catch (er) {
      toast.error('Update failed', errMsg(er, 'Could not regularize attendance.'));
    }
  };

  const downloadTemplate = async () => {
    try {
      const res = await api.get(`/api/hrm/attendance/template?month=${attMonth}`, { responseType: 'blob' });
      const url = URL.createObjectURL(res.data);
      const a = document.createElement('a');
      a.href = url;
      a.download = `attendance-template-${attMonth}.csv`;
      a.click();
      URL.revokeObjectURL(url);
    } catch {
      toast.error('Download failed', 'Could not download template.');
    }
  };

  const uploadCsv = async (file) => {
    if (!file) return;
    const fd = new FormData();
    fd.append('file', file);
    try {
      const res = await api.post('/api/hrm/attendance/import', fd);
      toast.success('Imported', `${res.data?.updated ?? 0} attendance records updated.`);
      setReload((n) => n + 1);
    } catch (er) {
      toast.error('Import failed', errMsg(er, 'Could not import CSV.'));
    }
  };

  // -------- Leaves --------
  const approveLeave = async (lv) => {
    try {
      await api.put(`/api/hrm/leaves/${lv.id}/approve`, { reviewNotes: 'Approved by HR Admin' });
      toast.success('Approved', `${lv.employeeName}'s leave approved & synced to attendance grid.`);
      setReload((n) => n + 1);
    } catch (er) {
      toast.error('Failed', errMsg(er, 'Could not approve leave.'));
    }
  };

  const submitRejectLeave = async () => {
    if (!rejectReason.trim()) return toast.error('Reason required', 'Enter a rejection reason.');
    setSaving(true);
    try {
      await api.put(`/api/hrm/leaves/${rejectModal.id}/reject`, { reviewNotes: rejectReason.trim() });
      toast.success('Rejected', `${rejectModal.employeeName}'s leave rejected.`);
      setRejectModal(null);
      setRejectReason('');
      setReload((n) => n + 1);
    } catch (er) {
      toast.error('Failed', errMsg(er, 'Could not reject leave.'));
    } finally {
      setSaving(false);
    }
  };

  // -------- Payroll Actions --------
  const computePayroll = async () => {
    setSaving(true);
    try {
      const res = await api.post(`/api/hrm/payroll/compute?month=${payMonth}`);
      setPayroll(res.data);
      toast.success('Payroll computed', `Attendance locked and salaries computed for ${payMonth}.`);
      setReload((n) => n + 1);
    } catch (er) {
      toast.error('Compute failed', errMsg(er, 'Could not compute payroll.'));
    } finally {
      setSaving(false);
    }
  };

  const approvePayroll = async () => {
    if (!payroll?.id) return;
    setSaving(true);
    try {
      const res = await api.put(`/api/hrm/payroll/${payroll.id}/approve`);
      setPayroll(res.data);
      toast.success('Payroll approved', `${payMonth} payroll approved.`);
      setReload((n) => n + 1);
    } catch (er) {
      toast.error('Approve failed', errMsg(er, 'Could not approve payroll.'));
    } finally {
      setSaving(false);
    }
  };

  const disbursePayroll = async () => {
    if (!payroll?.id) return;
    setSaving(true);
    try {
      const res = await api.put(`/api/hrm/payroll/${payroll.id}/disburse`);
      setPayroll(res.data);
      toast.success('Disbursed', `${payMonth} salaries marked as disbursed.`);
      setReload((n) => n + 1);
    } catch (er) {
      toast.error('Disburse failed', errMsg(er, 'Could not disburse payroll.'));
    } finally {
      setSaving(false);
    }
  };

  const exportBankCsv = async () => {
    if (!payroll?.id) return toast.error('Compute first', 'Lock attendance & compute payroll before exporting CSV.');
    try {
      const res = await api.get(`/api/hrm/payroll/${payroll.id}/export-csv`, { responseType: 'blob' });
      const url = URL.createObjectURL(res.data);
      const a = document.createElement('a');
      a.href = url;
      a.download = `payroll-bank-${payroll.month}.csv`;
      a.click();
      URL.revokeObjectURL(url);
    } catch {
      toast.error('Export failed', 'Could not export bank CSV.');
    }
  };

  // -------- Salary Setup --------
  const saveSalarySetup = async () => {
    setSaving(true);
    try {
      const res = await api.put('/api/hrm/salary-setup', salarySetup);
      setSalarySetup(res.data);
      toast.success('Saved', 'Salary structure and statutory rules updated.');
      setReload((n) => n + 1);
    } catch (er) {
      toast.error('Save failed', errMsg(er, 'Could not save salary settings.'));
    } finally {
      setSaving(false);
    }
  };

  const resetSalarySetup = async () => {
    setSaving(true);
    try {
      const res = await api.post('/api/hrm/salary-setup/reset');
      setSalarySetup(res.data);
      toast.success('Reset', 'Salary setup restored to defaults.');
      setReload((n) => n + 1);
    } catch (er) {
      toast.error('Reset failed', errMsg(er, 'Could not reset settings.'));
    } finally {
      setSaving(false);
    }
  };

  const addCustomComponent = () => {
    if (!newComp.name.trim() || !newComp.value) return;
    setSalarySetup((s) => ({
      ...s,
      additionalComponents: [...(s.additionalComponents || []), { ...newComp, value: Number(newComp.value) }],
    }));
    setNewComp({ name: '', type: 'Earning', calculation: 'Fixed', value: '' });
  };

  // -------- Employees & AI Onboarding --------
  const openNewEmp = () => {
    setAiTab('manual');
    setAiFile(null);
    setAiText('');
    setEmpModal({
      mode: 'create',
      data: {
        departmentId: departments[0]?.id || '',
        fullName: '', email: '', phone: '', designation: '',
        employmentType: 'Full-Time', shift: 'Day', joinDate: TODAY_ISO, monthlyGross: 40000, status: 'Active',
      },
    });
  };

  const openEditEmp = (e) => {
    setAiTab('manual');
    setEmpModal({
      mode: 'edit',
      id: e.id,
      data: {
        departmentId: e.departmentId,
        fullName: e.fullName,
        email: e.email,
        phone: e.phone || '',
        designation: e.designation,
        employmentType: e.employmentType,
        shift: e.shift,
        joinDate: String(e.joinDate).slice(0, 10),
        monthlyGross: e.monthlyGross,
        status: e.status,
      },
    });
  };

  const runAiExtract = async () => {
    if (aiMode === 'image' && !aiFile) return toast.error('No image', 'Upload an ID, resume, or offer letter photo first.');
    if (aiMode === 'text' && aiText.trim().length < 10) return toast.error('More text needed', 'Paste at least 10 characters.');
    setAiBusy(true);
    try {
      let res;
      if (aiMode === 'image') {
        const fd = new FormData();
        fd.append('image', aiFile);
        res = await api.post('/api/hrm/employees/ai-extract-image', fd, { timeout: 65000 });
      } else {
        res = await api.post('/api/hrm/employees/ai-extract-text', { text: aiText }, { timeout: 65000 });
      }
      if (res.data?.source === 'None') {
        toast.error('AI key missing', res.data.message);
        return;
      }
      const p = res.data?.prefill || {};
      const matchedDept = departments.find((d) =>
        p.departmentName && d.name.toLowerCase().includes(p.departmentName.toLowerCase()));
      setEmpModal((m) => ({
        ...m,
        data: {
          ...m.data,
          fullName: p.fullName || m.data.fullName,
          email: p.email || m.data.email,
          phone: p.phone || m.data.phone,
          departmentId: matchedDept ? matchedDept.id : m.data.departmentId,
          designation: p.designation || m.data.designation,
          employmentType: p.employmentType || m.data.employmentType,
          shift: p.shift || m.data.shift,
          joinDate: p.joinDate ? String(p.joinDate).slice(0, 10) : m.data.joinDate,
          monthlyGross: p.monthlyGross || m.data.monthlyGross,
        },
      }));
      setAiTab('manual');
      toast.success('AI extraction complete', res.data?.message || 'Review pre-filled employee fields.');
    } catch (er) {
      toast.error('AI extraction failed', errMsg(er, 'Could not extract employee info.'));
    } finally {
      setAiBusy(false);
    }
  };

  const saveEmployee = async () => {
    const d = empModal.data;
    if (!d.fullName.trim() || !d.designation.trim() || !d.departmentId || (empModal.mode === 'create' && !d.email.trim())) {
      return toast.error('Missing fields', 'Fill all required fields.');
    }
    setSaving(true);
    try {
      const payload = { ...d, departmentId: Number(d.departmentId), monthlyGross: Number(d.monthlyGross || 0) };
      if (empModal.mode === 'create') {
        await api.post('/api/hrm/employees', payload);
        toast.success('Employee added', `${d.fullName} added to directory.`);
      } else {
        await api.put(`/api/hrm/employees/${empModal.id}`, payload);
        toast.success('Employee updated', `${d.fullName} updated.`);
      }
      setEmpModal(null);
      setReload((n) => n + 1);
    } catch (er) {
      toast.error('Save failed', errMsg(er, 'Could not save employee.'));
    } finally {
      setSaving(false);
    }
  };

  const payStepIndex = payroll?.status === 'Disbursed' ? 3 : payroll?.status === 'Approved' ? 2 : payroll?.status === 'Computed' ? 1 : 0;

  return (
    <div className="page">
      <PageHeader
        title="Smart Hospital HRMS"
        sub="Workforce attendance, leave-to-payroll automation, salary structure, and AI onboarding (Dapper ORM)."
        actions={
          tab === 'employees' ? <button className="btn btn-primary" onClick={openNewEmp}><Icon.Plus /> Add employee</button>
            : tab === 'salary' ? <button className="btn btn-secondary" onClick={resetSalarySetup} disabled={saving}>Reset to defaults</button>
              : null
        }
      />

      <div className="tabs">
        <button className={`tab${tab === 'dashboard' ? ' active' : ''}`} onClick={() => setTab('dashboard')}><Icon.Home /> Dashboard</button>
        <button className={`tab${tab === 'attendance' ? ' active' : ''}`} onClick={() => setTab('attendance')}><Icon.Calendar /> Attendance</button>
        <button className={`tab${tab === 'leaves' ? ' active' : ''}`} onClick={() => setTab('leaves')}><Icon.FileText /> Leave requests</button>
        <button className={`tab${tab === 'payroll' ? ' active' : ''}`} onClick={() => setTab('payroll')}><Icon.Dollar /> Payroll</button>
        <button className={`tab${tab === 'salary' ? ' active' : ''}`} onClick={() => setTab('salary')}><Icon.Settings /> Salary setup</button>
        <button className={`tab${tab === 'employees' ? ' active' : ''}`} onClick={() => setTab('employees')}><Icon.Users /> Employees</button>
      </div>

      {err ? (
        <div className="card"><ErrorState message="Could not load HRMS data." onRetry={() => setReload((n) => n + 1)} /></div>
      ) : loading ? (
        <SkeletonTable />
      ) : tab === 'dashboard' && dash ? (
        <>
          <div className="kpi-grid">
            <div className="card kpi">
              <div className="kpi-icon teal"><Icon.Users /></div>
              <div>
                <div className="kpi-value">{dash.presentToday}/{dash.totalActiveStaff}</div>
                <div className="kpi-label">Present today · {dash.lateArrivalsToday} late arrivals</div>
              </div>
            </div>
            <div className="card kpi">
              <div className="kpi-icon blue"><Icon.Calendar /></div>
              <div>
                <div className="kpi-value">{dash.onLeaveToday}</div>
                <div className="kpi-label">On leave · {dash.pendingLeavesCount} requests pending</div>
              </div>
            </div>
            <div className="card kpi">
              <div className="kpi-icon amber"><Icon.Activity /></div>
              <div>
                <div className="kpi-value" style={{ color: 'var(--danger)' }}>{dash.absentToday}</div>
                <div className="kpi-label">Absent · uninformed</div>
              </div>
            </div>
            <div className="card kpi" style={{ cursor: 'pointer' }} onClick={() => setTab('payroll')}>
              <div className="kpi-icon green"><Icon.Dollar /></div>
              <div>
                <div className="kpi-value" style={{ fontSize: 20 }}>{dash.latestPayrollStatus}</div>
                <div className="kpi-label">Payroll {dash.latestPayrollMonth} · Open payroll →</div>
              </div>
            </div>
          </div>

          <div className="grid-2" style={{ marginBottom: 18 }}>
            <div className="card card-pad">
              <div className="card-title">Department attendance today</div>
              {dash.departmentAttendance.map((d) => {
                const pct = d.totalCount > 0 ? Math.round((d.presentCount * 100) / d.totalCount) : 0;
                return (
                  <div className="dept-bar-row" key={d.departmentId}>
                    <div className="dept-bar-head">
                      <span>{d.departmentName}</span>
                      <span className="muted">{d.presentCount}/{d.totalCount}</span>
                    </div>
                    <div className="dept-bar-track"><div className="dept-bar-fill" style={{ width: `${pct}%` }} /></div>
                  </div>
                );
              })}
            </div>

            <div className="card card-pad" style={{ display: 'flex', flexDirection: 'column', alignItems: 'center', justifyContent: 'center', textAlign: 'center' }}>
              <div style={{ fontWeight: 700, marginBottom: 8 }}>My attendance</div>
              <div style={{ fontSize: 32, fontWeight: 800, letterSpacing: 1, marginBottom: 4 }}>{clockText}</div>
              <div className="muted" style={{ marginBottom: 14 }}>
                {punchedIn
                  ? `In ${new Date(todaySelf.checkIn).toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' })}${punchedOut ? ` · Out ${new Date(todaySelf.checkOut).toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' })}` : ''}`
                  : 'Not punched in yet'}
              </div>
              <button className="btn btn-primary" disabled={punchedOut} onClick={handlePunch}>
                {!punchedIn ? 'Punch in' : punchedOut ? 'Shift completed' : 'Punch out'}
              </button>
              <div className="muted" style={{ fontSize: 12, marginTop: 10 }}>Biometric / geo-fence capture feeds this in production.</div>
            </div>
          </div>

          <div className="card">
            <div className="card-pad" style={{ paddingBottom: 8 }}><div className="card-title" style={{ marginBottom: 0 }}>Needs attention today</div></div>
            {dash.needsAttention.length === 0 ? (
              <EmptyState title="Everyone is on time today" icon={Icon.Check} />
            ) : (
              <div className="table-wrap">
                <table className="tbl">
                  <thead><tr><th>Employee</th><th>Dept</th><th>Shift</th><th>Status</th></tr></thead>
                  <tbody>
                    {dash.needsAttention.map((n) => (
                      <tr key={n.employeeId}>
                        <td style={{ fontWeight: 600 }}>{n.employeeName}</td>
                        <td>{n.departmentName}</td>
                        <td>{n.shift}</td>
                        <td><span className={`pill pill-${n.severity}`}>{n.statusLabel}</span></td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </div>
        </>
      ) : tab === 'attendance' && matrix ? (
        <div className="card">
          <div className="card-pad" style={{ paddingBottom: 12 }}>
            <div className="spread" style={{ marginBottom: 12 }}>
              <div className="row">
                <select value={attMonth} onChange={(e) => setAttMonth(e.target.value)} style={{ height: 36, borderRadius: 8, border: '1px solid var(--border)', padding: '0 10px' }}>
                  {months.map((m) => <option key={m.val} value={m.val}>{m.label}</option>)}
                </select>
                <select value={attDept} onChange={(e) => setAttDept(e.target.value)} style={{ height: 36, borderRadius: 8, border: '1px solid var(--border)', padding: '0 10px' }}>
                  <option value="">All</option>
                  {departments.map((d) => <option key={d.id} value={d.id}>{d.name}</option>)}
                </select>
                <div className="search-input" style={{ minWidth: 200, padding: '6px 10px' }}>
                  <Icon.Search />
                  <input value={attSearch} onChange={(e) => setAttSearch(e.target.value)} placeholder="Search employee…" />
                </div>
              </div>
              <div className="row">
                <button className="btn btn-secondary btn-sm" onClick={downloadTemplate}>↓ Template</button>
                <input ref={csvInputRef} type="file" accept=".csv" hidden onChange={(e) => uploadCsv(e.target.files[0])} />
                <button className="btn btn-primary btn-sm" onClick={() => csvInputRef.current?.click()}>↑ Upload CSV</button>
              </div>
            </div>
            <div className="row muted" style={{ fontSize: 12 }}>
              <span className="att-cell att-P">P</span> Present
              <span className="att-cell att-H">H</span> Half day
              <span className="att-cell att-L">L</span> Paid leave
              <span className="att-cell att-A">A</span> Absent (LOP)
              <span className="att-cell att-WO">WO</span> Weekly off
              <span className="att-cell att-HO">HO</span> Holiday
              <span style={{ marginLeft: 8 }}>· Click a day to regularize (P → H → L → A)</span>
            </div>
          </div>

          <div className="att-grid-wrap">
            <table className="att-tbl">
              <thead>
                <tr>
                  <th>Employee</th>
                  {Array.from({ length: matrix.daysInMonth }).map((_, idx) => {
                    const day = idx + 1;
                    const [yr, mo] = matrix.Month ? matrix.Month.split('-') : attMonth.split('-');
                    const dow = new Date(Number(yr), Number(mo) - 1, day).getDay();
                    return <th key={day}><div>{day}</div><div className="muted" style={{ fontWeight: 500 }}>{DAY_LETTERS[dow]}</div></th>;
                  })}
                  <th>P</th><th>L</th><th>A</th>
                </tr>
              </thead>
              <tbody>
                {matrix.rows.map((r) => (
                  <tr key={r.employeeId}>
                    <td>
                      <div style={{ fontWeight: 600 }}>{r.employeeName}</div>
                      <div className="muted">{r.employeeCode} · {r.departmentName} · {r.shift}</div>
                    </td>
                    {Array.from({ length: matrix.daysInMonth }).map((_, idx) => {
                      const day = idx + 1;
                      const code = r.days?.[day];
                      return (
                        <td key={day}>
                          {code ? (
                            <button className={`att-cell att-${code}`} onClick={() => cycleDay(r, day)} title="Click to cycle P → H → L → A">
                              {code}
                            </button>
                          ) : (
                            <button className="att-dot" onClick={() => cycleDay(r, day)} title="Mark attendance">·</button>
                          )}
                        </td>
                      );
                    })}
                    <td style={{ fontWeight: 700 }}>{r.presentCount}</td>
                    <td style={{ fontWeight: 700 }}>{r.leaveCount}</td>
                    <td style={{ fontWeight: 700 }}>{r.absentCount}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>
      ) : tab === 'leaves' ? (
        <div className="card">
          {leaves.length === 0 ? (
            <EmptyState title="No leave requests" icon={Icon.Calendar} />
          ) : (
            <div className="table-wrap">
              <table className="tbl">
                <thead><tr><th>Employee</th><th>Type</th><th>From</th><th>To</th><th>Reason</th><th>Status</th><th /></tr></thead>
                <tbody>
                  {leaves.map((l) => (
                    <tr key={l.id}>
                      <td style={{ fontWeight: 600 }}>{l.employeeName}</td>
                      <td>{l.leaveType}</td>
                      <td className="muted">{String(l.startDate).slice(0, 10)}</td>
                      <td className="muted">{String(l.endDate).slice(0, 10)}</td>
                      <td>{l.reason}</td>
                      <td><StatusPill status={l.status} /></td>
                      <td>
                        {l.status === 'Pending' ? (
                          <div className="row">
                            <button className="btn btn-primary btn-sm" onClick={() => approveLeave(l)}>Approve</button>
                            <button className="btn btn-danger btn-sm" onClick={() => { setRejectModal(l); setRejectReason(''); }}>Reject</button>
                          </div>
                        ) : null}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
          <div className="card-pad muted" style={{ fontSize: 12.5, borderTop: '1px solid var(--border)' }}>
            Approving writes <b>L</b> (paid leave) or <b>A</b> (unpaid → loss of pay) onto the attendance grid, which flows straight into payroll.
          </div>
        </div>
      ) : tab === 'payroll' && payroll ? (
        <>
          <div className="spread" style={{ marginBottom: 14 }}>
            <h3 style={{ fontSize: 18 }}>Monthly salary processing</h3>
            <div className="row">
              <select value={payMonth} onChange={(e) => setPayMonth(e.target.value)} style={{ height: 36, borderRadius: 8, border: '1px solid var(--border)', padding: '0 10px' }}>
                {months.map((m) => <option key={m.val} value={m.val}>{m.label}</option>)}
              </select>
              <button className="btn btn-secondary btn-sm" onClick={exportBankCsv}>↓ Export bank CSV</button>
              {payroll.status === 'Draft' ? (
                <button className="btn btn-primary btn-sm" disabled={saving} onClick={computePayroll}>Lock attendance & compute</button>
              ) : payroll.status === 'Computed' ? (
                <>
                  <button className="btn btn-secondary btn-sm" disabled={saving} onClick={computePayroll}>Recompute</button>
                  <button className="btn btn-primary btn-sm" disabled={saving} onClick={approvePayroll}>Approve payroll</button>
                </>
              ) : payroll.status === 'Approved' ? (
                <button className="btn btn-primary btn-sm" disabled={saving} onClick={disbursePayroll}>Mark as Disbursed</button>
              ) : <StatusPill status="Completed" />}
            </div>
          </div>

          <div className="pay-steps">
            {['1. Attendance review', '2. Attendance locked & computed', '3. Approved', '4. Disbursed'].map((label, idx) => (
              <div key={label} className={`pay-step${idx === payStepIndex ? ' active' : idx < payStepIndex ? ' done' : ''}`}>{label}</div>
            ))}
          </div>

          <div className="kpi-grid">
            <div className="card kpi"><div className="kpi-icon blue"><Icon.Dollar /></div><div><div className="kpi-value">{inr(payroll.totalGross)}</div><div className="kpi-label">Gross earnings</div></div></div>
            <div className="card kpi"><div className="kpi-icon amber"><Icon.FileText /></div><div><div className="kpi-value">{inr(payroll.totalDeductions)}</div><div className="kpi-label">PF + ESI + PT + TDS</div></div></div>
            <div className="card kpi"><div className="kpi-icon green"><Icon.Check /></div><div><div className="kpi-value" style={{ color: 'var(--teal-700)' }}>{inr(payroll.totalNet)}</div><div className="kpi-label">Net payable</div></div></div>
            <div className="card kpi"><div className="kpi-icon teal"><Icon.Clock /></div><div><div className="kpi-value">{inr(payroll.totalLopAmount)}</div><div className="kpi-label">Loss of pay ({payroll.totalLopDays} LOP days)</div></div></div>
          </div>

          <div className="card">
            <div className="table-wrap">
              <table className="tbl">
                <thead>
                  <tr><th>Employee</th><th>Paid days</th><th>LOP</th><th>OT h</th><th>Earnings</th><th>PF</th><th>ESI</th><th>PT</th><th>TDS</th><th>Net pay</th><th>Flag</th><th /></tr>
                </thead>
                <tbody>
                  {(payroll.payslips || []).map((s) => (
                    <tr key={s.employeeId}>
                      <td>
                        <div style={{ fontWeight: 600 }}>{s.employeeName}</div>
                        <div className="muted">{s.employeeCode} · {s.designation}</div>
                      </td>
                      <td>{s.paidDays}/{s.workingDays}</td>
                      <td>{s.lopDays}</td>
                      <td>{s.overtimeHours}</td>
                      <td>{inr(s.grossEarnings)}</td>
                      <td>{inr(s.pfAmount)}</td>
                      <td>{inr(s.esiAmount)}</td>
                      <td>{inr(s.ptAmount)}</td>
                      <td>{inr(s.tdsAmount)}</td>
                      <td style={{ fontWeight: 700 }}>{inr(s.netPay)}</td>
                      <td>{s.flag ? <span className="pill pill-amber">{s.flag}</span> : null}</td>
                      <td><button className="btn btn-secondary btn-sm" onClick={() => setViewSlip(s)}>Payslip</button></td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </div>
        </>
      ) : tab === 'salary' && salarySetup ? (
        <div className="grid-2">
          <div style={{ display: 'flex', flexDirection: 'column', gap: 18 }}>
            <div className="card card-pad">
              <div className="card-title">Earnings structure (% of monthly gross)</div>
              <div className="form-grid" style={{ gridTemplateColumns: 'repeat(3, 1fr)' }}>
                <Field label="Basic %"><input type="number" value={salarySetup.basicPercent} onChange={(e) => {
                  const b = Number(e.target.value);
                  setSalarySetup((s) => ({ ...s, basicPercent: b, specialPercent: Math.max(0, 100 - b - s.hraPercent) }));
                }} /></Field>
                <Field label="HRA %"><input type="number" value={salarySetup.hraPercent} onChange={(e) => {
                  const h = Number(e.target.value);
                  setSalarySetup((s) => ({ ...s, hraPercent: h, specialPercent: Math.max(0, 100 - s.basicPercent - h) }));
                }} /></Field>
                <Field label="Special % (balance)"><input type="number" disabled value={salarySetup.specialPercent} /></Field>
              </div>
            </div>

            <div className="card card-pad">
              <div className="card-title">Overtime & night shift</div>
              <div className="form-grid" style={{ gridTemplateColumns: 'repeat(3, 1fr)' }}>
                <Field label="OT starts after (h/day)"><input type="number" value={salarySetup.otStartsAfterHours} onChange={(e) => setSalarySetup((s) => ({ ...s, otStartsAfterHours: Number(e.target.value) }))} /></Field>
                <Field label="OT rate (× hourly)"><input type="number" value={salarySetup.otRateMultiplier} onChange={(e) => setSalarySetup((s) => ({ ...s, otRateMultiplier: Number(e.target.value) }))} /></Field>
                <Field label="Night allowance (₹/night)"><input type="number" value={salarySetup.nightAllowance} onChange={(e) => setSalarySetup((s) => ({ ...s, nightAllowance: Number(e.target.value) }))} /></Field>
              </div>
            </div>

            <div className="card card-pad">
              <div className="card-title">Additional earnings & deductions</div>
              {(salarySetup.additionalComponents || []).map((c, idx) => (
                <div key={idx} className="spread" style={{ padding: '6px 0', borderBottom: '1px solid var(--border)' }}>
                  <span><b>{c.name}</b> · {c.type} · {c.calculation} · {c.value}</span>
                  <button className="btn btn-ghost btn-sm" onClick={() => setSalarySetup((s) => ({ ...s, additionalComponents: s.additionalComponents.filter((_, i) => i !== idx) }))}>Remove</button>
                </div>
              ))}
              <div className="form-grid" style={{ gridTemplateColumns: '2fr 1fr 1fr 1fr auto', marginTop: 12, alignItems: 'end' }}>
                <Field label="Component name"><input value={newComp.name} onChange={(e) => setNewComp((c) => ({ ...c, name: e.target.value }))} placeholder="Medical allowance" /></Field>
                <Field label="Type"><select value={newComp.type} onChange={(e) => setNewComp((c) => ({ ...c, type: e.target.value }))}><option>Earning</option><option>Deduction</option></select></Field>
                <Field label="Calc"><select value={newComp.calculation} onChange={(e) => setNewComp((c) => ({ ...c, calculation: e.target.value }))}><option>Fixed</option><option>PercentOfGross</option></select></Field>
                <Field label="Value"><input type="number" value={newComp.value} onChange={(e) => setNewComp((c) => ({ ...c, value: e.target.value }))} /></Field>
                <button className="btn btn-secondary" onClick={addCustomComponent}>+ Add</button>
              </div>
            </div>
          </div>

          <div className="card card-pad">
            <div className="card-title">Statutory deductions</div>
            <div style={{ display: 'flex', flexDirection: 'column', gap: 14 }}>
              <label className="row"><input type="checkbox" checked={salarySetup.pfEnabled} onChange={(e) => setSalarySetup((s) => ({ ...s, pfEnabled: e.target.checked }))} /> <b>Provident fund (PF)</b></label>
              <div className="form-grid">
                <Field label="PF rate (% of basic)"><input type="number" value={salarySetup.pfRatePercent} onChange={(e) => setSalarySetup((s) => ({ ...s, pfRatePercent: Number(e.target.value) }))} /></Field>
                <Field label="PF cap (₹/month)"><input type="number" value={salarySetup.pfCapMonthly} onChange={(e) => setSalarySetup((s) => ({ ...s, pfCapMonthly: Number(e.target.value) }))} /></Field>
              </div>

              <label className="row"><input type="checkbox" checked={salarySetup.esiEnabled} onChange={(e) => setSalarySetup((s) => ({ ...s, esiEnabled: e.target.checked }))} /> <b>ESI</b></label>
              <div className="form-grid">
                <Field label="ESI rate (%)"><input type="number" step="0.05" value={salarySetup.esiRatePercent} onChange={(e) => setSalarySetup((s) => ({ ...s, esiRatePercent: Number(e.target.value) }))} /></Field>
                <Field label="Applies if gross ≤ (₹)"><input type="number" value={salarySetup.esiGrossThreshold} onChange={(e) => setSalarySetup((s) => ({ ...s, esiGrossThreshold: Number(e.target.value) }))} /></Field>
              </div>

              <label className="row"><input type="checkbox" checked={salarySetup.ptEnabled} onChange={(e) => setSalarySetup((s) => ({ ...s, ptEnabled: e.target.checked }))} /> <b>Professional tax</b></label>
              <div className="form-grid">
                <Field label="PT amount (₹/month)"><input type="number" value={salarySetup.ptAmountMonthly} onChange={(e) => setSalarySetup((s) => ({ ...s, ptAmountMonthly: Number(e.target.value) }))} /></Field>
                <Field label="Applies if earnings > (₹)"><input type="number" value={salarySetup.ptEarningsThreshold} onChange={(e) => setSalarySetup((s) => ({ ...s, ptEarningsThreshold: Number(e.target.value) }))} /></Field>
              </div>

              <label className="row"><input type="checkbox" checked={salarySetup.tdsEnabled} onChange={(e) => setSalarySetup((s) => ({ ...s, tdsEnabled: e.target.checked }))} /> <b>Income tax (TDS)</b></label>
              <div className="form-grid">
                <Field label="Standard deduction (₹/year)"><input type="number" value={salarySetup.tdsStandardDeduction} onChange={(e) => setSalarySetup((s) => ({ ...s, tdsStandardDeduction: Number(e.target.value) }))} /></Field>
                <Field label="Cess (%)"><input type="number" value={salarySetup.tdsCessPercent} onChange={(e) => setSalarySetup((s) => ({ ...s, tdsCessPercent: Number(e.target.value) }))} /></Field>
              </div>

              <div className="row" style={{ marginTop: 8 }}>
                <button className="btn btn-primary" disabled={saving} onClick={saveSalarySetup}>{saving ? 'Saving…' : 'Save salary setup'}</button>
              </div>
            </div>
          </div>
        </div>
      ) : (
        <div className="card">
          <div className="table-wrap">
            <table className="tbl">
              <thead><tr><th>ID</th><th>Name</th><th>Dept</th><th>Role</th><th>Shift</th><th>Monthly gross</th><th>Basic</th><th>HRA</th><th>Special</th><th /></tr></thead>
              <tbody>
                {employees.map((e) => (
                  <tr key={e.id}>
                    <td className="mono">{e.employeeCode}</td>
                    <td style={{ fontWeight: 600 }}>{e.fullName}</td>
                    <td>{e.departmentName}</td>
                    <td>{e.designation}</td>
                    <td>{e.shift}</td>
                    <td style={{ fontWeight: 600 }}>{inr(e.monthlyGross)}</td>
                    <td>{inr(e.basicAmount)}</td>
                    <td>{inr(e.hraAmount)}</td>
                    <td>{inr(e.specialAmount)}</td>
                    <td><button className="btn btn-secondary btn-sm" onClick={() => openEditEmp(e)}>Edit</button></td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>
      )}

      {empModal ? (
        <Modal title={empModal.mode === 'create' ? 'Add employee' : 'Edit employee'} large onClose={() => setEmpModal(null)} footer={
          aiTab === 'manual' ? (
            <>
              <button className="btn btn-secondary" onClick={() => setEmpModal(null)} disabled={saving}>Cancel</button>
              <button className="btn btn-primary" onClick={saveEmployee} disabled={saving}>{saving ? 'Saving…' : 'Save employee'}</button>
            </>
          ) : null
        }>
          {empModal.mode === 'create' ? (
            <div className="tabs" style={{ marginBottom: 14 }}>
              <button className={`tab${aiTab === 'manual' ? ' active' : ''}`} onClick={() => setAiTab('manual')}><Icon.Clipboard /> Manual Form</button>
              <button className={`tab${aiTab === 'ai' ? ' active' : ''}`} onClick={() => setAiTab('ai')}><Icon.Sparkle /> AI Auto-Fill (ID / Resume / Text)</button>
            </div>
          ) : null}

          {aiTab === 'ai' ? (
            <div>
              <div className="filters" style={{ marginBottom: 12 }}>
                <button className={`btn btn-sm ${aiMode === 'image' ? 'btn-primary' : 'btn-secondary'}`} onClick={() => setAiMode('image')}><Icon.Upload /> Upload Image</button>
                <button className={`btn btn-sm ${aiMode === 'text' ? 'btn-primary' : 'btn-secondary'}`} onClick={() => setAiMode('text')}><Icon.FileText /> Paste Text</button>
              </div>
              {aiMode === 'image' ? (
                <div className="upload-zone" onClick={() => aiFileRef.current?.click()}>
                  <input ref={aiFileRef} type="file" accept="image/*" hidden onChange={(e) => setAiFile(e.target.files[0] || null)} />
                  <Icon.Upload />
                  <div style={{ marginTop: 8, fontWeight: 600 }}>{aiFile ? aiFile.name : 'Click to upload Offer Letter / ID / Resume image'}</div>
                </div>
              ) : (
                <Field label="Employee details text">
                  <textarea rows={5} value={aiText} onChange={(e) => setAiText(e.target.value)} placeholder={'e.g.\nName: Dr. Meera Iyer\nEmail: meera@medicareplus.com, Phone: +91 98111 22334\nDepartment: Nursing, Designation: Staff Nurse, Shift: Night\nMonthly Salary: 42000, Join Date: 2026-12-01'} />
                </Field>
              )}
              <div className="row" style={{ marginTop: 14 }}>
                <button className="btn btn-primary" disabled={aiBusy} onClick={runAiExtract}>
                  <Icon.Sparkle /> {aiBusy ? 'Extracting…' : 'Extract & Pre-fill'}
                </button>
              </div>
            </div>
          ) : (
            <div className="form-grid">
              <Field label="Full Name" required><input value={empModal.data.fullName} onChange={(e) => setEmpModal((m) => ({ ...m, data: { ...m.data, fullName: e.target.value } }))} /></Field>
              <Field label="Email" required><input type="email" disabled={empModal.mode === 'edit'} value={empModal.data.email} onChange={(e) => setEmpModal((m) => ({ ...m, data: { ...m.data, email: e.target.value } }))} /></Field>
              <Field label="Department" required>
                <select value={empModal.data.departmentId} onChange={(e) => setEmpModal((m) => ({ ...m, data: { ...m.data, departmentId: e.target.value } }))}>
                  {departments.map((d) => <option key={d.id} value={d.id}>{d.name}</option>)}
                </select>
              </Field>
              <Field label="Role / Designation" required><input value={empModal.data.designation} onChange={(e) => setEmpModal((m) => ({ ...m, data: { ...m.data, designation: e.target.value } }))} /></Field>
              <Field label="Shift">
                <select value={empModal.data.shift} onChange={(e) => setEmpModal((m) => ({ ...m, data: { ...m.data, shift: e.target.value } }))}>
                  <option value="Day">Day</option><option value="Night">Night</option>
                </select>
              </Field>
              <Field label="Monthly Gross (₹)" required><input type="number" value={empModal.data.monthlyGross} onChange={(e) => setEmpModal((m) => ({ ...m, data: { ...m.data, monthlyGross: e.target.value } }))} /></Field>
              <Field label="Phone"><input value={empModal.data.phone} onChange={(e) => setEmpModal((m) => ({ ...m, data: { ...m.data, phone: e.target.value } }))} /></Field>
              <Field label="Join Date" required><input type="date" value={empModal.data.joinDate} onChange={(e) => setEmpModal((m) => ({ ...m, data: { ...m.data, joinDate: e.target.value } }))} /></Field>
            </div>
          )}
        </Modal>
      ) : null}

      {rejectModal ? (
        <Modal title={`Reject leave · ${rejectModal.employeeName}`} onClose={() => setRejectModal(null)} footer={
          <>
            <button className="btn btn-secondary" onClick={() => setRejectModal(null)} disabled={saving}>Cancel</button>
            <button className="btn btn-danger" onClick={submitRejectLeave} disabled={saving}>{saving ? 'Rejecting…' : 'Reject'}</button>
          </>
        }>
          <Field label="Rejection reason" required>
            <textarea value={rejectReason} onChange={(e) => setRejectReason(e.target.value)} placeholder="Reason for rejecting this leave…" />
          </Field>
        </Modal>
      ) : null}

      <PayslipModal slip={viewSlip} onClose={() => setViewSlip(null)} />
    </div>
  );
}
