import { afterEach, describe, expect, it, vi } from 'vitest';
import { historyDateRange } from './history-date-range';

afterEach(() => vi.unstubAllEnvs());

describe('history local-calendar UTC boundaries', () => {
  it('includes the entire same day in UTC+7 and excludes next midnight', () => {
    vi.stubEnv('TZ', 'Asia/Ho_Chi_Minh');
    const range = historyDateRange('2026-12-10', '2026-12-10');
    expect(range).toEqual({ error: null, fromUtc: '2026-12-09T17:00:00.000Z', toExclusiveUtc: '2026-12-10T17:00:00.000Z' });
    if (range.error) throw new Error('unexpected invalid range');
    const contains = (timestamp: string) => timestamp >= range.fromUtc! && timestamp < range.toExclusiveUtc!;
    expect(contains('2026-12-09T17:00:00.000Z')).toBe(true);
    expect(contains('2026-12-10T16:59:59.999Z')).toBe(true);
    expect(contains('2026-12-10T17:00:00.000Z')).toBe(false);
  });

  it('includes both selected calendar days across a month/year boundary', () => {
    vi.stubEnv('TZ', 'Asia/Ho_Chi_Minh');
    expect(historyDateRange('2026-12-31', '2027-01-01')).toEqual({
      error: null, fromUtc: '2026-12-30T17:00:00.000Z', toExclusiveUtc: '2027-01-01T17:00:00.000Z',
    });
  });

  it('uses UTC midnight when the browser timezone is UTC', () => {
    vi.stubEnv('TZ', 'UTC');
    expect(historyDateRange('2026-12-10', '2026-12-10')).toEqual({
      error: null, fromUtc: '2026-12-10T00:00:00.000Z', toExclusiveUtc: '2026-12-11T00:00:00.000Z',
    });
  });

  it('normalizes the next midnight when DST skips local midnight', () => {
    vi.stubEnv('TZ', 'America/Sao_Paulo');
    expect(historyDateRange('2018-11-04', '2018-11-04')).toEqual({
      error: null, fromUtc: '2018-11-04T03:00:00.000Z', toExclusiveUtc: '2018-11-05T02:00:00.000Z',
    });
  });

  it.each([
    ['2026-03-08', '2026-03-08T05:00:00.000Z', '2026-03-09T04:00:00.000Z', 23],
    ['2026-11-01', '2026-11-01T04:00:00.000Z', '2026-11-02T05:00:00.000Z', 25],
  ])('uses calendar increment through DST on %s', (day, fromUtc, toExclusiveUtc, hours) => {
    vi.stubEnv('TZ', 'America/New_York');
    const range = historyDateRange(day, day);
    expect(range).toEqual({ error: null, fromUtc, toExclusiveUtc });
    expect((Date.parse(toExclusiveUtc) - Date.parse(fromUtc)) / 3_600_000).toBe(hours);
  });

  it.each([
    ['2026-02-30', '2026-03-01'], ['not-a-date', ''], ['2026-13-01', ''],
    ['0000-01-01', ''], ['', '9999-12-31'],
  ])('rejects invalid or unsupported bounds %s / %s', (from, to) => {
    vi.stubEnv('TZ', 'UTC');
    expect(historyDateRange(from, to)).toEqual({ error: 'invalid-date' });
  });

  it('rejects reversed dates but accepts a leap day and optional bounds', () => {
    vi.stubEnv('TZ', 'UTC');
    expect(historyDateRange('2026-12-11', '2026-12-10')).toEqual({ error: 'reversed-range' });
    expect(historyDateRange('2028-02-29', '')).toEqual({ error: null, fromUtc: '2028-02-29T00:00:00.000Z', toExclusiveUtc: undefined });
    expect(historyDateRange('', '2028-02-29')).toEqual({ error: null, fromUtc: undefined, toExclusiveUtc: '2028-03-01T00:00:00.000Z' });
    expect(historyDateRange('', '')).toEqual({ error: null, fromUtc: undefined, toExclusiveUtc: undefined });
  });

  it('does not remap years below 100 to the 1900s', () => {
    vi.stubEnv('TZ', 'UTC');
    expect(historyDateRange('0099-01-01', '0099-01-01')).toEqual({
      error: null, fromUtc: '0099-01-01T00:00:00.000Z', toExclusiveUtc: '0099-01-02T00:00:00.000Z',
    });
  });
});
