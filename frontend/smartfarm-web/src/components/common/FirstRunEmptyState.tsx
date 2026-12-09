/*
Lucian UX/UI Prompt #440 · MIT License (c) 2026 Seokwoooo · https://lucianlabs.dev/uxui-prompt/#440
Adapted for SmartFarm Mini (Theme: White surface & Green Primary)
*/

import React, { useState } from 'react';
import styles from './FirstRunEmptyState.module.css';

interface FirstRunEmptyStateProps {
  title?: string;
  successTitle?: string;
  createLabel?: string;
  createAnotherLabel?: string;
  onCreate: () => void;
}

export const FirstRunEmptyState: React.FC<FirstRunEmptyStateProps> = ({
  title = 'Chưa có thiết bị nào được đăng ký',
  successTitle = 'Đang sẵn sàng kết nối thiết bị...',
  createLabel = 'Thêm thiết bị đầu tiên',
  createAnotherLabel = 'Thêm thiết bị khác',
  onCreate,
}) => {
  const [done, setDone] = useState(false);

  const handleCreate = () => {
    setDone(true);
    setTimeout(() => {
      onCreate();
    }, 600);
  };

  return (
    <div className={`${styles.u440} ${done ? styles['is-done'] : ''}`}>
      <div className={styles['u440-ill']} aria-hidden="true">
        <svg className={styles['u440-il']} viewBox="0 0 160 120">
          <ellipse className={styles.sh} cx="80" cy="116" rx="50" ry="5" />
          <path className={styles.sp} d="M138 22l1.8 4.4 4.4 1.8-4.4 1.8-1.8 4.4-1.8-4.4-4.4-1.8 4.4-1.8z" />
          <path className={styles.sp} d="M20 40l1.4 3.4 3.4 1.4-3.4 1.4-1.4 3.4-1.4-3.4-3.4-1.4 3.4-1.4z" />
          <path className={styles.sp} d="M128 70l1 2.5 2.5 1-2.5 1-1 2.5-1-2.5-2.5-1 2.5-1z" />
          <g className={styles.fol}>
            <path
              className={styles.bk}
              d="M28 34a8 8 0 0 1 8-8h22a6 6 0 0 1 4.6 2.2l4.6 5.8H124a8 8 0 0 1 8 8v58a8 8 0 0 1-8 8H36a8 8 0 0 1-8-8z"
            />
            <g className={styles.doc}>
              <rect className={styles.p} x="50" y="24" width="60" height="58" rx="6" />
              <rect className={styles.hd} x="57" y="31" width="20" height="5" rx="2.5" />
              <rect className={styles.ln} x="57" y="42" width="44" height="3.5" rx="1.75" />
              <rect className={styles.ln} x="57" y="50" width="36" height="3.5" rx="1.75" />
            </g>
            <path
              className={styles.fr}
              d="M22 56a8 8 0 0 1 8-8h100a8 8 0 0 1 8 8.6l-4.4 44a8 8 0 0 1-8 7.4H34.4a8 8 0 0 1-8-7.4z"
            />
            <path className={styles.fh} d="M30 48h100a8 8 0 0 1 8 8.6l-.3 3H22.1l-.1-3.6A8 8 0 0 1 30 48z" />
          </g>
        </svg>
        <span className={styles['u440-burst']}>
          <i style={{ '--a': '-60deg', '--c': '#f59e0b' } as React.CSSProperties} />
          <i style={{ '--a': '-25deg', '--c': '#10b981' } as React.CSSProperties} />
          <i style={{ '--a': '10deg', '--c': '#3b82f6' } as React.CSSProperties} />
          <i style={{ '--a': '45deg', '--c': '#f59e0b' } as React.CSSProperties} />
          <i style={{ '--a': '-95deg', '--c': '#216348' } as React.CSSProperties} />
          <i style={{ '--a': '80deg', '--c': '#10b981' } as React.CSSProperties} />
        </span>
      </div>

      <div className={styles['u440-h']}>
        <b aria-hidden={done}>{title}</b>
        <b aria-hidden={!done}>{successTitle}</b>
      </div>

      <button type="button" className={styles['u440-go']} onClick={handleCreate}>
        <svg viewBox="0 0 24 24" aria-hidden="true">
          <path d="M12 5v14M5 12h14" />
        </svg>
        <span>{done ? createAnotherLabel : createLabel}</span>
      </button>

      <p className={styles['u440-live']} role="status">
        {done ? successTitle : title}
      </p>
    </div>
  );
};
