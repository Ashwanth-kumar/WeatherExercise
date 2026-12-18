namespace WeatherExercise.Api.Weather;

/// <summary>Daily weather values for one date and location.</summary>
public sealed record DailyWeather(
    string Date,
    string Location,
    double? MinTemperature,
    double? MaxTemperature,
    double? Precipitation,
    string TemperatureUnit,
    string PrecipitationUnit,
    DateTimeOffset RetrievedAtUtc);

/// <summary>Result of asking the weather provider for one date.</summary>
public sealed record WeatherFetchResult(DailyWeather? Weather, string? Error)
{
    public bool IsSuccess => Weather is not null;

    public static WeatherFetchResult Success(DailyWeather weather) => new(weather, null);

    public static WeatherFetchResult Failure(string error) => new(null, error);
}
