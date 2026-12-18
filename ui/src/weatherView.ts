import type { WeatherEntry } from './types';

export type SortKey = 'date' | 'minTemperature' | 'maxTemperature' | 'precipitation';
export type SortDirection = 'asc' | 'desc';

/**
 * Sorts entries by the chosen column. Entries without a value (for example, failed dates)
 * always go to the bottom, whichever direction is chosen.
 */
export function sortEntries(entries: WeatherEntry[], key: SortKey, direction: SortDirection): WeatherEntry[] {
  const factor = direction === 'asc' ? 1 : -1;

  return [...entries].sort((a, b) => {
    const av = a[key];
    const bv = b[key];
    if (av === null && bv === null) return 0;
    if (av === null) return 1;
    if (bv === null) return -1;
    if (typeof av === 'string' && typeof bv === 'string') return av.localeCompare(bv) * factor;
    return ((av as number) - (bv as number)) * factor;
  });
}

/**
 * Keeps entries whose max temperature is at least the given value.
 * With no minimum set, everything (including failed dates) is shown.
 */
export function filterByMinMaxTemp(entries: WeatherEntry[], minMaxTemp: number | null): WeatherEntry[] {
  if (minMaxTemp === null) return entries;
  return entries.filter((e) => e.maxTemperature !== null && e.maxTemperature >= minMaxTemp);
}

/**
 * Formats a measurement. Temperatures read fine with one decimal, but precipitation in inches
 * needs two (0.12 in would otherwise display as 0.1 in).
 */
export function formatNumber(value: number | null, unit: string | null, decimals = 1): string {
  if (value === null) return '—';
  return `${value.toFixed(decimals)}${unit ? ` ${unit}` : ''}`;
}

/** Formats an ISO date (yyyy-MM-dd) for display without timezone shifts. */
export function formatDate(isoDate: string): string {
  const [year, month, day] = isoDate.split('-').map(Number);
  return new Date(Date.UTC(year, month - 1, day)).toLocaleDateString('en-US', {
    timeZone: 'UTC',
    year: 'numeric',
    month: 'short',
    day: 'numeric',
  });
}
