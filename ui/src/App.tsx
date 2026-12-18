import { useCallback, useEffect, useMemo, useState } from 'react';
import { fetchWeatherReport } from './api';
import type { WeatherEntry, WeatherReport } from './types';
import {
  filterByMinMaxTemp,
  formatDate,
  formatNumber,
  sortEntries,
  type SortDirection,
  type SortKey,
} from './weatherView';

type LoadState =
  | { kind: 'loading' }
  | { kind: 'error'; message: string }
  | { kind: 'loaded'; report: WeatherReport };

const columns: { key: SortKey; label: string }[] = [
  { key: 'date', label: 'Date' },
  { key: 'minTemperature', label: 'Min temp' },
  { key: 'maxTemperature', label: 'Max temp' },
  { key: 'precipitation', label: 'Precipitation' },
];

export default function App() {
  const [state, setState] = useState<LoadState>({ kind: 'loading' });
  const [reloadToken, setReloadToken] = useState(0);
  const [sortKey, setSortKey] = useState<SortKey>('date');
  const [sortDirection, setSortDirection] = useState<SortDirection>('asc');
  const [minMaxTempInput, setMinMaxTempInput] = useState('');
  const [selectedDate, setSelectedDate] = useState<string | null>(null);

  useEffect(() => {
    // Abort the request if the component unmounts or a reload starts.
    const controller = new AbortController();
    setState({ kind: 'loading' });

    fetchWeatherReport(controller.signal)
      .then((report) => setState({ kind: 'loaded', report }))
      .catch((err: unknown) => {
        if (controller.signal.aborted) return;
        setState({ kind: 'error', message: err instanceof Error ? err.message : 'Something went wrong.' });
      });

    return () => controller.abort();
  }, [reloadToken]);

  const reload = useCallback(() => setReloadToken((t) => t + 1), []);

  const onSort = (key: SortKey) => {
    if (key === sortKey) {
      setSortDirection((d) => (d === 'asc' ? 'desc' : 'asc'));
    } else {
      setSortKey(key);
      setSortDirection('asc');
    }
  };

  const minMaxTemp = minMaxTempInput.trim() === '' ? null : Number(minMaxTempInput);
  const filterIsValid = minMaxTemp === null || !Number.isNaN(minMaxTemp);

  const visibleEntries = useMemo(() => {
    if (state.kind !== 'loaded') return [];
    const filtered = filterByMinMaxTemp(state.report.entries, filterIsValid ? minMaxTemp : null);
    return sortEntries(filtered, sortKey, sortDirection);
  }, [state, minMaxTemp, filterIsValid, sortKey, sortDirection]);

  const selected =
    state.kind === 'loaded' ? state.report.entries.find((e) => e.date === selectedDate) ?? null : null;

  return (
    <main className="page">
      <header className="page-header">
        <div>
          <h1>Historical Weather</h1>
          {state.kind === 'loaded' && <p className="subtitle">{state.report.location} · daily summary from Open-Meteo</p>}
        </div>
        <button type="button" onClick={reload} disabled={state.kind === 'loading'}>
          {state.kind === 'loading' ? 'Loading…' : 'Refresh'}
        </button>
      </header>

      {state.kind === 'loading' && (
        <div className="status" role="status" aria-live="polite">
          <span className="spinner" aria-hidden="true" /> Loading weather data…
        </div>
      )}

      {state.kind === 'error' && (
        <div className="alert alert-error" role="alert">
          <strong>Couldn't load weather data.</strong> {state.message}
          <button type="button" className="link-button" onClick={reload}>
            Try again
          </button>
        </div>
      )}

      {state.kind === 'loaded' && (
        <>
          {state.report.invalidDates.length > 0 && (
            <div className="alert alert-warning" role="note">
              <strong>Skipped {state.report.invalidDates.length} invalid date(s):</strong>
              <ul>
                {state.report.invalidDates.map((d, i) => (
                  // The same bad line can appear twice in dates.txt, so the input alone isn't a unique key.
                  <li key={i}>
                    <code>{d.input}</code> – {d.error}
                  </li>
                ))}
              </ul>
            </div>
          )}

          <div className="toolbar">
            <label>
              Show days with max temp at least{' '}
              <input
                type="number"
                inputMode="decimal"
                value={minMaxTempInput}
                onChange={(e) => setMinMaxTempInput(e.target.value)}
                placeholder="any"
                aria-invalid={!filterIsValid}
              />
            </label>
            {minMaxTempInput !== '' && (
              <button type="button" className="link-button" onClick={() => setMinMaxTempInput('')}>
                Clear filter
              </button>
            )}
            <span className="count">
              {visibleEntries.length} of {state.report.entries.length} days
            </span>
          </div>

          <WeatherTable
            entries={visibleEntries}
            sortKey={sortKey}
            sortDirection={sortDirection}
            onSort={onSort}
            selectedDate={selectedDate}
            onSelect={(date) => setSelectedDate((current) => (current === date ? null : date))}
          />

          {selected && <DetailsPanel entry={selected} onClose={() => setSelectedDate(null)} />}
        </>
      )}
    </main>
  );
}

interface WeatherTableProps {
  entries: WeatherEntry[];
  sortKey: SortKey;
  sortDirection: SortDirection;
  onSort: (key: SortKey) => void;
  selectedDate: string | null;
  onSelect: (date: string) => void;
}

function WeatherTable({ entries, sortKey, sortDirection, onSort, selectedDate, onSelect }: WeatherTableProps) {
  if (entries.length === 0) {
    return <p className="empty">No days match the current filter.</p>;
  }

  return (
    <table className="weather-table">
      <thead>
        <tr>
          {columns.map((c) => (
            <th
              key={c.key}
              aria-sort={sortKey === c.key ? (sortDirection === 'asc' ? 'ascending' : 'descending') : 'none'}
            >
              <button type="button" className="sort-button" onClick={() => onSort(c.key)}>
                {c.label}
                <span className="sort-indicator" aria-hidden="true">
                  {sortKey === c.key ? (sortDirection === 'asc' ? ' ▲' : ' ▼') : ''}
                </span>
              </button>
            </th>
          ))}
          <th>Status</th>
        </tr>
      </thead>
      <tbody>
        {entries.map((e) => (
          <tr
            key={e.date}
            className={e.date === selectedDate ? 'selected' : undefined}
            onClick={() => onSelect(e.date)}
            onKeyDown={(ev) => {
              if (ev.key === 'Enter' || ev.key === ' ') {
                ev.preventDefault();
                onSelect(e.date);
              }
            }}
            tabIndex={0}
            aria-selected={e.date === selectedDate}
          >
            <td>{formatDate(e.date)}</td>
            <td>{formatNumber(e.minTemperature, e.temperatureUnit)}</td>
            <td>{formatNumber(e.maxTemperature, e.temperatureUnit)}</td>
            <td>{formatNumber(e.precipitation, e.precipitationUnit, 2)}</td>
            <td>
              {e.status === 'ok' ? (
                <span className="badge badge-ok">OK</span>
              ) : (
                <span className="badge badge-error" title={e.error ?? undefined}>
                  Error
                </span>
              )}
            </td>
          </tr>
        ))}
      </tbody>
    </table>
  );
}

function DetailsPanel({ entry, onClose }: { entry: WeatherEntry; onClose: () => void }) {
  return (
    <section className="details" aria-label={`Details for ${entry.date}`}>
      <div className="details-header">
        <h2>{formatDate(entry.date)}</h2>
        <button type="button" className="link-button" onClick={onClose}>
          Close
        </button>
      </div>
      <dl>
        <dt>Original input</dt>
        <dd><code>{entry.input}</code></dd>
        <dt>Normalized date</dt>
        <dd>{entry.date}</dd>
        <dt>Min / max temperature</dt>
        <dd>
          {formatNumber(entry.minTemperature, entry.temperatureUnit)} / {formatNumber(entry.maxTemperature, entry.temperatureUnit)}
        </dd>
        <dt>Precipitation</dt>
        <dd>{formatNumber(entry.precipitation, entry.precipitationUnit, 2)}</dd>
        <dt>Data source</dt>
        <dd>{entry.source === 'cache' ? 'Stored file (no API call)' : entry.source === 'api' ? 'Open-Meteo API' : '—'}</dd>
        {entry.error && (
          <>
            <dt>Error</dt>
            <dd className="error-text">{entry.error}</dd>
          </>
        )}
      </dl>
    </section>
  );
}
