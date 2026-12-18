using Microsoft.Extensions.Options;
using WeatherExercise.Api.Dates;
using WeatherExercise.Api.Storage;

namespace WeatherExercise.Api.Weather;

public interface IWeatherService
{
    Task<WeatherReport> GetReportAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Reads dates.txt, parses each line, and for every valid date returns stored weather
/// or fetches it from Open-Meteo (then stores it). One bad date or failed call never
/// stops the others from being processed.
/// </summary>
public sealed class WeatherService : IWeatherService
{
    // Keep concurrent calls to the free public API small and polite.
    private const int MaxConcurrentRequests = 4;

    // Recent days in the archive are provisional and can still change.
    private const int MinDaysBeforeCaching = 7;

    private readonly IDatesFileReader _datesReader;
    private readonly IDateParser _dateParser;
    private readonly IWeatherStore _store;
    private readonly IWeatherClient _client;
    private readonly WeatherOptions _options;
    private readonly ILogger<WeatherService> _logger;

    public WeatherService(
        IDatesFileReader datesReader,
        IDateParser dateParser,
        IWeatherStore store,
        IWeatherClient client,
        IOptions<WeatherOptions> options,
        ILogger<WeatherService> logger)
    {
        _datesReader = datesReader;
        _dateParser = dateParser;
        _store = store;
        _client = client;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<WeatherReport> GetReportAsync(CancellationToken cancellationToken = default)
    {
        var lines = await _datesReader.ReadLinesAsync(cancellationToken);
        var parsed = lines.Select(_dateParser.Parse).ToList();

        var invalid = parsed
            .Where(p => !p.IsValid)
            .Select(p => new InvalidDateEntry(p.RawInput, p.Error!))
            .ToList();

        foreach (var entry in invalid)
        {
            _logger.LogWarning("Skipping invalid date '{Input}': {Error}", entry.Input, entry.Error);
        }

        // The same day written in two formats should only be fetched and shown once.
        var validDates = parsed
            .Where(p => p.IsValid)
            .GroupBy(p => p.Date!.Value)
            .Select(g => g.First())
            .ToList();

        using var throttle = new SemaphoreSlim(MaxConcurrentRequests);
        var tasks = validDates.Select(async p =>
        {
            await throttle.WaitAsync(cancellationToken);
            try
            {
                return await GetEntryAsync(p, cancellationToken);
            }
            finally
            {
                throttle.Release();
            }
        });

        // Task.WhenAll keeps the original order of the dates file.
        var entries = await Task.WhenAll(tasks);

        return new WeatherReport(_options.LocationName, DateTimeOffset.UtcNow, entries, invalid);
    }

    private async Task<WeatherEntry> GetEntryAsync(DateParseResult parsed, CancellationToken cancellationToken)
    {
        var date = parsed.Date!.Value;
        var isoDate = parsed.IsoDate!;

        var stored = await _store.TryGetAsync(date, cancellationToken);
        if (stored is not null)
        {
            return ToEntry(parsed.RawInput, stored, WeatherSource.Cache);
        }

        var result = await _client.GetDailyWeatherAsync(date, cancellationToken);
        if (!result.IsSuccess)
        {
            return new WeatherEntry(parsed.RawInput, isoDate, WeatherStatus.Error, null,
                null, null, null, null, null, result.Error);
        }

        if (!IsSafeToCache(date, result.Weather!))
        {
            return ToEntry(parsed.RawInput, result.Weather!, WeatherSource.Api);
        }

        try
        {
            await _store.SaveAsync(date, result.Weather!, cancellationToken);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The data is still good for this response even if it couldn't be cached.
            _logger.LogWarning(ex, "Could not store weather for {Date}.", isoDate);
        }

        return ToEntry(parsed.RawInput, result.Weather!, WeatherSource.Api);
    }

    /// <summary>
    /// Stored files are reused forever, so only keep data that won't change: every value present,
    /// and the date old enough that Open-Meteo has replaced its provisional numbers with final ones.
    /// </summary>
    private static bool IsSafeToCache(DateOnly date, DailyWeather weather) =>
        weather.MinTemperature is not null &&
        weather.MaxTemperature is not null &&
        weather.Precipitation is not null &&
        date <= DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-MinDaysBeforeCaching);

    private static WeatherEntry ToEntry(string input, DailyWeather weather, string source) =>
        new(input, weather.Date, WeatherStatus.Ok, source,
            weather.MinTemperature, weather.MaxTemperature, weather.Precipitation,
            weather.TemperatureUnit, weather.PrecipitationUnit, null);
}
