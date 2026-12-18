using System.Globalization;

namespace WeatherExercise.Api.Dates;

/// <summary>
/// Outcome of parsing one line from the dates file.
/// Exactly one of <see cref="Date"/> or <see cref="Error"/> is set.
/// </summary>
public sealed record DateParseResult(string RawInput, DateOnly? Date, string? Error)
{
    public bool IsValid => Date is not null;

    /// <summary>ISO 8601 date (yyyy-MM-dd), or null when the input was invalid.</summary>
    public string? IsoDate => Date?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static DateParseResult Valid(string raw, DateOnly date) => new(raw, date, null);

    public static DateParseResult Invalid(string raw, string error) => new(raw, null, error);
}
