import { createContext, useContext, useState, useCallback } from 'react';
import type { ReactNode } from 'react';
import { StackedToasts } from '../components/common/StackedToasts';
import type { ToastItem } from '../components/common/StackedToasts';

export type ToastType = 'success' | 'error' | 'warning' | 'info';

export interface ToastMessage {
  id: string;
  type: ToastType;
  title?: string;
  message: string;
  onUndo?: () => void;
  undoneMessage?: string;
}

interface ToastContextType {
  toast: (message: string, type?: ToastType, title?: string, onUndo?: () => void) => void;
  success: (message: string, title?: string, onUndo?: () => void) => void;
  error: (message: string, title?: string) => void;
  warning: (message: string, title?: string) => void;
  info: (message: string, title?: string) => void;
}

const ToastContext = createContext<ToastContextType | undefined>(undefined);

export function ToastProvider({ children }: { children: ReactNode }) {
  const [toasts, setToasts] = useState<ToastMessage[]>([]);

  const removeToast = useCallback((id: string) => {
    setToasts((prev) => prev.filter((t) => t.id !== id));
  }, []);

  const addToast = useCallback(
    (message: string, type: ToastType = 'info', title?: string, onUndo?: () => void) => {
      const id = `${Date.now()}-${Math.random().toString(36).substring(2, 9)}`;
      const fullMessage = title ? `${title}: ${message}` : message;
      const newToast: ToastMessage = {
        id,
        type,
        title,
        message: fullMessage,
        onUndo,
        undoneMessage: onUndo ? 'Đã hoàn tác' : undefined,
      };
      setToasts((prev) => [...prev, newToast]);
    },
    []
  );

  const success = useCallback(
    (message: string, title?: string, onUndo?: () => void) => addToast(message, 'success', title, onUndo),
    [addToast]
  );
  const error = useCallback((message: string, title?: string) => addToast(message, 'error', title), [addToast]);
  const warning = useCallback((message: string, title?: string) => addToast(message, 'warning', title), [addToast]);
  const info = useCallback((message: string, title?: string) => addToast(message, 'info', title), [addToast]);

  const toastItems: ToastItem[] = toasts.map((t) => ({
    id: t.id,
    message: t.message,
    type: t.type,
    onUndo: t.onUndo,
    undoneMessage: t.undoneMessage,
    duration: t.type === 'error' ? 6000 : 4500,
  }));

  return (
    <ToastContext.Provider value={{ toast: addToast, success, error, warning, info }}>
      {children}
      {toasts.length > 0 && <StackedToasts toasts={toastItems} onDismiss={removeToast} />}
    </ToastContext.Provider>
  );
}

export function useToast(): ToastContextType {
  const context = useContext(ToastContext);
  if (!context) {
    throw new Error('useToast must be used within a ToastProvider');
  }
  return context;
}
