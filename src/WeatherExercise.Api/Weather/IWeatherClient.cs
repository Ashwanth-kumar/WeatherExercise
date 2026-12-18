namespace WeatherExercise.Api.Weather;

public interface IWeatherClient
{
    /// <summary>Fetches daily weather for one date. Never throws for API or network problems;
    /// those come back as a failed <see cref="WeatherFetchResult"/>.</summary>
    Task<WeatherFetchResult> GetDailyWeatherAsync(DateOnly date, CancellationToken cancellationToken = default);
}
