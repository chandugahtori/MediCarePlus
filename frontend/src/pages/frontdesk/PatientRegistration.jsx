import { useRef, useState } from 'react';
import { Link } from 'react-router-dom';
import api from '../../api/client';
import { Icon } from '../../components/Icons';
import { Field, PageHeader } from '../../components/ui';
import { useToast } from '../../components/Toast';
import { emptyPatient, validatePatient, payloadFor, applyExtracted } from './PatientForm';

const GENDERS = ['', 'Male', 'Female', 'Other'];
const BLOOD = ['', 'A+', 'A-', 'B+', 'B-', 'AB+', 'AB-', 'O+', 'O-'];
const RELATIONS = ['', 'Spouse', 'Parent', 'Sibling', 'Child', 'Friend', 'Guardian', 'Other'];
const TODAY = new Date().toISOString().slice(0, 10);

function PatientFields({ p, set, errors }) {
  const upd = (k) => (e) => set((s) => ({ ...s, [k]: e.target.value }));
  return (
    <div className="form-grid">
      <Field label="First Name" required error={errors.firstName}><input value={p.firstName} onChange={upd('firstName')} placeholder="Aarav" /></Field>
      <Field label="Last Name" required error={errors.lastName}><input value={p.lastName} onChange={upd('lastName')} placeholder="Sharma" /></Field>
      <Field label="Date of Birth" required error={errors.dateOfBirth}><input type="date" value={p.dateOfBirth} onChange={upd('dateOfBirth')} max={TODAY} /></Field>
      <Field label="Gender" required error={errors.gender}>
        <select value={p.gender} onChange={upd('gender')}>{GENDERS.map((g) => <option key={g} value={g}>{g || 'Select…'}</option>)}</select>
      </Field>
      <Field label="Blood Group"><select value={p.bloodGroup} onChange={upd('bloodGroup')}>{BLOOD.map((g) => <option key={g} value={g}>{g || 'Select…'}</option>)}</select></Field>
      <Field label="Phone" required error={errors.phone}><input value={p.phone} onChange={upd('phone')} placeholder="+91 98765 43210" /></Field>
      <Field label="Email" error={errors.email}><input type="email" value={p.email} onChange={upd('email')} placeholder="aarav@example.com" /></Field>
      <div />
      <Field label="Address Line" required full error={errors.addressLine1}><input value={p.addressLine1} onChange={upd('addressLine1')} placeholder="Flat 4B, 12 MG Road" /></Field>
      <Field label="City" required error={errors.city}><input value={p.city} onChange={upd('city')} placeholder="Pune" /></Field>
      <Field label="State" required error={errors.state}><input value={p.state} onChange={upd('state')} placeholder="Maharashtra" /></Field>
      <Field label="Postal Code" required error={errors.postalCode}><input value={p.postalCode} onChange={upd('postalCode')} placeholder="411001" /></Field>
      <Field label="Country"><input value={p.country} onChange={upd('country')} /></Field>
      <Field label="Emergency Contact Name" required error={errors.emergencyContactName}><input value={p.emergencyContactName} onChange={upd('emergencyContactName')} placeholder="Meera Sharma" /></Field>
      <Field label="Relationship"><select value={p.emergencyContactRelationship} onChange={upd('emergencyContactRelationship')}>{RELATIONS.map((g) => <option key={g} value={g}>{g || 'Select…'}</option>)}</select></Field>
      <Field label="Emergency Contact Phone" required error={errors.emergencyContactPhone}><input value={p.emergencyContactPhone} onChange={upd('emergencyContactPhone')} placeholder="+91 90000 11111" /></Field>
      <div />
      <Field label="Insurance Provider"><input value={p.insuranceProvider} onChange={upd('insuranceProvider')} placeholder="Star Health" /></Field>
      <Field label="Policy Number"><input value={p.insurancePolicyNumber} onChange={upd('insurancePolicyNumber')} placeholder="SH-2024-88123" /></Field>
      <Field label="Policy Valid Till"><input type="date" value={p.insuranceValidTill} onChange={upd('insuranceValidTill')} /></Field>
      <div />
      <Field label="Registration Notes" full><textarea value={p.notes} onChange={upd('notes')} placeholder="Anything the clinical team should know…" /></Field>
    </div>
  );
}

export default function PatientRegistration() {
  const [tab, setTab] = useState('manual');
  const [p, setP] = useState(emptyPatient);
  const [errors, setErrors] = useState({});
  const [submitting, setSubmitting] = useState(false);
  const [mrn, setMrn] = useState(null);
  const [aiBusy, setAiBusy] = useState(false);
  const [idFile, setIdFile] = useState(null);
  const [idText, setIdText] = useState('');
  const [aiMode, setAiMode] = useState('image');
  const [dragOver, setDragOver] = useState(false);
  const fileRef = useRef(null);
  const toast = useToast();

  const submit = async (e) => {
    e.preventDefault();
    const errs = validatePatient(p);
    setErrors(errs);
    if (Object.keys(errs).length) {
      toast.error('Check the form', 'Some required fields are missing or invalid.');
      return;
    }
    setSubmitting(true);
    try {
      const res = await api.post('/api/patients', payloadFor(p));
      const newMrn = res.data?.mrn || res.data?.mrnNumber || res.data?.patient?.mrn || res.data?.id || '—';
      setMrn(newMrn);
      toast.success('Patient registered', `MRN ${newMrn} assigned.`);
      setP(emptyPatient());
      setErrors({});
    } catch (err) {
      toast.error('Registration failed', err.response?.data?.error || err.response?.data?.message || 'The backend rejected the submission or is unreachable.');
    } finally {
      setSubmitting(false);
    }
  };

  const extract = async () => {
    if (aiMode === 'image' && !idFile) {
      toast.error('No ID image', 'Upload a photo of an ID document first.');
      return;
    }
    if (aiMode === 'text' && idText.trim().length < 10) {
      toast.error('More text needed', 'Paste at least 10 characters of patient details.');
      return;
    }
    setAiBusy(true);
    try {
      let res;
      if (aiMode === 'image') {
        const fd = new FormData();
        fd.append('image', idFile);
        res = await api.post('/api/ai-registration/extract-from-image', fd, { timeout: 65000 });
      } else {
        res = await api.post('/api/ai-registration/extract-from-text', { text: idText }, { timeout: 65000 });
      }
      if (res.data?.source === 'None') {
        toast.error('AI extraction unavailable', res.data.message || 'Image extraction requires an OpenAI API key.');
        return;
      }
      const extracted = res.data?.prefill || res.data?.extracted || res.data?.patient || res.data;
      setP((prev) => applyExtracted(prev, extracted));
      setTab('manual');
      toast.success('Extraction complete', res.data?.message || 'Review and correct the pre-filled fields before submitting.');
    } catch (err) {
      const apiErr = err.response?.data?.error || err.response?.data?.message || err.response?.data?.title;
      toast.error('AI extraction failed', apiErr || 'The extraction service is unreachable.');
    } finally {
      setAiBusy(false);
    }
  };

  return (
    <div className="page">
      <PageHeader title="Patient Registration" sub="Register a new patient manually, or let AI extract details from an ID document." />

      {mrn != null ? (
        <div className="card card-pad" style={{ marginBottom: 18, borderColor: 'var(--teal-500)', background: 'var(--teal-50)', display: 'flex', alignItems: 'center', gap: 14 }}>
          <div className="kpi-icon teal"><Icon.Check /></div>
          <div style={{ flex: 1 }}>
            <b>Patient registered successfully.</b> Medical Record Number <b className="mono">{mrn}</b>
          </div>
          <Link to="/frontdesk/patients" className="btn btn-secondary btn-sm">View patients <Icon.ArrowRight /></Link>
        </div>
      ) : null}

      <div className="tabs">
        <button className={`tab${tab === 'manual' ? ' active' : ''}`} onClick={() => setTab('manual')}><Icon.Clipboard /> Manual</button>
        <button className={`tab${tab === 'ai' ? ' active' : ''}`} onClick={() => setTab('ai')}><Icon.Sparkle /> AI-Powered</button>
      </div>

      {tab === 'ai' ? (
        <div className="card card-pad">
          <div className="spread" style={{ marginBottom: 16 }}>
            <div>
              <h3 style={{ fontSize: 16 }}>Extract patient details with AI</h3>
              <p className="muted" style={{ marginTop: 4 }}>Upload an ID photo or paste raw details. AI pre-fills the form for review.</p>
            </div>
            <div className="filters">
              <button className={`btn btn-sm ${aiMode === 'image' ? 'btn-primary' : 'btn-secondary'}`} onClick={() => setAiMode('image')}><Icon.Upload /> ID Photo</button>
              <button className={`btn btn-sm ${aiMode === 'text' ? 'btn-primary' : 'btn-secondary'}`} onClick={() => setAiMode('text')}><Icon.FileText /> Paste Text</button>
            </div>
          </div>

          {aiMode === 'image' ? (
            <div
              className={`upload-zone${dragOver ? ' drag' : ''}`}
              onClick={() => fileRef.current?.click()}
              onDragOver={(e) => { e.preventDefault(); setDragOver(true); }}
              onDragLeave={() => setDragOver(false)}
              onDrop={(e) => { e.preventDefault(); setDragOver(false); if (e.dataTransfer.files[0]) setIdFile(e.dataTransfer.files[0]); }}
            >
              <input ref={fileRef} type="file" accept="image/*" hidden onChange={(e) => setIdFile(e.target.files[0] || null)} />
              <Icon.Upload />
              <div style={{ marginTop: 10, fontWeight: 600, color: 'var(--text-2)' }}>
                {idFile ? idFile.name : 'Drop an ID photo here, or click to browse'}
              </div>
              <div style={{ fontSize: 12.5, marginTop: 4 }}>{idFile ? `${(idFile.size / 1024).toFixed(0)} KB — ready to extract` : 'JPG, PNG up to ~5 MB'}</div>
            </div>
          ) : (
            <div className="field">
              <label>Patient details text</label>
              <textarea
                rows={6}
                value={idText}
                onChange={(e) => setIdText(e.target.value)}
                placeholder={'e.g.\nAarav Sharma, M, born 14-03-1990\n+91 98765 43210, aarav@example.com\nFlat 4B, MG Road, Pune 411001\nInsurance: Star Health, SH-2024-88123'}
              />
            </div>
          )}

          <div className="row" style={{ marginTop: 18 }}>
            <button className="btn btn-primary" onClick={extract} disabled={aiBusy}>
              {aiBusy ? <span className="spinner" /> : <Icon.Sparkle />}
              {aiBusy ? 'Extracting with AI…' : 'Extract with AI'}
            </button>
            <span className="muted">Fields are pre-filled for staff review — nothing is submitted automatically.</span>
          </div>
        </div>
      ) : (
        <form className="card card-pad" onSubmit={submit} noValidate>
          <h3 style={{ fontSize: 16, marginBottom: 18 }}>New patient details</h3>
          <PatientFields p={p} set={setP} errors={errors} />
          <div className="spread" style={{ marginTop: 22, paddingTop: 16, borderTop: '1px solid var(--border)' }}>
            <span className="muted"><span style={{ color: 'var(--danger)' }}>*</span> required fields</span>
            <div className="row">
              <button type="button" className="btn btn-ghost" onClick={() => { setP(emptyPatient()); setErrors({}); }}>Clear</button>
              <button type="submit" className="btn btn-primary" disabled={submitting}>
                {submitting ? <span className="spinner" /> : null}
                {submitting ? 'Registering…' : 'Register Patient'}
              </button>
            </div>
          </div>
        </form>
      )}
    </div>
  );
}
