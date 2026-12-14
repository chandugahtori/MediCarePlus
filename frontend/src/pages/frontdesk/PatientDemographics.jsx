import { useCallback, useEffect, useState } from 'react';
import { useSearchParams } from 'react-router-dom';
import api from '../../api/client';
import { Icon } from '../../components/Icons';
import { Field, PageHeader, StatusPill, SkeletonTable, EmptyState, ErrorState, Drawer, ConfirmDialog } from '../../components/ui';
import { useToast } from '../../components/Toast';
import { fmtDate } from '../../utils/date';

function nameOf(p) { return p.fullName || `${p.firstName ?? ''} ${p.lastName ?? ''}`.trim() || p.name || '—'; }

export default function PatientDemographics() {
  const [params] = useSearchParams();
  const [q, setQ] = useState(params.get('search') || '');
  const [page, setPage] = useState(1);
  const [rows, setRows] = useState([]);
  const [totalPages, setTotalPages] = useState(1);
  const [loading, setLoading] = useState(true);
  const [err, setErr] = useState(false);
  const [reload, setReload] = useState(0);
  const [sel, setSel] = useState(null);
  const [editing, setEditing] = useState(false);
  const [form, setForm] = useState({});
  const [saving, setSaving] = useState(false);
  const [confirmToggle, setConfirmToggle] = useState(null);
  const toast = useToast();

  useEffect(() => {
    setQ(params.get('search') || '');
    setPage(1);
  }, [params]);

  const load = useCallback(() => {
    setLoading(true);
    setErr(false);
    const sp = new URLSearchParams();
    if (q.trim()) sp.set('search', q.trim());
    sp.set('page', page);
    api.get(`/api/patients?${sp.toString()}`)
      .then((r) => {
        const d = r.data || {};
        const list = d.items || d.patients || d.data || (Array.isArray(d) ? d : []);
        setRows(list);
        setTotalPages(d.totalPages || d.pages || Math.max(1, Math.ceil((d.totalCount ?? list.length) / 10)));
      })
      .catch(() => setErr(true))
      .finally(() => setLoading(false));
  }, [q, page]);

  useEffect(() => { const t = setTimeout(load, 250); return () => clearTimeout(t); }, [load, reload]);

  const openDetail = async (p) => {
    setSel(p);
    setEditing(false);
    try {
      const r = await api.get(`/api/patients/${p.id}`);
      setSel(r.data || p);
    } catch { /* keep row data */ }
  };

  const startEdit = () => {
    setForm({
      phone: sel.phone || sel.phoneNumber || '',
      email: sel.email || '',
      addressLine1: sel.address?.line1 || sel.addressLine1 || '',
      city: sel.address?.city || sel.city || '',
      state: sel.address?.state || sel.state || '',
      postalCode: sel.address?.postalCode || sel.postalCode || '',
    });
    setEditing(true);
  };

  const saveEdit = async () => {
    setSaving(true);
    try {
      const body = {
        phone: form.phone, email: form.email,
        address: {
          line1: form.addressLine1, city: form.city,
          state: form.state, postalCode: form.postalCode,
          country: sel.address?.country,
        },
      };
      await api.put(`/api/patients/${sel.id}`, body);
      toast.success('Patient updated', `${nameOf(sel)}'s demographics were saved.`);
      setSel((s) => ({ ...s, phone: form.phone, email: form.email, address: body.address }));
      setEditing(false);
      setReload((n) => n + 1);
    } catch (e) {
      toast.error('Update failed', e.response?.data?.message || 'Could not save changes.');
    } finally {
      setSaving(false);
    }
  };

  const toggleStatus = async () => {
    const target = confirmToggle;
    const next = (target.status || 'active').toLowerCase() === 'active' ? 'inactive' : 'active';
    try {
      await api.put(`/api/patients/${target.id}`, { status: next });
      toast.success('Status updated', `${nameOf(target)} is now ${next}.`);
      setRows((rs) => rs.map((r) => (r.id === target.id ? { ...r, status: next } : r)));
      if (sel?.id === target.id) setSel((s) => ({ ...s, status: next }));
      setReload((n) => n + 1);
    } catch (e) {
      toast.error('Status change failed', e.response?.data?.message || 'Could not toggle status.');
    } finally {
      setConfirmToggle(null);
    }
  };

  return (
    <div className="page">
      <PageHeader title="Patient Demographics" sub="Search, review and maintain the patient registry." />

      <div className="card">
        <div className="card-pad" style={{ paddingBottom: 14 }}>
          <div className="spread">
            <div className="search-input" style={{ minWidth: 320 }}>
              <Icon.Search />
              <input
                value={q}
                onChange={(e) => { setQ(e.target.value); setPage(1); }}
                placeholder="Search by name, MRN, phone…"
              />
            </div>
            <span className="muted">{loading ? 'Searching…' : `${rows.length} shown · page ${page} of ${totalPages}`}</span>
          </div>
        </div>

        {loading ? <SkeletonTable /> : err ? (
          <div style={{ paddingBottom: 8 }}><ErrorState message="Could not load the patient registry." onRetry={() => setReload((n) => n + 1)} /></div>
        ) : rows.length === 0 ? (
          <EmptyState title={q ? `No matches for “${q}”` : 'No patients registered yet'} icon={Icon.Users}
            action={!q ? null : <button className="btn btn-secondary btn-sm" onClick={() => setQ('')}>Clear search</button>} />
        ) : (
          <div className="table-wrap">
            <table className="tbl">
              <thead>
                <tr><th>Patient</th><th>MRN</th><th>Gender / Age</th><th>Phone</th><th>City</th><th>Registered</th><th>Status</th><th /></tr>
              </thead>
              <tbody>
                {rows.map((p) => (
                  <tr key={p.id} className="clickable" onClick={() => openDetail(p)}>
                    <td>
                      <div style={{ fontWeight: 600 }}>{nameOf(p)}</div>
                      <div className="muted">{p.email || '—'}</div>
                    </td>
                    <td className="mono">{p.mrn || p.mrnNumber || '—'}</td>
                    <td>{p.gender || '—'}</td>
                    <td>{p.phone || p.phoneNumber || '—'}</td>
                    <td>{p.address?.city || p.city || '—'}</td>
                    <td className="muted">{fmtDate(p.registeredAt || p.createdAt)}</td>
                    <td><StatusPill status={p.status || 'active'} /></td>
                    <td><Icon.ArrowRight style={{ color: 'var(--text-3)' }} /></td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}

        {!err && rows.length > 0 ? (
          <div className="card-pad pagination" style={{ paddingTop: 13, borderTop: '1px solid var(--border)', marginTop: 0 }}>
            <span>Page {page} of {totalPages}</span>
            <div className="page-btns">
              <button className="page-btn" disabled={page <= 1} onClick={() => setPage((n) => n - 1)}>‹</button>
              {Array.from({ length: Math.min(totalPages, 5) }).map((_, i) => {
                const n = Math.max(1, Math.min(totalPages - 4, page - 2)) + i;
                if (n > totalPages) return null;
                return <button key={n} className={`page-btn${n === page ? ' cur' : ''}`} onClick={() => setPage(n)}>{n}</button>;
              })}
              <button className="page-btn" disabled={page >= totalPages} onClick={() => setPage((n) => n + 1)}>›</button>
            </div>
          </div>
        ) : null}
      </div>

      {sel ? (
        <Drawer
          title={nameOf(sel)}
          onClose={() => setSel(null)}
          footer={
            editing ? (
              <>
                <button className="btn btn-secondary" onClick={() => setEditing(false)} disabled={saving}>Cancel</button>
                <button className="btn btn-primary" onClick={saveEdit} disabled={saving}>{saving ? <span className="spinner" /> : null}Save changes</button>
              </>
            ) : (
              <>
                <button className="btn btn-secondary" onClick={() => setConfirmToggle(sel)}>
                  {(sel.status || 'active').toLowerCase() === 'active' ? 'Deactivate' : 'Activate'}
                </button>
                <button className="btn btn-primary" onClick={startEdit}>Edit demographics</button>
              </>
            )
          }
        >
          <div className="spread" style={{ marginBottom: 16 }}>
            <div className="row">
              <div className="avatar" style={{ width: 44, height: 44, fontSize: 16 }}>
                {nameOf(sel).split(' ').map((w) => w[0]).slice(0, 2).join('')}
              </div>
              <div>
                <div style={{ fontWeight: 700, fontSize: 15.5 }}>{nameOf(sel)}</div>
                <div className="muted">MRN {sel.mrn || sel.mrnNumber || '—'}</div>
              </div>
            </div>
            <StatusPill status={sel.status || 'active'} />
          </div>

          {editing ? (
            <div className="form-grid" style={{ gridTemplateColumns: '1fr' }}>
              <Field label="Phone" required>
                <input value={form.phone} onChange={(e) => setForm((f) => ({ ...f, phone: e.target.value }))} />
              </Field>
              <Field label="Email">
                <input type="email" value={form.email} onChange={(e) => setForm((f) => ({ ...f, email: e.target.value }))} />
              </Field>
              <Field label="Address Line" required>
                <input value={form.addressLine1} onChange={(e) => setForm((f) => ({ ...f, addressLine1: e.target.value }))} />
              </Field>
              <div className="form-grid" style={{ gridTemplateColumns: '1fr 1fr' }}>
                <Field label="City" required><input value={form.city} onChange={(e) => setForm((f) => ({ ...f, city: e.target.value }))} /></Field>
                <Field label="State" required><input value={form.state} onChange={(e) => setForm((f) => ({ ...f, state: e.target.value }))} /></Field>
                <Field label="Postal Code" required><input value={form.postalCode} onChange={(e) => setForm((f) => ({ ...f, postalCode: e.target.value }))} /></Field>
              </div>
            </div>
          ) : (
            <div className="detail-rows">
              <div className="detail-row"><span className="k">Date of birth</span><span className="v">{fmtDate(sel.dateOfBirth || sel.dob)}</span></div>
              <div className="detail-row"><span className="k">Gender</span><span className="v">{sel.gender || '—'}</span></div>
              <div className="detail-row"><span className="k">Blood group</span><span className="v">{sel.bloodGroup || '—'}</span></div>
              <div className="detail-row"><span className="k">Phone</span><span className="v">{sel.phone || sel.phoneNumber || '—'}</span></div>
              <div className="detail-row"><span className="k">Email</span><span className="v">{sel.email || '—'}</span></div>
              <div className="detail-row"><span className="k">Address</span><span className="v" style={{ maxWidth: 230 }}>
                {[sel.address?.line1, sel.address?.city, sel.address?.state, sel.address?.postalCode].filter(Boolean).join(', ') || '—'}
              </span></div>
              <div className="detail-row"><span className="k">Emergency contact</span><span className="v">
                {sel.emergencyContact?.name ? `${sel.emergencyContact.name} (${sel.emergencyContact.relationship || '—'}) · ${sel.emergencyContact.phone || ''}` : '—'}
              </span></div>
              <div className="detail-row"><span className="k">Insurance</span><span className="v">
                {sel.insurance?.provider ? `${sel.insurance.provider} · ${sel.insurance.policyNumber || ''}` : '—'}
              </span></div>
              <div className="detail-row"><span className="k">Registered</span><span className="v">{fmtDate(sel.registeredAt || sel.createdAt)}</span></div>
            </div>
          )}
        </Drawer>
      ) : null}

      <ConfirmDialog
        open={!!confirmToggle}
        title={`${(confirmToggle?.status || 'active').toLowerCase() === 'active' ? 'Deactivate' : 'Activate'} patient?`}
        message={`${nameOf(confirmToggle || {})} will be ${((confirmToggle?.status || 'active').toLowerCase() === 'active') ? 'marked inactive and hidden from active lists' : 'restored to active status'}.`}
        confirmLabel={((confirmToggle?.status || 'active').toLowerCase() === 'active') ? 'Deactivate' : 'Activate'}
        danger={(confirmToggle?.status || 'active').toLowerCase() === 'active'}
        onCancel={() => setConfirmToggle(null)}
        onConfirm={toggleStatus}
      />
    </div>
  );
}
