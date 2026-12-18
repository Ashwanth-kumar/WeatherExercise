using System.Globalization;

namespace WeatherExercise.Api.Weather;

/// <summary>
/// Settings bound from the "Weather" section of appsettings.json.
/// No secrets are needed for Open-Meteo, but everything environment-specific lives here
/// rather than in code.
/// </summary>
public sealed class WeatherOptions
{
    public const string SectionName = "Weather";

    public string BaseUrl { get; set; } = "https://archive-api.open-meteo.com/";
    public string LocationName { get; set; } = "Dallas, TX";
    public double Latitude { get; set; } = 32.78;
    public double Longitude { get; set; } = -96.8;
    public string Timezone { get; set; } = "auto";
    public string TemperatureUnit { get; set; } = "fahrenheit";
    public string PrecipitationUnit { get; set; } = "inch";

    /// <summary>Path to the dates file, relative to the API project's content root.</summary>
    public string DatesFilePath { get; set; } = "dates.txt";

    /// <summary>Folder for cached JSON results, relative to the content root.</summary>
    public string DataDirectory { get; set; } = "weather-data";

    public int RequestTimeoutSeconds { get; set; } = 15;

    /// <summary>Extra attempts after the first one for transient failures (network errors, 5xx, 429).</summary>
    public int MaxRetries { get; set; } = 2;

    /// <summary>
    /// Sub-folder of <see cref="DataDirectory"/> for the current location and units, e.g.
    /// "32.78_-96.8_fahrenheit_inch", so changing any of them never serves data stored for the old ones.
    /// </summary>
    public string CacheFolderName() =>
        string.Join('_',
            Latitude.ToString(CultureInfo.InvariantCulture),
            Longitude.ToString(CultureInfo.InvariantCulture),
            TemperatureUnit,
            PrecipitationUnit);
}
