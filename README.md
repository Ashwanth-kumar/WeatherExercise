# Historical Weather – .NET + React coding exercise

Reads dates from `dates.txt`, fetches daily historical weather for Dallas, TX from the
[Open-Meteo Historical Weather API](https://open-meteo.com/en/docs/historical-weather-api),
stores each result as JSON, and shows the results in a small React UI.

## Prerequisites

- [.NET 8 SDK](https://dotnet.microsoft.com/download) (Visual Studio 2022 17.8+ also works)
- [Node.js 18+](https://nodejs.org/) and npm

## Project structure

```
WeatherExercise.sln
├── src/WeatherExercise.Api/        ASP.NET Core Web API (.NET 8)
│   ├── Controllers/                GET /api/weather
│   ├── Dates/                      dates.txt reader + multi-format date parser
│   ├── Weather/                    Open-Meteo client, service, models, options
│   ├── Storage/                    JSON file storage (cache) under weather-data/
│   ├── dates.txt                   input dates
│   └── appsettings.json            location, units, paths, timeouts, retries
├── tests/WeatherExercise.Tests/    xUnit tests (parser, client, storage, service)
└── ui/                             React + TypeScript + Vite front end
```

## Run the backend

**Visual Studio:** open `WeatherExercise.sln`, set `WeatherExercise.Api` as the startup project,
and run the `http` profile. It starts on `http://localhost:5162` and opens `/api/weather`.

**Command line:**

```bash
cd src/WeatherExercise.Api
dotnet run
```

Then open <http://localhost:5162/api/weather>. Results are written to
`src/WeatherExercise.Api/weather-data/<latitude>_<longitude>_<units>/<yyyy-MM-dd>.json`
(for the default settings, `weather-data/32.78_-96.8_fahrenheit_inch/`), so changing the location or
units in `appsettings.json` never reuses data stored for the old ones.

## Run the UI

In a second terminal, with the backend running:

```bash
cd ui
npm install
npm run dev
```

Open <http://localhost:5173>. The Vite dev server proxies `/api` to `http://localhost:5162`.
If the backend runs on another URL, start the UI with `API_URL=http://localhost:XXXX npm run dev`.

## Run the tests

```bash
dotnet test            # from the repo root: backend unit tests
cd ui && npm test      # UI sorting/filtering/formatting tests
```

## API

`GET /api/weather` returns:

```json
{
  "location": "Dallas, TX",
  "generatedAtUtc": "2026-12-18T17:50:35Z",
  "entries": [
    {
      "input": "02/27/2021",
      "date": "2021-02-27",
      "status": "ok",
      "source": "cache",
      "minTemperature": 44.2,
      "maxTemperature": 61.5,
      "precipitation": 0.12,
      "temperatureUnit": "°F",
      "precipitationUnit": "inch",
      "error": null
    }
  ],
  "invalidDates": [
    { "input": "April 31, 2022", "error": "'April 31, 2022' is not a valid date in a supported format." }
  ]
}
```

- `entries` has one item per **valid** date. `status` is `ok` or `error`. `source` says whether the
  data came from a stored file (`cache`) or a live call (`api`).
- `invalidDates` lists lines from `dates.txt` that could not be parsed.
- A failure for one date never fails the whole request; the endpoint still returns `200` and the
  problem is described in that entry's `error`. A missing `dates.txt` returns `500` with ProblemDetails.

## Design notes

- **Date parsing** uses `DateOnly.TryParseExact` with an explicit list of formats and the invariant
  culture. Exact parsing is what makes `April 31, 2022` invalid instead of being rolled over to May 1,
  and it keeps results independent of the machine's regional settings.
- **Open-Meteo client** is a typed `HttpClient` with a timeout. Network errors, timeouts, `5xx` and
  `429` are retried with a short backoff; `4xx` errors are returned straight away with Open-Meteo's
  `reason` text. Empty arrays, `null` values and malformed JSON become readable errors.
- **Storage** writes one JSON file per date. Historical weather doesn't change, so a stored file is
  reused instead of calling the API again. Only successful results are stored, so failures are retried
  next time. Files are written to a temp file and then moved into place.
- **Service** processes dates concurrently (max 4 at a time), keeps the order of `dates.txt`, and
  removes duplicate dates written in different formats.
- **Configuration** lives in `appsettings.json` (`Weather` section): coordinates, units, paths,
  timeout and retry count. No secrets are needed for Open-Meteo.

## Assumptions

- Location is fixed to Dallas, TX (32.78, -96.8) as in the exercise; it's configurable.
- Units are Fahrenheit and inches (US location); change `TemperatureUnit` / `PrecipitationUnit` in config.
- Supported date formats: `MM/dd/yyyy`, `M/d/yyyy`, `MMMM d, yyyy`, `MMM d, yyyy`, `MMM-dd-yyyy`,
  `MMM-d-yyyy` and `yyyy-MM-dd`. Leading list markers like `•` or `-` in `dates.txt` are ignored.
- Invalid dates are reported separately instead of as table rows, since there is no weather to show.
- The archive API has data up to a few days ago; very recent or future dates come back as an error
  entry with Open-Meteo's explanation.

## What I'd improve for production

- Move the cache from local files to a shared store (database, Redis or blob storage) with a TTL for
  very recent dates whose values may still be revised.
- Use `Microsoft.Extensions.Http.Resilience` (Polly) for retries, jitter and a circuit breaker.
- Fetch a date range in one Open-Meteo call when dates are close together, instead of one call per day.
- Add OpenAPI/Swagger docs, health checks, structured logging with correlation IDs, and metrics.
- Integration tests with `WebApplicationFactory`, and end-to-end UI tests (Playwright).
- Let users pick the location and dates in the UI instead of reading a file.
