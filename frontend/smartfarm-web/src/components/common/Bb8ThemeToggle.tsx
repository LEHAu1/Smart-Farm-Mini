/*
From Uiverse.io by Galahhad - https://uiverse.io/Galahhad/silent-robin-40
MIT License, Copyright (c) Galahhad (Galahad)
*/

import React from 'react';
import { useTheme } from '../../contexts/ThemeContext';
import styles from './Bb8ThemeToggle.module.css';

export interface Bb8ThemeToggleProps {
  /**
   * Base font-size controlling the component dimensions.
   * Default is '16px' (approx 170px x 90px).
   * For compact UI / headers, pass e.g. '7px' or '8px'.
   */
  size?: string;
  className?: string;
  ariaLabel?: string;
}

export const Bb8ThemeToggle: React.FC<Bb8ThemeToggleProps> = ({
  size,
  className = '',
  ariaLabel = 'Chuyển đổi giao diện sáng/tối',
}) => {
  const { theme, toggleTheme } = useTheme();
  const isDark = theme === 'dark';

  return (
    <label
      className={`${styles.bb8Toggle} ${className}`}
      style={size ? ({ '--toggle-size': size } as React.CSSProperties) : undefined}
      title={isDark ? 'Chế độ tối (Bấm để chuyển sáng)' : 'Chế độ sáng (Bấm để chuyển tối)'}
      aria-label={ariaLabel}
    >
      <input
        className={styles.bb8ToggleCheckbox}
        type="checkbox"
        checked={isDark}
        onChange={toggleTheme}
        aria-checked={isDark}
      />
      <div className={styles.bb8ToggleContainer}>
        <div className={styles.bb8ToggleScenery}>
          <div className={styles.bb8ToggleStar} />
          <div className={styles.bb8ToggleStar} />
          <div className={styles.bb8ToggleStar} />
          <div className={styles.bb8ToggleStar} />
          <div className={styles.bb8ToggleStar} />
          <div className={styles.bb8ToggleStar} />
          <div className={styles.bb8ToggleStar} />
          <div className={styles.tatto1} />
          <div className={styles.tatto2} />
          <div className={styles.gomrassen} />
          <div className={styles.hermes} />
          <div className={styles.chenini} />
          <div className={styles.bb8ToggleCloud} />
          <div className={styles.bb8ToggleCloud} />
          <div className={styles.bb8ToggleCloud} />
        </div>
        <div className={styles.bb8}>
          <div className={styles.bb8HeadContainer}>
            <div className={styles.bb8Antenna} />
            <div className={styles.bb8Antenna} />
            <div className={styles.bb8Head} />
          </div>
          <div className={styles.bb8Body} />
        </div>
        <div className={styles.artificialHidden}>
          <div className={styles.bb8Shadow} />
        </div>
      </div>
    </label>
  );
};

export default Bb8ThemeToggle;
