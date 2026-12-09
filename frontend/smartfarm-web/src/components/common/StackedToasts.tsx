/*
Lucian UX/UI Prompt #435 · MIT License (c) 2026 Seokwoooo · https://lucianlabs.dev/uxui-prompt/#435
Adapted for SmartFarm Mini
*/

import React, { useState, useEffect, useRef } from 'react';
import styles from './StackedToasts.module.css';

export interface ToastItem {
  id: string;
  message: string;
  type?: 'success' | 'error' | 'warning' | 'info';
  onUndo?: () => void;
  undoneMessage?: string;
  duration?: number;
}

interface InternalToast extends ToastItem {
  undone: boolean;
  left: number;
  t0: number;
  timerId?: ReturnType<typeof setTimeout>;
  dx: number;
}

interface StackedToastsProps {
  toasts: ToastItem[];
  onDismiss: (id: string) => void;
}

const H = 56;
const GAP = 8;
const MAX = 3;

export const StackedToasts: React.FC<StackedToastsProps> = ({ toasts, onDismiss }) => {
  const [items, setItems] = useState<InternalToast[]>([]);
  const [isHovered, setIsHovered] = useState(false);
  const containerRef = useRef<HTMLDivElement>(null);

  // Sync prop toasts to internal state
  useEffect(() => {
    setItems((prev) => {
      const existingMap = new Map(prev.map((t) => [t.id, t]));
      return toasts.slice(-MAX).map((t) => {
        const existing = existingMap.get(t.id);
        if (existing) return existing;
        return {
          ...t,
          undone: false,
          left: t.duration || 4500,
          t0: Date.now(),
          dx: 0,
        };
      });
    });
  }, [toasts]);

  // Handle countdown timer & pause on hover
  useEffect(() => {
    if (isHovered) {
      // Pause timers
      items.forEach((item) => {
        if (item.timerId) clearTimeout(item.timerId);
      });
      return;
    }

    const timerIds: ReturnType<typeof setTimeout>[] = [];
    items.forEach((item) => {
      if (item.timerId) clearTimeout(item.timerId);
      const remaining = Math.max(500, item.left - (Date.now() - item.t0));
      const tid = setTimeout(() => {
        onDismiss(item.id);
      }, remaining);
      item.timerId = tid;
      timerIds.push(tid);
    });

    return () => {
      timerIds.forEach(clearTimeout);
    };
  }, [items, isHovered, onDismiss]);

  const handleUndo = (item: InternalToast) => {
    if (item.undone) return;
    item.undone = true;
    if (item.onUndo) item.onUndo();
    if (item.timerId) clearTimeout(item.timerId);
    item.left = 2200;
    item.t0 = Date.now();
    setItems([...items]);
    setTimeout(() => {
      onDismiss(item.id);
    }, 2200);
  };

  const n = items.length;
  const stackHeight = isHovered && n > 1 ? n * H + (n - 1) * GAP : H + 16;

  return (
    <div
      ref={containerRef}
      className={styles.u435Region}
      onPointerEnter={() => setIsHovered(true)}
      onPointerLeave={() => setIsHovered(false)}
      role="region"
      aria-label="Thông báo hệ thống"
    >
      <div
        className={`${styles.u435Stack} ${isHovered ? styles.isPaused : ''}`}
        style={{ height: `${stackHeight}px` }}
      >
        {items.map((item, idx) => {
          const i = n - 1 - idx;
          const y = isHovered ? -i * (H + GAP) : -i * 11;
          const s = isHovered ? 1 : 1 - i * 0.055;
          const isBack = !isHovered && i > 0;

          return (
            <div
              key={item.id}
              className={`${styles.u435Toast} ${item.undone ? styles.isUndo : ''} ${
                isBack ? styles.isBack : ''
              }`}
              style={
                {
                  '--y': `${y}px`,
                  '--s': s.toFixed(3),
                  '--o': i < MAX ? 1 : 0,
                  zIndex: 20 - i,
                } as React.CSSProperties
              }
              role="status"
            >
              <span className={styles.u435Icon} aria-hidden="true">
                <span className={styles.ok}>
                  <svg viewBox="0 0 24 24">
                    <path d="m6 12.5 4 4 8-9" />
                  </svg>
                </span>
                <span className={styles.bk}>
                  <svg viewBox="0 0 24 24">
                    <path d="M9 14 4.5 9.5 9 5" />
                    <path d="M4.5 9.5h9a5.5 5.5 0 0 1 0 11H11" />
                  </svg>
                </span>
              </span>

              <span className={styles.u435Text}>
                <b>{item.message}</b>
                <b aria-hidden="true">{item.undoneMessage || 'Đã hoàn tác'}</b>
              </span>

              {item.onUndo && (
                <button
                  type="button"
                  className={styles.u435UndoBtn}
                  onClick={() => handleUndo(item)}
                >
                  Hoàn tác
                </button>
              )}

              <button
                type="button"
                className={styles.u435CloseBtn}
                onClick={() => onDismiss(item.id)}
                aria-label="Đóng thông báo"
              >
                <svg viewBox="0 0 24 24" aria-hidden="true">
                  <path d="M6 6l12 12M18 6 6 18" />
                </svg>
              </button>

              <span className={styles.u435ProgressBar} aria-hidden="true">
                <i style={{ animationDuration: `${item.left}ms` }} />
              </span>
            </div>
          );
        })}
      </div>
    </div>
  );
};

export default StackedToasts;
