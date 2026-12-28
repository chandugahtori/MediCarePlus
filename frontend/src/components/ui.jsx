import { useEffect } from 'react';
import { Icon } from './Icons';

export function StatusPill({ status }) {
  const s = String(status || '').toLowerCase();
  const map = {
    active: ['green', 'Active'], completed: ['green', 'Completed'], approved: ['green', 'Approved'],
    present: ['green', 'Present'], p: ['green', 'Present'],
    inactive: ['gray', 'Inactive'], draft: ['gray', 'Draft'], wo: ['gray', 'Weekly Off'], ho: ['blue', 'Holiday'],
    pending: ['amber', 'Pending'], halfday: ['amber', 'Half Day'], h: ['amber', 'Half Day'],
    submitted: ['blue', 'Submitted'], 'under review': ['blue', 'Under Review'], onleave: ['blue', 'On Leave'], l: ['blue', 'Paid Leave'],
    rejected: ['red', 'Rejected'], cancelled: ['red', 'Cancelled'], absent: ['red', 'Absent'], a: ['red', 'Absent (LOP)'],
    'on-hold': ['amber', 'On Hold'], scheduled: ['teal', 'Scheduled'],
  };
  const [cls, label] = map[s] || ['gray', status || '—'];
  return <span className={`pill pill-${cls}`}>{label}</span>;
}

export function Skeleton({ lines = 3, style }) {
  return (
    <div style={style}>
      {Array.from({ length: lines }).map((_, i) => (
        <div key={i} className="skeleton sk-line" style={{ width: `${90 - i * 12}%` }} />
      ))}
    </div>
  );
}

export function SkeletonCard() {
  return <div className="skeleton" style={{ height: 92, borderRadius: 14 }} />;
}

export function SkeletonTable({ rows = 4, cols = 5 }) {
  return (
    <div className="card card-pad">
      <div className="skeleton sk-line" style={{ width: '30%', height: 16, marginBottom: 18 }} />
      {Array.from({ length: rows }).map((_, r) => (
        <div key={r} style={{ display: 'flex', gap: 14, marginBottom: 14 }}>
          {Array.from({ length: cols }).map((_, c) => (
            <div key={c} className="skeleton" style={{ height: 13, flex: 1, opacity: 1 - r * 0.15 }} />
          ))}
        </div>
      ))}
    </div>
  );
}

export function EmptyState({ icon: Ico = Icon.Inbox, title = 'Nothing here yet', children, action }) {
  return (
    <div className="empty">
      <div className="empty-icon"><Ico /></div>
      <div className="empty-title">{title}</div>
      {children ? <p>{children}</p> : null}
      {action ? <div style={{ marginTop: 14 }}>{action}</div> : null}
    </div>
  );
}

export function ErrorState({ message = 'Could not load data.', onRetry }) {
  return (
    <EmptyState title="Something went wrong" action={
      onRetry ? <button className="btn btn-secondary btn-sm" onClick={onRetry}>Retry</button> : null
    }>
      {message} The backend may not be reachable.
    </EmptyState>
  );
}

export function Modal({ title, onClose, children, footer, large }) {
  useEffect(() => {
    const h = (e) => e.key === 'Escape' && onClose && onClose();
    window.addEventListener('keydown', h);
    return () => window.removeEventListener('keydown', h);
  }, [onClose]);
  return (
    <div className="overlay" onMouseDown={(e) => e.target === e.currentTarget && onClose && onClose()}>
      <div className={`modal${large ? ' modal-lg' : ''}`} role="dialog" aria-modal="true">
        <div className="modal-head">
          <h3 style={{ fontSize: 16 }}>{title}</h3>
          <button className="icon-btn" onClick={onClose} aria-label="Close"><Icon.X /></button>
        </div>
        <div className="modal-body">{children}</div>
        {footer ? <div className="modal-foot">{footer}</div> : null}
      </div>
    </div>
  );
}

export function Drawer({ title, onClose, children, footer }) {
  return (
    <>
      <div className="drawer-overlay" onMouseDown={onClose} />
      <div className="drawer" role="dialog" aria-modal="true">
        <div className="drawer-head">
          <h3 style={{ fontSize: 16 }}>{title}</h3>
          <button className="icon-btn" onClick={onClose} aria-label="Close"><Icon.X /></button>
        </div>
        <div className="drawer-body">{children}</div>
        {footer ? <div className="modal-foot">{footer}</div> : null}
      </div>
    </>
  );
}

export function ConfirmDialog({ open, title, message, confirmLabel = 'Confirm', danger, onConfirm, onCancel, busy }) {
  if (!open) return null;
  return (
    <Modal title={title} onClose={onCancel} footer={
      <>
        <button className="btn btn-secondary" onClick={onCancel} disabled={busy}>Cancel</button>
        <button className={`btn ${danger ? 'btn-danger' : 'btn-primary'}`} onClick={onConfirm} disabled={busy}>
          {busy ? <span className="spinner" /> : confirmLabel}
        </button>
      </>
    }>
      <p style={{ color: 'var(--text-2)', fontSize: 14 }}>{message}</p>
    </Modal>
  );
}

export function Field({ label, required, error, children, full }) {
  return (
    <div className={`field${error ? ' invalid' : ''}${full ? ' full' : ''}`}>
      <label>{label}{required ? <span className="req"> *</span> : null}</label>
      {children}
      {error ? <div className="err">{error}</div> : null}
    </div>
  );
}

export function PageHeader({ title, sub, actions }) {
  return (
    <div className="page-header">
      <div>
        <h1 className="page-title">{title}</h1>
        {sub ? <p className="page-sub">{sub}</p> : null}
      </div>
      {actions ? <div className="row">{actions}</div> : null}
    </div>
  );
}
