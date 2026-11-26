/*
Lucian UX/UI Prompt #408 · MIT License (c) 2026 Seokwoooo · https://lucianlabs.dev/uxui-prompt/#408
Adapted for SmartFarm Mini (Theme: White surface & Green Primary)
*/

import React, { useState, useRef, useEffect } from 'react';
import { Link } from 'react-router-dom';
import styles from './AccountMenu.module.css';

interface AccountMenuProps {
  user?: {
    displayName?: string | null;
    userName?: string;
    email?: string;
    role?: string;
  } | null;
  onLogout: () => void;
  labels?: {
    profile?: string;
    settings?: string;
    logout?: string;
    adminRole?: string;
    userRole?: string;
  };
}

export const AccountMenu: React.FC<AccountMenuProps> = ({
  user,
  onLogout,
  labels = {
    profile: 'Hồ sơ cá nhân',
    settings: 'Cài đặt hệ thống',
    logout: 'Đăng xuất',
    adminRole: 'Quản trị viên',
    userRole: 'Người dùng',
  },
}) => {
  const [isOpen, setIsOpen] = useState(false);
  const rootRef = useRef<HTMLDivElement>(null);

  const displayName = user?.displayName || user?.userName || 'Người dùng';
  const email = user?.email || 'user@smartfarm.local';
  const role = user?.role === 'Admin' ? labels.adminRole : labels.userRole;
  const initialChar = (displayName[0] || 'U').toUpperCase();

  useEffect(() => {
    const handleOutside = (e: MouseEvent) => {
      if (rootRef.current && !rootRef.current.contains(e.target as Node)) {
        setIsOpen(false);
      }
    };
    const handleKeyDown = (e: KeyboardEvent) => {
      if (e.key === 'Escape' && isOpen) {
        setIsOpen(false);
      }
    };

    if (isOpen) {
      document.addEventListener('mousedown', handleOutside);
      window.addEventListener('keydown', handleKeyDown);
    }
    return () => {
      document.removeEventListener('mousedown', handleOutside);
      window.removeEventListener('keydown', handleKeyDown);
    };
  }, [isOpen]);

  return (
    <div className={`${styles.u408} ${isOpen ? styles['is-open'] : ''}`} ref={rootRef}>
      <div className={styles['u408-w']}>
        <button
          type="button"
          className={styles['u408-av']}
          aria-label="Mở menu tài khoản"
          aria-haspopup="menu"
          aria-expanded={isOpen}
          onClick={() => setIsOpen((prev) => !prev)}
        >
          <span className={styles.avatarInitial}>{initialChar}</span>
        </button>
        <span className={styles['u408-dot']} aria-hidden="true" />

        <div className={styles['u408-m']} role="menu" aria-label="Menu tài khoản">
          <div className={styles['u408-hd']} style={{ '--i': 0 } as React.CSSProperties}>
            <b>{displayName}</b>
            <span>{email}</span>
            <small className={styles.roleBadge}>{role}</small>
          </div>

          <Link
            to="/profile"
            onClick={() => setIsOpen(false)}
            className={styles['u408-it']}
            role="menuitem"
            style={{ '--i': 1 } as React.CSSProperties}
          >
            <svg viewBox="0 0 18 18" aria-hidden="true">
              <circle cx="9" cy="6.2" r="3.2" />
              <path d="M3 16c.6-3.2 3-5 6-5s5.4 1.8 6 5" />
            </svg>
            <span>{labels.profile}</span>
          </Link>

          <Link
            to="/settings"
            onClick={() => setIsOpen(false)}
            className={styles['u408-it']}
            role="menuitem"
            style={{ '--i': 2 } as React.CSSProperties}
          >
            <svg viewBox="0 0 18 18" aria-hidden="true">
              <circle cx="9" cy="9" r="2.4" />
              <path d="M9 1.8v2M9 14.2v2M1.8 9h2M14.2 9h2M3.9 3.9l1.4 1.4M12.7 12.7l1.4 1.4M3.9 14.1l1.4-1.4M12.7 5.3l1.4-1.4" />
            </svg>
            <span>{labels.settings}</span>
          </Link>

          <div className={styles['u408-hr']} role="separator" style={{ '--i': 3 } as React.CSSProperties} />

          <button
            type="button"
            className={`${styles['u408-it']} ${styles['is-out']}`}
            role="menuitem"
            style={{ '--i': 4 } as React.CSSProperties}
            onClick={() => {
              setIsOpen(false);
              onLogout();
            }}
          >
            <svg viewBox="0 0 18 18" aria-hidden="true">
              <path d="M7 3H4.5A1.5 1.5 0 0 0 3 4.5v9A1.5 1.5 0 0 0 4.5 15H7" />
              <path d="M11.5 12.5 15 9l-3.5-3.5M15 9H7.5" />
            </svg>
            <span>{labels.logout}</span>
          </button>
        </div>
      </div>
    </div>
  );
};
