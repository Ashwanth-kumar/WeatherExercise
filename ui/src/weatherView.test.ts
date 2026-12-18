import { describe, expect, it } from 'vitest';
import type { WeatherEntry } from './types';
import { filterByMinMaxTemp, formatDate, formatNumber, sortEntries } from './weatherView';

const entry = (date: string, max: number | null, min: number | null = null): WeatherEntry => ({
  input: date,
  date,
  status: max === null ? 'error' : 'ok',
  source: 'api',
  minTemperature: min,
  maxTemperature: max,
  precipitation: null,
  temperatureUnit: '°F',
  precipitationUnit: 'inch',
  error: null,
});

describe('sortEntries', () => {
  const data = [entry('2022-06-02', 96), entry('2020-07-13', null), entry('2021-02-27', 61)];

  it('sorts by date ascending and descending', () => {
    expect(sortEntries(data, 'date', 'asc').map((e) => e.date)).toEqual(['2020-07-13', '2021-02-27', '2022-06-02']);
    expect(sortEntries(data, 'date', 'desc').map((e) => e.date)).toEqual(['2022-06-02', '2021-02-27', '2020-07-13']);
  });

  it('keeps entries without a value at the bottom in both directions', () => {
    expect(sortEntries(data, 'maxTemperature', 'asc').map((e) => e.date)).toEqual(['2021-02-27', '2022-06-02', '2020-07-13']);
    expect(sortEntries(data, 'maxTemperature', 'desc').map((e) => e.date)).toEqual(['2022-06-02', '2021-02-27', '2020-07-13']);
  });

  it('does not mutate the input array', () => {
    const copy = [...data];
    sortEntries(data, 'date', 'desc');
    expect(data).toEqual(copy);
  });
});

describe('filterByMinMaxTemp', () => {
  const data = [entry('2022-06-02', 96), entry('2020-07-13', null), entry('2021-02-27', 61)];

  it('returns everything when no minimum is set', () => {
    expect(filterByMinMaxTemp(data, null)).toHaveLength(3);
  });

  it('keeps only days at or above the minimum', () => {
    expect(filterByMinMaxTemp(data, 61).map((e) => e.date)).toEqual(['2022-06-02', '2021-02-27']);
  });
});

describe('formatDate', () => {
  it('formats ISO dates without shifting the day', () => {
    expect(formatDate('2021-02-27')).toBe('Feb 27, 2021');
  });
});

describe('formatNumber', () => {
  it('keeps two decimals for precipitation', () => {
    expect(formatNumber(0.12, 'inch', 2)).toBe('0.12 inch');
  });

  it('shows a dash for missing values', () => {
    expect(formatNumber(null, '°F')).toBe('—');
  });
});
