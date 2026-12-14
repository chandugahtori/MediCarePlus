import { createContext, useCallback, useContext, useRef, useState } from 'react';
import { Icon } from './Icons';

const ToastCtx = createContext(null);
let idc = 0;

export function ToastProvider({ children }) {
  const [toasts, setToasts] = useState([]);
  const timers = useRef({});

  const dismiss = useCallback((id) => {
    setToasts((t) => t.filter((x) => x.id !== id));
    clearTimeout(timers.current[id]);
  }, []);

  const push = useCallback((type, title, message) => {
    const id = ++idc;
    setToasts((t) => [...t, { id, type, title, message }]);
    timers.current[id] = setTimeout(() => dismiss(id), 4600);
  }, [dismiss]);

  const api = {
    success: (title, msg) => push('success', title, msg),
    error: (title, msg) => push('error', title, msg),
    info: (title, msg) => push('info', title, msg),
  };

  return (
    <ToastCtx.Provider value={api}>
      {children}
      <div className="toast-stack">
        {toasts.map((t) => (
          <div key={t.id} className={`toast ${t.type}`} role="status">
            <span style={{ color: t.type === 'error' ? 'var(--danger)' : 'var(--success)', marginTop: 1 }}>
              {t.type === 'error' ? <Icon.X /> : <Icon.Check />}
            </span>
            <div style={{ flex: 1 }}>
              <div className="t-title">{t.title}</div>
              {t.message ? <div className="t-msg">{t.message}</div> : null}
            </div>
            <button className="icon-btn" onClick={() => dismiss(t.id)} aria-label="Dismiss"><Icon.X /></button>
          </div>
        ))}
      </div>
    </ToastCtx.Provider>
  );
}

export const useToast = () => useContext(ToastCtx);
