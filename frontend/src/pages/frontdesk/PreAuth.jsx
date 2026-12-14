import { useCallback, useEffect, useState } from 'react';
import api from '../../api/client';
import { Icon } from '../../components/Icons';
import { Field, PageHeader, StatusPill, SkeletonTable, EmptyState, ErrorState, Modal, Drawer, ConfirmDialog } from '../../components/ui';
import { useToast } from '../../components/Toast';
import { fmtDateTime, fmtDate } from '../../utils/date';

const STATUSES = ['All', 'Draft', 'Pending', 'Submitted', 'Under Review', 'Approved', 'Rejected'];
const PROCEDURES = ['', 'MRI Brain', 'CT Scan — Abdomen', 'Knee Arthroscopy', 'Coronary Angiography', 'Chemotherapy Session', 'Cataract Surgery', 'Appendectomy'];
const ICD10 = ['', 'M54.5 — Low back pain', 'I10 — Hypertension', 'E11.9 — Type 2 diabetes', 'J45.9 — Asthma', 'S83.2 — Meniscus tear', 'C50.9 — Breast malignancy'];

function nameOf(x) { return x?.fullName || `${x?.firstName ?? ''} ${x?.lastName ?? ''}`.trim() || x?.name || x?.patientName || '—'; }

function normalizePreAuth(r) {
  return {
    id: r.id ?? r.preAuthId,
    patientName: nameOf(r.patient || { name: r.patientName, fullName: r.patientName }),
    patientId: r.patientId ?? r.patient?.id,
    mrn: r.patient?.mrn || r.patientMrn || r.mrn,
    procedure: r.procedure || r.procedureName || r.requestedProcedure || '—',
    icd10: r.icd10 || r.icd10Code || r.diagnosisCode,
    insurance: (r.insuranceProvider) || r.insurance?.provider || '—',
    estimatedCost: r.estimatedCost ?? r.estimatedAmount ?? 0,
    doctor: r.doctorName || r.doctor?.name || r.requestingDoctor || '—',
    notes: r.notes || r.clinicalNotes || '',
    status: (r.status || 'Draft'),
    createdAt: r.createdAt || r.createdDate || r.submittedAt,
    updatedAt: r.updatedAt || r.decidedAt,
    timeline: r.timeline || r.auditTrail || [],
  };
}

export default function PreAuth({ role }) {
  const isAdmin = role === 'Admin';
  const [rows, setRows] = useState([]);
  const [filter, setFilter] = useState('All');
  const [loading, setLoading] = useState(true);
  const [err, setErr] = useState(false);
  const [reload, setReload] = useState(0);
  const [modal, setModal] = useState(false);
  const [form, setForm] = useState({});
  const [errors, setErrors] = useState({});
  const [saving, setSaving] = useState(false);
  const [patients, setPatients] = useState([]);
  const [detail, setDetail] = useState(null);
  const [decide, setDecide] = useState(null); // {pa, action: 'approve'|'reject'}
  const toast = useToast();

  const load = useCallback(() => {
    setLoading(true);
    setErr(false);
    const url = filter === 'All' ? '/api/preauth' : `/api/preauth?status=${encodeURIComponent(filter)}`;
    api.get(url)
      .then((r) => {
        const d = r.data || {};
        const list = d.items || d.preAuths || d.data || (Array.isArray(d) ? d : []);
        setRows(list.map(normalizePreAuth));
      })
      .catch(() => setErr(true))
      .finally(() => setLoading(false));
  }, [filter]);

  useEffect(() => { load(); }, [load, reload]);

  useEffect(() => {
    if (!modal || patients.length) return;
    api.get('/api/patients?page=1')
      .then((r) => {
        const d = r.data || {};
        setPatients(d.items || d.patients || d.data || (Array.isArray(d) ? d : []));
      })
      .catch(() => setPatients([]));
  }, [modal, patients.length]);

  const openModal = () => {
    setForm({ patientId: '', insuranceProvider: '', procedure: '', icd10: '', estimatedCost: '', doctor: '', notes: '' });
    setErrors({});
    setModal(true);
  };

  const saveDraft = async () => {
    const e = {};
    if (!form.patientId) e.patientId = 'Pick a patient';
    if (!form.procedure) e.procedure = 'Select the procedure';
    if (!form.icd10) e.icd10 = 'Select the ICD-10 code';
    if (!form.estimatedCost || Number(form.estimatedCost) <= 0) e.estimatedCost = 'Enter an estimated cost';
    setErrors(e);
    if (Object.keys(e).length) return;
    setSaving(true);
    try {
      await api.post('/api/preauth', {
        patientId: form.patientId,
        insuranceProvider: form.insuranceProvider || undefined,
        procedure: form.procedure,
        icd10Code: form.icd10.split(' — ')[0],
        estimatedCost: Number(form.estimatedCost),
        doctorName: form.doctor || undefined,
        notes: form.notes || undefined,
        status: 'Draft',
      });
      toast.success('Pre-auth drafted', 'Saved as draft. Submit it when ready.');
      setModal(false);
      setReload((n) => n + 1);
    } catch (er) {
      toast.error('Could not save draft', er.response?.data?.message || 'The backend is unreachable.');
    } finally {
      setSaving(false);
    }
  };

  const submitPa = async (pa) => {
    try {
      await api.put(`/api/preauth/${pa.id}/submit`);
      toast.success('Pre-auth submitted', `${pa.procedure} for ${pa.patientName} sent to insurance.`);
      setReload((n) => n + 1);
      if (detail?.id === pa.id) setDetail((d) => ({ ...d, status: 'Submitted' }));
    } catch (er) {
      toast.error('Submit failed', er.response?.data?.message || 'Could not submit the pre-auth.');
    }
  };

  const runDecide = async () => {
    const { pa, action } = decide;
    try {
      await api.put(`/api/preauth/${pa.id}/${action}`);
      toast.success(action === 'approve' ? 'Pre-auth approved' : 'Pre-auth rejected',
        `${pa.procedure} for ${pa.patientName} was ${action === 'approve' ? 'approved' : 'rejected'}.`);
      setRows((rs) => rs.map((r) => (r.id === pa.id ? { ...r, status: action === 'approve' ? 'Approved' : 'Rejected' } : r)));
      if (detail?.id === pa.id) setDetail((d) => ({ ...d, status: action === 'approve' ? 'Approved' : 'Rejected' }));
      setDecide(null);
    } catch (er) {
      toast.error('Decision failed', er.response?.data?.message || 'Could not record the decision.');
    }
  };

  const openDetail = async (pa) => {
    setDetail(pa);
    try {
      const r = await api.get(`/api/preauth/${pa.id}`);
      if (r.data) setDetail(normalizePreAuth({ ...pa, ...r.data }));
    } catch { /* keep row data */ }
  };

  const filtered = rows.filter((r) => filter === 'All' ? true : r.status.toLowerCase() === filter.toLowerCase());

  const timelineFor = (pa) => {
    const flow = ['Draft', 'Submitted', 'Under Review'];
    const lc = String(pa.status).toLowerCase();
    const rejected = lc === 'rejected';
    const approved = lc === 'approved';
    const idx = flow.findIndex((s) => s.toLowerCase() === lc);
    const items = flow.map((label, i) => ({
      label,
      cls: rejected ? 'done' : (i < idx || approved) ? 'done' : i === idx ? 'now' : '',
    }));
    items.push({ label: rejected ? 'Rejected' : 'Approved', cls: rejected ? 'reject' : approved ? 'done' : '' });
    return items;
  };

  return (
    <div className="page">
      <PageHeader
        title={isAdmin ? 'Pre-Authorization Approvals' : 'Pre-Authorization'}
        sub={isAdmin ? 'Review and decide on insurance pre-authorization requests.' : 'Initiate and track insurance pre-authorizations.'}
        actions={!isAdmin ? <button className="btn btn-primary" onClick={openModal}><Icon.Plus /> Initiate Pre-Auth</button> : null}
      />

      <div className="card">
        <div className="card-pad" style={{ paddingBottom: 14 }}>
          <div className="filters">
            {STATUSES.map((s) => (
              <button key={s} className={`btn btn-sm ${filter === s ? 'btn-primary' : 'btn-secondary'}`} onClick={() => setFilter(s)}>{s}</button>
            ))}
          </div>
        </div>

        {loading ? <SkeletonTable /> : err ? (
          <div style={{ paddingBottom: 8 }}><ErrorState message="Could not load pre-authorizations." onRetry={() => setReload((n) => n + 1)} /></div>
        ) : filtered.length === 0 ? (
          <EmptyState title={filter === 'All' ? 'No pre-authorizations yet' : `No ${filter.toLowerCase()} requests`} icon={Icon.Shield}
            action={!isAdmin ? <button className="btn btn-primary btn-sm" onClick={openModal}><Icon.Plus /> Initiate Pre-Auth</button> : null}>
            {filter === 'All' ? 'Initiate one to get started.' : 'Try another filter.'}
          </EmptyState>
        ) : (
          <div className="table-wrap">
            <table className="tbl">
              <thead>
                <tr><th>Patient</th><th>Procedure</th><th>ICD-10</th><th>Insurance</th><th>Est. Cost</th><th>Doctor</th><th>Status</th><th /></tr>
              </thead>
              <tbody>
                {filtered.map((pa) => (
                  <tr key={pa.id} className="clickable" onClick={() => openDetail(pa)}>
                    <td>
                      <div style={{ fontWeight: 600 }}>{pa.patientName}</div>
                      <div className="muted">{pa.mrn ? `MRN ${pa.mrn}` : ''}</div>
                    </td>
                    <td>{pa.procedure}</td>
                    <td className="mono">{pa.icd10 || '—'}</td>
                    <td>{pa.insurance}</td>
                    <td>₹{Number(pa.estimatedCost || 0).toLocaleString('en-IN')}</td>
                    <td>{pa.doctor}</td>
                    <td><StatusPill status={pa.status} /></td>
                    <td>
                      {!isAdmin && pa.status.toLowerCase() === 'draft' ? (
                        <button className="btn btn-primary btn-sm" onClick={(e) => { e.stopPropagation(); submitPa(pa); }}>Submit</button>
                      ) : isAdmin && ['submitted', 'pending', 'under review'].includes(pa.status.toLowerCase()) ? (
                        <div className="row" onClick={(e) => e.stopPropagation()}>
                          <button className="btn btn-primary btn-sm" onClick={() => setDecide({ pa, action: 'approve' })}>Approve</button>
                          <button className="btn btn-danger btn-sm" onClick={() => setDecide({ pa, action: 'reject' })}>Reject</button>
                        </div>
                      ) : <Icon.ArrowRight style={{ color: 'var(--text-3)' }} />}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </div>

      {modal ? (
        <Modal title="Initiate Pre-Authorization" large onClose={() => setModal(false)} footer={
          <>
            <button className="btn btn-secondary" onClick={() => setModal(false)} disabled={saving}>Cancel</button>
            <button className="btn btn-primary" onClick={saveDraft} disabled={saving}>{saving ? <span className="spinner" /> : null}Save as Draft</button>
          </>
        }>
          <div className="form-grid">
            <Field label="Patient" required error={errors.patientId}>
              <select value={form.patientId} onChange={(e) => {
                const id = e.target.value;
                const pat = patients.find((x) => String(x.id) === String(id));
                setForm((f) => ({ ...f, patientId: id, insuranceProvider: pat?.insurance?.provider || f.insuranceProvider }));
              }}>
                <option value="">Select patient…</option>
                {patients.map((pt) => (
                  <option key={pt.id} value={pt.id}>{nameOf(pt)}{pt.mrn ? ` · MRN ${pt.mrn}` : ''}</option>
                ))}
              </select>
            </Field>
            <Field label="Insurance Provider" error={errors.insuranceProvider}>
              <input value={form.insuranceProvider} onChange={(e) => setForm((f) => ({ ...f, insuranceProvider: e.target.value }))} placeholder="Star Health" />
            </Field>
            <Field label="Procedure" required error={errors.procedure}>
              <select value={form.procedure} onChange={(e) => setForm((f) => ({ ...f, procedure: e.target.value }))}>
                {PROCEDURES.map((p) => <option key={p} value={p}>{p || 'Select…'}</option>)}
              </select>
            </Field>
            <Field label="ICD-10 Code" required error={errors.icd10}>
              <select value={form.icd10} onChange={(e) => setForm((f) => ({ ...f, icd10: e.target.value }))}>
                {ICD10.map((p) => <option key={p} value={p}>{p || 'Select…'}</option>)}
              </select>
            </Field>
            <Field label="Estimated Cost (₹)" required error={errors.estimatedCost}>
              <input type="number" min="1" value={form.estimatedCost} onChange={(e) => setForm((f) => ({ ...f, estimatedCost: e.target.value }))} placeholder="85000" />
            </Field>
            <Field label="Requesting Doctor" error={errors.doctor}>
              <input value={form.doctor} onChange={(e) => setForm((f) => ({ ...f, doctor: e.target.value }))} placeholder="Dr. N. Rao" />
            </Field>
            <Field label="Clinical Notes" full>
              <textarea value={form.notes} onChange={(e) => setForm((f) => ({ ...f, notes: e.target.value }))} placeholder="Justification, prior treatment…" />
            </Field>
          </div>
        </Modal>
      ) : null}

      {detail ? (
        <Drawer title={`Pre-Auth · ${detail.procedure}`} onClose={() => setDetail(null)} footer={
          <div className="spread">
            <span className="muted">Created {fmtDate(detail.createdAt)}</span>
            <div className="row">
              {!isAdmin && detail.status.toLowerCase() === 'draft' ? (
                <button className="btn btn-primary" onClick={() => submitPa(detail)}>Submit for review</button>
              ) : null}
              {isAdmin && ['submitted', 'pending', 'under review'].includes(detail.status.toLowerCase()) ? (
                <>
                  <button className="btn btn-danger" onClick={() => setDecide({ pa: detail, action: 'reject' })}>Reject</button>
                  <button className="btn btn-primary" onClick={() => setDecide({ pa: detail, action: 'approve' })}>Approve</button>
                </>
              ) : null}
            </div>
          </div>
        }>
          <div className="spread" style={{ marginBottom: 14 }}>
            <div>
              <div style={{ fontWeight: 700, fontSize: 15 }}>{detail.patientName}</div>
              <div className="muted">{detail.mrn ? `MRN ${detail.mrn} · ` : ''}{detail.insurance}</div>
            </div>
            <StatusPill status={detail.status} />
          </div>

          <div className="card card-pad" style={{ boxShadow: 'none', marginBottom: 18, background: 'var(--bg)' }}>
            <div className="detail-rows">
              <div className="detail-row"><span className="k">Procedure</span><span className="v">{detail.procedure}</span></div>
              <div className="detail-row"><span className="k">ICD-10</span><span className="v mono">{detail.icd10 || '—'}</span></div>
              <div className="detail-row"><span className="k">Estimated cost</span><span className="v">₹{Number(detail.estimatedCost || 0).toLocaleString('en-IN')}</span></div>
              <div className="detail-row"><span className="k">Requesting doctor</span><span className="v">{detail.doctor}</span></div>
              {detail.notes ? <div className="detail-row"><span className="k">Notes</span><span className="v" style={{ maxWidth: 240 }}>{detail.notes}</span></div> : null}
            </div>
          </div>

          <h4 style={{ fontSize: 13.5, marginBottom: 14 }}>Status timeline</h4>
          <div className="timeline">
            {timelineFor(detail).map((s, i) => (
              <div key={i} className={`tl-item ${s.cls || ''}`}>
                <div className="tl-dot" />
                <div className="tl-title">{s.label}</div>
                <div className="tl-meta">{s.on || s.cls ? fmtDateTime(detail.updatedAt || detail.createdAt) : 'Pending'}</div>
              </div>
            ))}
          </div>
        </Drawer>
      ) : null}

      <ConfirmDialog
        open={!!decide}
        title={decide?.action === 'approve' ? 'Approve pre-authorization?' : 'Reject pre-authorization?'}
        message={`${decide?.pa?.procedure} for ${nameOf(decide?.pa || {})} — this decision is recorded on the request.`}
        confirmLabel={decide?.action === 'approve' ? 'Approve' : 'Reject'}
        danger={decide?.action === 'reject'}
        onCancel={() => setDecide(null)}
        onConfirm={runDecide}
      />
    </div>
  );
}
