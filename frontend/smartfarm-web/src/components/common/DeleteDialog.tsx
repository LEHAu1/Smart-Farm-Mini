/*
Lucian UX/UI Prompt #436 · MIT License (c) 2026 Seokwoooo · https://lucianlabs.dev/uxui-prompt/#436
Adapted for SmartFarm Mini
*/

import React, { useState, useEffect, useRef } from 'react';
import styles from './DeleteDialog.module.css';

export interface DeleteDialogProps {
  isOpen: boolean;
  title?: string;
  description?: string;
  confirmLabel?: string;
  cancelLabel?: string;
  onConfirm: () => void | Promise<void>;
  onCancel: () => void;
}

export const DeleteDialog: React.FC<DeleteDialogProps> = ({
  isOpen,
  title = 'Xác nhận xóa?',
  description = 'Hành động này sẽ xóa dữ liệu vĩnh viễn và không thể khôi phục.',
  confirmLabel = 'Xóa vĩnh viễn',
  cancelLabel = 'Hủy bỏ',
  onConfirm,
  onCancel,
}) => {
  const [animState, setAnimState] = useState<'idle' | 'del' | 'gone' | 'pre'>('idle');
  const [busy, setBusy] = useState(false);
  const cancelBtnRef = useRef<HTMLButtonElement>(null);
  const okBtnRef = useRef<HTMLButtonElement>(null);
  const dialogRef = useRef<HTMLDivElement>(null);

  useEffect(() => {
    if (isOpen) {
      setAnimState('idle');
      setBusy(false);
      setTimeout(() => {
        cancelBtnRef.current?.focus();
      }, 50);
    }
  }, [isOpen]);

  useEffect(() => {
    const handleKeyDown = (e: KeyboardEvent) => {
      if (!isOpen || busy) return;
      if (e.key === 'Escape') {
        e.preventDefault();
        onCancel();
      } else if (e.key === 'Tab') {
        const active = document.activeElement;
        if (e.shiftKey && active === cancelBtnRef.current) {
          e.preventDefault();
          okBtnRef.current?.focus();
        } else if (!e.shiftKey && active === okBtnRef.current) {
          e.preventDefault();
          cancelBtnRef.current?.focus();
        }
      }
    };

    window.addEventListener('keydown', handleKeyDown);
    return () => window.removeEventListener('keydown', handleKeyDown);
  }, [isOpen, busy, onCancel]);

  if (!isOpen && animState === 'idle') return null;

  const handleCancel = () => {
    if (busy) return;
    setBusy(true);
    setAnimState('gone');
    setTimeout(() => {
      setBusy(false);
      onCancel();
    }, 300);
  };

  const handleConfirm = async () => {
    if (busy) return;
    setBusy(true);
    setAnimState('del');

    setTimeout(async () => {
      try {
        await onConfirm();
      } finally {
        setAnimState('gone');
        setTimeout(() => {
          setBusy(false);
          onCancel();
        }, 300);
      }
    }, 1100);
  };

  return (
    <div className={styles.overlay} onClick={(e) => e.target === e.currentTarget && handleCancel()}>
      <div
        className={`${styles.u436} ${animState === 'del' ? styles['is-del'] : ''} ${
          animState === 'gone' ? styles['is-gone'] : ''
        } ${animState === 'pre' ? styles['is-pre'] : ''}`}
      >
        <div className={styles['u436-d']} role="alertdialog" aria-modal="true" ref={dialogRef}>
          <div className={styles['u436-ic']} aria-hidden="true">
            <svg viewBox="0 0 32 32">
              <defs>
                <clipPath id="u436-trash-clip">
                  <rect x="-10" y="-30" width="52" height="40.5" />
                </clipPath>
              </defs>
              <g clipPath="url(#u436-trash-clip)">
                <g className={styles.doc}>
                  <path d="M12.5 -1.5h5l3 3v8h-8z" />
                  <path d="M14.5 3.5h3.5M14.5 6h3.5" strokeWidth="1.2" />
                </g>
              </g>
              <g className={styles.lid}>
                <path d="M5.5 9.5h21" />
                <path d="M12.5 9V7a1.5 1.5 0 0 1 1.5-1.5h4A1.5 1.5 0 0 1 19.5 7v2" />
              </g>
              <g className={styles.bd}>
                <path d="M8 10.5l1.3 14.6a2.4 2.4 0 0 0 2.4 2.2h8.6a2.4 2.4 0 0 0 2.4-2.2L24 10.5" />
                <path d="M13.5 15v7.5M18.5 15v7.5" />
              </g>
            </svg>
          </div>

          <h3>{title}</h3>
          <p>{description}</p>

          <div className={styles['u436-bs']}>
            <button
              type="button"
              className={styles['u436-no']}
              onClick={handleCancel}
              disabled={busy}
              ref={cancelBtnRef}
            >
              {cancelLabel}
            </button>
            <button
              type="button"
              className={styles['u436-ok']}
              onClick={handleConfirm}
              disabled={busy}
              ref={okBtnRef}
            >
              {confirmLabel}
            </button>
          </div>
        </div>
      </div>
    </div>
  );
};
