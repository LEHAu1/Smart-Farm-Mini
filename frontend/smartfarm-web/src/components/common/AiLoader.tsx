/*
From Uiverse.io by andrew-manzyk - https://uiverse.io/andrew-manzyk/young-walrus-64
MIT License, Copyright (c) andrew-manzyk (Andrew Manzyk)
Adapted for SmartFarm Mini (Theme: White & Forest Green/Emerald)
*/

import React from 'react';
import styles from './AiLoader.module.css';

export interface AiLoaderProps {
  /**
   * Scale size factor (e.g., 0.5 for 50px, 1 for 100px, 1.5 for 150px).
   * Defaults to 1.
   */
  size?: number;
  /**
   * Optional loading text displayed underneath the loader
   */
  label?: string;
  /**
   * Optional extra container classes
   */
  className?: string;
  /**
   * Accessible text for screen readers (defaults to "Đang tải dữ liệu...")
   */
  ariaLabel?: string;
}

export const AiLoader: React.FC<AiLoaderProps> = ({
  size = 1,
  label,
  className = '',
  ariaLabel = 'Đang tải dữ liệu...',
}) => {
  return (
    <div
      className={`${styles.aiLoaderWrapper} ${className}`}
      role="status"
      aria-label={ariaLabel}
    >
      <div
        className={styles.aiLoader}
        style={{ '--size': size } as React.CSSProperties}
      >
        <svg
          className={styles.svgLoader}
          width="100"
          height="100"
          viewBox="0 0 100 100"
          aria-hidden="true"
        >
          <defs>
            <filter id="ai-contrast-filter">
              <feGaussianBlur in="SourceGraphic" stdDeviation="5" result="blur" />
              <feColorMatrix
                in="blur"
                mode="matrix"
                values="1 0 0 0 0  0 1 0 0 0  0 0 1 0 0  0 0 0 18 -7"
                result="goo"
              />
              <feBlend in="SourceGraphic" in2="goo" />
            </filter>
            <linearGradient id="ai-green-grad" x1="0%" y1="0%" x2="100%" y2="100%">
              <stop offset="0%" stopColor="#10b981" />
              <stop offset="50%" stopColor="#216348" />
              <stop offset="100%" stopColor="#064e3b" />
            </linearGradient>
          </defs>
          <g filter="url(#ai-contrast-filter)">
            <circle cx="50" cy="50" r="14" fill="url(#ai-green-grad)" className={styles.centerNode} />
            <polygon points="50,15 62,38 38,38" fill="#10b981" className={styles.poly1} />
            <polygon points="85,50 62,62 62,38" fill="#34d399" className={styles.poly2} />
            <polygon points="50,85 38,62 62,62" fill="#059669" className={styles.poly3} />
            <polygon points="15,50 38,38 38,62" fill="#10b981" className={styles.poly4} />
          </g>
        </svg>
      </div>
      {label && (
        <span className="mt-4 text-xs sm:text-sm font-semibold tracking-wide text-muted animate-pulse">
          {label}
        </span>
      )}
    </div>
  );
};

export default AiLoader;
