export type HistoryDateRange =
  | { error: null; fromUtc?: string; toExclusiveUtc?: string }
  | { error: 'invalid-date' | 'reversed-range' };

function localMidnight(value: string): Date | null {
  if (!/^\d{4}-\d{2}-\d{2}$/.test(value)) return null;
  const [year, month, day] = value.split('-').map(Number);
  if (year < 1) return null;
  // Numeric calendar components avoid date-only ISO parsing (which uses UTC).
  // setFullYear also avoids Date's special mapping of years 0–99 to 1900–1999.
  const date = new Date(0);
  date.setFullYear(year, month - 1, day);
  date.setHours(0, 0, 0, 0);
  return date.getFullYear() === year && date.getMonth() === month - 1 && date.getDate() === day
    ? date : null;
}

function supportedUtc(date: Date): boolean {
  return Number.isFinite(date.getTime()) && date.getUTCFullYear() >= 1 && date.getUTCFullYear() <= 9999;
}

/** Browser-local calendar days, converted to a UTC half-open interval. */
export function historyDateRange(fromDate: string, toDate: string): HistoryDateRange {
  const from = fromDate ? localMidnight(fromDate) : undefined;
  const to = toDate ? localMidnight(toDate) : undefined;
  if (from === null || to === null) return { error: 'invalid-date' };
  if (from && to && fromDate > toDate) return { error: 'reversed-range' };
  if (to) {
    to.setDate(to.getDate() + 1); // Calendar increment handles 23/25-hour DST days.
    to.setHours(0, 0, 0, 0); // A skipped midnight may have normalized the selected day to 01:00.
  }
  if ((from && !supportedUtc(from)) || (to && !supportedUtc(to))) return { error: 'invalid-date' };
  return { error: null, fromUtc: from?.toISOString(), toExclusiveUtc: to?.toISOString() };
}
