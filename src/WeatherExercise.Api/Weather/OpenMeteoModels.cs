using System.Text.Json.Serialization;

namespace WeatherExercise.Api.Weather;

// Shapes of the Open-Meteo /v1/archive response that we use.
// Values are nullable because Open-Meteo returns null for days without data.

internal sealed class OpenMeteoArchiveResponse
{
    [JsonPropertyName("daily")]
    public OpenMeteoDaily? Daily { get; set; }

    [JsonPropertyName("daily_units")]
    public Dictionary<string, string>? DailyUnits { get; set; }
}

internal sealed class OpenMeteoDaily
{
    [JsonPropertyName("time")]
    public List<string>? Time { get; set; }

    [JsonPropertyName("temperature_2m_max")]
    public List<double?>? TemperatureMax { get; set; }

    [JsonPropertyName("temperature_2m_min")]
    public List<double?>? TemperatureMin { get; set; }

    [JsonPropertyName("precipitation_sum")]
    public List<double?>? PrecipitationSum { get; set; }
}

internal sealed class OpenMeteoError
{
    [JsonPropertyName("error")]
    public bool Error { get; set; }

    [JsonPropertyName("reason")]
    public string? Reason { get; set; }
}
