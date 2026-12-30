import { createContext, useCallback, useContext, useMemo, useState, type ReactNode } from 'react';
import { IconClose } from '../components/ui/Icons';

/** Botao dentro do aviso (ex.: "Desfazer"); clicar fecha o aviso. */
export interface ToastAction {
  label: string;
  onClick: () => void;
}

interface Toast {
  id: number;
  message: string;
  kind: 'default' | 'error';
  action?: ToastAction;
}

interface ToastContextValue {
  /** Com action, o aviso fica 8 s (tempo de achar o botao). */
  notify: (message: string, action?: ToastAction) => void;
  notifyError: (message: string) => void;
}

const ToastContext = createContext<ToastContextValue | null>(null);

// Quanto tempo cada aviso fica: o com acao precisa de tempo para a pessoa ler e clicar.
const DURATION = { default: 3500, action: 8000, error: 6000 };

export function ToastProvider({ children }: { children: ReactNode }) {
  const [toasts, setToasts] = useState<Toast[]>([]);

  const dismiss = useCallback((id: number) => {
    setToasts((current) => current.filter((toast) => toast.id !== id));
  }, []);

  const push = useCallback(
    (message: string, kind: Toast['kind'], action?: ToastAction) => {
      const id = Date.now() + Math.random();
      setToasts((current) => [...current, { id, message, kind, action }]);
      const duration = kind === 'error' ? DURATION.error : action ? DURATION.action : DURATION.default;
      window.setTimeout(() => dismiss(id), duration);
    },
    [dismiss]
  );

  const value = useMemo<ToastContextValue>(
    () => ({
      notify: (message: string, action?: ToastAction) => push(message, 'default', action),
      notifyError: (message: string) => push(message, 'error')
    }),
    [push]
  );

  return (
    <ToastContext.Provider value={value}>
      {children}
      <div className="toast-stack">
        {toasts.map((toast) => (
          <div
            key={toast.id}
            className={`toast${toast.kind === 'error' ? ' toast--error' : ''}`}
            role={toast.kind === 'error' ? 'alert' : 'status'}
          >
            <span>{toast.message}</span>
            {toast.action ? (
              <button
                type="button"
                className="toast__action"
                onClick={() => {
                  dismiss(toast.id);
                  toast.action?.onClick();
                }}
              >
                {toast.action.label}
              </button>
            ) : null}
            <button
              type="button"
              className={`toast__close${toast.action ? '' : ' ml-auto'}`}
              onClick={() => dismiss(toast.id)}
              aria-label="Fechar aviso"
            >
              <IconClose size={14} />
            </button>
          </div>
        ))}
      </div>
    </ToastContext.Provider>
  );
}

export function useToast() {
  const context = useContext(ToastContext);
  if (!context) throw new Error('useToast precisa estar dentro de ToastProvider.');
  return context;
}
