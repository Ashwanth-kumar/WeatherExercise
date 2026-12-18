using System.Globalization;
using System.Text.Json;
using WeatherExercise.Api.Weather;

namespace WeatherExercise.Api.Storage;

/// <summary>
/// Stores one JSON file per date in the given folder, e.g. weather-data/32.78_-96.8_fahrenheit_inch/2021-02-27.json.
/// Historical weather does not change, so a stored file is reused instead of calling the API again.
/// Only successful results are stored; failures are retried on the next request.
/// </summary>
public sealed class FileWeatherStore : IWeatherStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private readonly string _directory;
    private readonly ILogger<FileWeatherStore> _logger;

    public FileWeatherStore(string directory, ILogger<FileWeatherStore> logger)
    {
        _directory = directory;
        _logger = logger;
    }

    public async Task<DailyWeather?> TryGetAsync(DateOnly date, CancellationToken cancellationToken = default)
    {
        var path = GetPath(date);
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            await using var stream = File.OpenRead(path);
            return await JsonSerializer.DeserializeAsync<DailyWeather>(stream, JsonOptions, cancellationToken);
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            // A corrupt or unreadable file should not break the request; fetch fresh data instead.
            _logger.LogWarning(ex, "Ignoring unreadable cached weather file {Path}.", path);
            return null;
        }
    }

    public async Task SaveAsync(DateOnly date, DailyWeather weather, CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(_directory);

        var path = GetPath(date);
        // Unique per write, so two requests saving the same date don't share a temp file.
        var tempPath = $"{path}.{Guid.NewGuid():N}.tmp";

        // Write to a temp file first, then move it into place, so a crash mid-write
        // never leaves a half-written JSON file behind.
        try
        {
            await using (var stream = File.Create(tempPath))
            {
                await JsonSerializer.SerializeAsync(stream, weather, JsonOptions, cancellationToken);
            }

            File.Move(tempPath, path, overwrite: true);
        }
        catch (Exception ex) when ((ex is IOException or UnauthorizedAccessException) && File.Exists(path))
        {
            // On Windows, another request moving the same date into place at the same moment makes
            // this move fail. That request wrote the same data, so the file we wanted is already there.
            _logger.LogDebug(ex, "Another request already stored {Path}.", path);
        }
        finally
        {
            File.Delete(tempPath); // no-op when the move succeeded
        }
    }

    internal string GetPath(DateOnly date) =>
        Path.Combine(_directory, date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ".json");
}
