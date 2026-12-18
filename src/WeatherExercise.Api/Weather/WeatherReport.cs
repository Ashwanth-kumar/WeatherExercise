namespace WeatherExercise.Api.Weather;

/// <summary>Response body for GET /api/weather.</summary>
public sealed record WeatherReport(
    string Location,
    DateTimeOffset GeneratedAtUtc,
    IReadOnlyList<WeatherEntry> Entries,
    IReadOnlyList<InvalidDateEntry> InvalidDates);

/// <summary>One valid date from dates.txt and the weather found for it.</summary>
public sealed record WeatherEntry(
    string Input,
    string Date,
    string Status,
    string? Source,
    double? MinTemperature,
    double? MaxTemperature,
    double? Precipitation,
    string? TemperatureUnit,
    string? PrecipitationUnit,
    string? Error);

/// <summary>A line from dates.txt that could not be parsed as a date.</summary>
public sealed record InvalidDateEntry(string Input, string Error);

public static class WeatherStatus
{
    public const string Ok = "ok";
    public const string Error = "error";
}

public static class WeatherSource
{
    public const string Cache = "cache";
    public const string Api = "api";
}
