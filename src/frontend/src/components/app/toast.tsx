import {
  createContext,
  use,
  useCallback,
  useEffect,
  useMemo,
  useState,
  type ReactNode,
} from 'react';
import { cn } from '@/lib/cn';

type ToastKind = 'info' | 'success' | 'error';
interface Toast {
  id: number;
  kind: ToastKind;
  message: string;
}

interface ToastApi {
  show: (message: string, kind?: ToastKind) => void;
}

const ToastContext = createContext<ToastApi | null>(null);

let nextId = 1;

// Set by the mounted provider so code outside React (the query client) can raise a toast.
let mountedShow: ToastApi['show'] | null = null;

// eslint-disable-next-line react-refresh/only-export-components
export function showToast(message: string, kind?: ToastKind): void {
  mountedShow?.(message, kind);
}

export function ToastProvider({ children }: { children: ReactNode }) {
  const [toasts, setToasts] = useState<Toast[]>([]);

  const show = useCallback((message: string, kind: ToastKind = 'info') => {
    const id = nextId++;
    // One copy of a message on screen: an outage fails every refetch with the same text.
    setToasts((t) =>
      t.some((x) => x.kind === kind && x.message === message) ? t : [...t, { id, kind, message }],
    );
    setTimeout(() => setToasts((t) => t.filter((x) => x.id !== id)), 4000);
  }, []);

  const api = useMemo(() => ({ show }), [show]);

  useEffect(() => {
    mountedShow = show;
    return () => {
      mountedShow = null;
    };
  }, [show]);

  return (
    <ToastContext value={api}>
      {children}
      <div
        role="status"
        aria-live="polite"
        className="fixed bottom-4 right-4 z-50 flex flex-col gap-2"
      >
        {toasts.map((t) => (
          <div
            key={t.id}
            className={cn(
              'rounded-input px-4 py-2 text-[13px] shadow-pop',
              t.kind === 'error' && 'bg-danger-bg text-danger',
              t.kind === 'success' && 'bg-ok-bg text-ok',
              t.kind === 'info' && 'bg-sf text-tx2 border border-bd1',
            )}
          >
            {t.message}
          </div>
        ))}
      </div>
    </ToastContext>
  );
}

// eslint-disable-next-line react-refresh/only-export-components
export function useToast(): ToastApi {
  const ctx = use(ToastContext);
  if (!ctx) return { show: () => {} };
  return ctx;
}
