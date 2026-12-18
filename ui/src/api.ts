import type { WeatherReport } from './types';

/** Loads the weather report from the backend. Throws an Error with a readable message on failure. */
export async function fetchWeatherReport(signal?: AbortSignal): Promise<WeatherReport> {
  let response: Response;
  try {
    response = await fetch('/api/weather', { signal, headers: { Accept: 'application/json' } });
  } catch (err) {
    if (err instanceof DOMException && err.name === 'AbortError') throw err;
    throw new Error('Could not reach the weather service. Is the backend running?');
  }

  if (!response.ok) {
    // The API returns RFC 7807 ProblemDetails for server errors.
    let detail = '';
    try {
      const problem = await response.json();
      detail = problem?.detail ?? problem?.title ?? '';
    } catch {
      // body was not JSON; fall back to the status text
    }
    throw new Error(`The weather service returned ${response.status}${detail ? `: ${detail}` : '.'}`);
  }

  return (await response.json()) as WeatherReport;
}
