/*
Lucian UX/UI Prompt #431 · MIT License (c) 2026 Seokwoooo · https://lucianlabs.dev/uxui-prompt/#431
Adapted for SmartFarm Mini
*/

import React, { useState, useEffect, useRef } from 'react';
import styles from './CalendarDatePicker.module.css';

interface CalendarDatePickerProps {
  value?: string; // YYYY-MM-DD
  onChange: (dateStr: string) => void;
  label?: string;
  allowPast?: boolean;
}

const MON = [
  'Tháng 1',
  'Tháng 2',
  'Tháng 3',
  'Tháng 4',
  'Tháng 5',
  'Tháng 6',
  'Tháng 7',
  'Tháng 8',
  'Tháng 9',
  'Tháng 10',
  'Tháng 11',
  'Tháng 12',
];
const WD = ['CN', 'T2', 'T3', 'T4', 'T5', 'T6', 'T7'];

export const CalendarDatePicker: React.FC<CalendarDatePickerProps> = ({
  value,
  onChange,
  label,
}) => {
  const [isOpen, setIsOpen] = useState(false);
  const now = new Date();
  const initialDate = value ? new Date(value) : now;
  const [view, setView] = useState<Date>(new Date(initialDate.getFullYear(), initialDate.getMonth(), 1));
  const [selected, setSelected] = useState<Date | null>(value ? new Date(value) : null);
  const [slideDir, setSlideDir] = useState<number>(0);
  const containerRef = useRef<HTMLDivElement>(null);

  useEffect(() => {
    if (value) {
      const d = new Date(value);
      setSelected(d);
      setView(new Date(d.getFullYear(), d.getMonth(), 1));
    }
  }, [value]);

  useEffect(() => {
    const handleOutside = (e: MouseEvent) => {
      if (containerRef.current && !containerRef.current.contains(e.target as Node)) {
        setIsOpen(false);
      }
    };
    if (isOpen) {
      document.addEventListener('mousedown', handleOutside);
    }
    return () => document.removeEventListener('mousedown', handleOutside);
  }, [isOpen]);

  const y = view.getFullYear();
  const m = view.getMonth();
  const firstDay = new Date(y, m, 1).getDay();
  const daysInMonth = new Date(y, m + 1, 0).getDate();

  const handlePick = (day: number) => {
    const picked = new Date(y, m, day);
    setSelected(picked);
    const monthStr = String(m + 1).padStart(2, '0');
    const dayStr = String(day).padStart(2, '0');
    onChange(`${y}-${monthStr}-${dayStr}`);
    setIsOpen(false);
  };

  const handleShift = (delta: number) => {
    setSlideDir(delta);
    setView(new Date(y, m + delta, 1));
  };

  const formattedDisplay = selected
    ? `${String(selected.getDate()).padStart(2, '0')}/${String(selected.getMonth() + 1).padStart(2, '0')}/${selected.getFullYear()}`
    : '--/--/----';

  return (
    <div className={styles.wrapper} ref={containerRef}>
      {label && <label className={styles.label}>{label}</label>}
      <button
        type="button"
        className={styles.trigger}
        onClick={() => setIsOpen((prev) => !prev)}
        aria-haspopup="dialog"
        aria-expanded={isOpen}
      >
        <svg viewBox="0 0 24 24" className={styles.calendarIcon} aria-hidden="true">
          <rect x="3" y="4" width="18" height="18" rx="4" />
          <path d="M16 2v4M8 2v4M3 10h18" />
        </svg>
        <span>{formattedDisplay}</span>
      </button>

      {isOpen && (
        <div className={styles.dropdown}>
          <div className={styles['u431-c']}>
            <div className={styles['u431-hd']}>
              <b>{`${MON[m]} ${y}`}</b>
              <button
                type="button"
                className={styles['u431-nav']}
                onClick={() => handleShift(-1)}
                aria-label="Tháng trước"
              >
                <svg viewBox="0 0 24 24">
                  <path d="m14.5 6-6 6 6 6" />
                </svg>
              </button>
              <button
                type="button"
                className={styles['u431-nav']}
                onClick={() => handleShift(1)}
                aria-label="Tháng sau"
              >
                <svg viewBox="0 0 24 24">
                  <path d="m9.5 6 6 6-6 6" />
                </svg>
              </button>
            </div>

            <div className={styles['u431-wk']}>
              {WD.map((w, idx) => (
                <span key={idx}>{w}</span>
              ))}
            </div>

            <div className={styles['u431-gw']}>
              <div
                className={`${styles['u431-g']} ${slideDir > 0 ? styles['is-l'] : slideDir < 0 ? styles['is-r'] : ''}`}
              >
                {Array.from({ length: 42 }).map((_, i) => {
                  const day = i - firstDay + 1;
                  if (day < 1 || day > daysInMonth) {
                    return <span key={i} className={styles.emptyCell} />;
                  }

                  const isToday =
                    now.getDate() === day && now.getMonth() === m && now.getFullYear() === y;
                  const isSelected =
                    selected &&
                    selected.getDate() === day &&
                    selected.getMonth() === m &&
                    selected.getFullYear() === y;

                  return (
                    <button
                      key={i}
                      type="button"
                      className={`${styles['u431-d']} ${isSelected ? styles['is-selected'] : ''} ${
                        isToday ? styles['is-today'] : ''
                      }`}
                      onClick={() => handlePick(day)}
                    >
                      {day}
                    </button>
                  );
                })}
              </div>
            </div>
          </div>
        </div>
      )}
    </div>
  );
};
