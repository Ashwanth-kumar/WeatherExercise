using Microsoft.Extensions.Logging.Abstractions;
using WeatherExercise.Api.Storage;
using WeatherExercise.Api.Weather;

namespace WeatherExercise.Tests;

public sealed class FileWeatherStoreTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "weather-tests-" + Guid.NewGuid().ToString("N"));
    private readonly FileWeatherStore _store;
    private static readonly DateOnly Date = new(2022, 6, 2);

    public FileWeatherStoreTests()
    {
        _store = new FileWeatherStore(_directory, NullLogger<FileWeatherStore>.Instance);
    }

    [Fact]
    public async Task SaveThenGet_RoundTripsValues()
    {
        var weather = new DailyWeather("2022-06-02", "Dallas, TX", 75.1, 96.3, 0.0, "°F", "inch", DateTimeOffset.UtcNow);

        await _store.SaveAsync(Date, weather);
        var loaded = await _store.TryGetAsync(Date);

        Assert.NotNull(loaded);
        Assert.Equal(75.1, loaded!.MinTemperature);
        Assert.Equal(96.3, loaded.MaxTemperature);
        Assert.True(File.Exists(Path.Combine(_directory, "2022-06-02.json")));
    }

    [Fact]
    public async Task ConcurrentSavesOfSameDate_DoNotFailOrLeaveTempFiles()
    {
        var weather = new DailyWeather("2022-06-02", "Dallas, TX", 75.1, 96.3, 0.0, "°F", "inch", DateTimeOffset.UtcNow);

        await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Run(() => _store.SaveAsync(Date, weather))));

        Assert.NotNull(await _store.TryGetAsync(Date));
        Assert.Empty(Directory.GetFiles(_directory, "*.tmp"));
    }

    [Fact]
    public async Task Get_WhenFileMissing_ReturnsNull()
    {
        Assert.Null(await _store.TryGetAsync(Date));
    }

    [Fact]
    public async Task Get_WhenFileCorrupt_ReturnsNull()
    {
        Directory.CreateDirectory(_directory);
        await File.WriteAllTextAsync(Path.Combine(_directory, "2022-06-02.json"), "{ not valid json");

        Assert.Null(await _store.TryGetAsync(Date));
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }
}
