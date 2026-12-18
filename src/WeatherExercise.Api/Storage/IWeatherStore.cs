using WeatherExercise.Api.Weather;

namespace WeatherExercise.Api.Storage;

public interface IWeatherStore
{
    /// <summary>Returns the stored weather for a date, or null when nothing usable is stored.</summary>
    Task<DailyWeather?> TryGetAsync(DateOnly date, CancellationToken cancellationToken = default);

    Task SaveAsync(DateOnly date, DailyWeather weather, CancellationToken cancellationToken = default);
}
