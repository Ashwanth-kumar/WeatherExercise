using System.Globalization;

namespace WeatherExercise.Api.Dates;

/// <summary>
/// Parses the date formats found in dates.txt into <see cref="DateOnly"/>.
/// Uses an explicit list of formats with TryParseExact so that impossible dates
/// (for example "April 31, 2022") are rejected instead of being silently rolled over.
/// </summary>
public sealed class DateParser : IDateParser
{
    // Supported input formats. Kept explicit (rather than DateTime.TryParse with any format)
    // so behaviour does not depend on the machine's culture settings.
    private static readonly string[] Formats =
    {
        "MM/dd/yyyy",     // 02/27/2021
        "M/d/yyyy",       // 2/27/2021
        "MMMM d, yyyy",   // June 2, 2022
        "MMMM dd, yyyy",  // June 02, 2022
        "MMM d, yyyy",    // Jun 2, 2022
        "MMM-dd-yyyy",    // Jul-13-2020
        "MMM-d-yyyy",     // Jul-3-2020
        "yyyy-MM-dd",     // 2020-07-13 (already ISO)
    };

    public DateParseResult Parse(string input)
    {
        var raw = input ?? string.Empty;
        var trimmed = raw.Trim();

        if (trimmed.Length == 0)
        {
            return DateParseResult.Invalid(raw, "Empty date value.");
        }

        if (DateOnly.TryParseExact(trimmed, Formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
        {
            return DateParseResult.Valid(trimmed, date);
        }

        return DateParseResult.Invalid(trimmed, $"'{trimmed}' is not a valid date in a supported format.");
    }
}
