// Mirrors the JSON returned by GET /api/weather.

export interface WeatherEntry {
  input: string;
  date: string; // yyyy-MM-dd
  status: 'ok' | 'error';
  source: 'cache' | 'api' | null;
  minTemperature: number | null;
  maxTemperature: number | null;
  precipitation: number | null;
  temperatureUnit: string | null;
  precipitationUnit: string | null;
  error: string | null;
}

export interface InvalidDateEntry {
  input: string;
  error: string;
}

export interface WeatherReport {
  location: string;
  generatedAtUtc: string;
  entries: WeatherEntry[];
  invalidDates: InvalidDateEntry[];
}
