using System.Globalization;
using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace WeatherExercise.Api.Weather;

/// <summary>
/// Calls the Open-Meteo Historical Weather API (/v1/archive) for a single day.
/// Transient failures (network errors, timeouts, HTTP 5xx and 429) are retried with a short
/// backoff. Everything else becomes a <see cref="WeatherFetchResult"/> failure with a readable message.
/// </summary>
public sealed class OpenMeteoClient : IWeatherClient
{
    private const string DailyFields = "temperature_2m_max,temperature_2m_min,precipitation_sum";

    private readonly HttpClient _httpClient;
    private readonly WeatherOptions _options;
    private readonly ILogger<OpenMeteoClient> _logger;
    private readonly TimeSpan _retryBaseDelay;

    public OpenMeteoClient(HttpClient httpClient, IOptions<WeatherOptions> options, ILogger<OpenMeteoClient> logger)
        : this(httpClient, options.Value, logger, TimeSpan.FromMilliseconds(500))
    {
    }

    // Lets tests run without real delays between retries.
    internal OpenMeteoClient(HttpClient httpClient, WeatherOptions options, ILogger<OpenMeteoClient> logger, TimeSpan retryBaseDelay)
    {
        _httpClient = httpClient;
        _options = options;
        _logger = logger;
        _retryBaseDelay = retryBaseDelay;
    }

    public async Task<WeatherFetchResult> GetDailyWeatherAsync(DateOnly date, CancellationToken cancellationToken = default)
    {
        var isoDate = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var requestUri = BuildRequestUri(isoDate);
        var attempts = 1 + Math.Max(0, _options.MaxRetries);

        for (var attempt = 1; attempt <= attempts; attempt++)
        {
            var isLastAttempt = attempt == attempts;

            try
            {
                using var response = await _httpClient.GetAsync(requestUri, cancellationToken);
                var body = await response.Content.ReadAsStringAsync(cancellationToken);

                if (response.IsSuccessStatusCode)
                {
                    return ParseSuccess(body, isoDate);
                }

                if (IsTransient(response.StatusCode) && !isLastAttempt)
                {
                    _logger.LogWarning("Open-Meteo returned {StatusCode} for {Date}; retrying (attempt {Attempt}).",
                        (int)response.StatusCode, isoDate, attempt);
                    await DelayBeforeRetryAsync(attempt, cancellationToken);
                    continue;
                }

                var reason = TryReadErrorReason(body);
                _logger.LogWarning("Open-Meteo request for {Date} failed with {StatusCode}: {Reason}",
                    isoDate, (int)response.StatusCode, reason);
                return WeatherFetchResult.Failure(
                    $"Weather API returned {(int)response.StatusCode} ({response.StatusCode})" +
                    (reason is null ? "." : $": {reason}"));
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw; // the caller cancelled; don't treat it as an API failure
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
            {
                // TaskCanceledException without caller cancellation means HttpClient timed out.
                // Full exception details go to the log only; the API response gets a generic message
                // so internal hosts, proxies or stack details are never exposed to clients.
                var message = ex is TaskCanceledException
                    ? "The request timed out."
                    : "A network error occurred.";

                if (!isLastAttempt)
                {
                    _logger.LogWarning(ex, "Network error calling Open-Meteo for {Date}; retrying (attempt {Attempt}).", isoDate, attempt);
                    await DelayBeforeRetryAsync(attempt, cancellationToken);
                    continue;
                }

                _logger.LogError(ex, "Network error calling Open-Meteo for {Date} after {Attempts} attempts.", isoDate, attempts);
                return WeatherFetchResult.Failure($"Could not reach the weather API: {message}");
            }
        }

        // Unreachable: the loop always returns on its last attempt.
        return WeatherFetchResult.Failure("Weather API request failed.");
    }

    internal string BuildRequestUri(string isoDate)
    {
        var lat = _options.Latitude.ToString(CultureInfo.InvariantCulture);
        var lon = _options.Longitude.ToString(CultureInfo.InvariantCulture);

        return "v1/archive" +
               $"?latitude={lat}&longitude={lon}" +
               $"&start_date={isoDate}&end_date={isoDate}" +
               $"&daily={DailyFields}" +
               $"&timezone={Uri.EscapeDataString(_options.Timezone)}" +
               $"&temperature_unit={Uri.EscapeDataString(_options.TemperatureUnit)}" +
               $"&precipitation_unit={Uri.EscapeDataString(_options.PrecipitationUnit)}";
    }

    private WeatherFetchResult ParseSuccess(string body, string isoDate)
    {
        OpenMeteoArchiveResponse? payload;
        try
        {
            payload = JsonSerializer.Deserialize<OpenMeteoArchiveResponse>(body);
        }
        catch (JsonException ex)
        {
            _logger.LogError(ex, "Could not parse Open-Meteo response for {Date}.", isoDate);
            return WeatherFetchResult.Failure("Weather API returned a response that could not be read.");
        }

        var daily = payload?.Daily;
        var index = daily?.Time?.IndexOf(isoDate) ?? -1;
        if (daily is null || index < 0)
        {
            return WeatherFetchResult.Failure("No weather data was returned for this date.");
        }

        var max = ValueAt(daily.TemperatureMax, index);
        var min = ValueAt(daily.TemperatureMin, index);
        var precipitation = ValueAt(daily.PrecipitationSum, index);

        if (max is null && min is null && precipitation is null)
        {
            return WeatherFetchResult.Failure("The weather API has no recorded values for this date.");
        }

        var units = payload!.DailyUnits;
        return WeatherFetchResult.Success(new DailyWeather(
            Date: isoDate,
            Location: _options.LocationName,
            MinTemperature: min,
            MaxTemperature: max,
            Precipitation: precipitation,
            TemperatureUnit: units?.GetValueOrDefault("temperature_2m_max") ?? _options.TemperatureUnit,
            PrecipitationUnit: units?.GetValueOrDefault("precipitation_sum") ?? _options.PrecipitationUnit,
            RetrievedAtUtc: DateTimeOffset.UtcNow));
    }

    private static double? ValueAt(List<double?>? values, int index) =>
        values is not null && index < values.Count ? values[index] : null;

    private static bool IsTransient(HttpStatusCode status) =>
        (int)status >= 500 || status == HttpStatusCode.TooManyRequests || status == HttpStatusCode.RequestTimeout;

    private Task DelayBeforeRetryAsync(int attempt, CancellationToken cancellationToken) =>
        Task.Delay(TimeSpan.FromTicks(_retryBaseDelay.Ticks * attempt), cancellationToken);

    private static string? TryReadErrorReason(string body)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<OpenMeteoError>(body)?.Reason;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
