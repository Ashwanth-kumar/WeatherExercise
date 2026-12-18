namespace WeatherExercise.Api.Dates;

public interface IDatesFileReader
{
    /// <summary>Reads the non-empty date lines from the configured file.</summary>
    Task<IReadOnlyList<string>> ReadLinesAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Reads raw date strings from a text file, one per line.
/// Blank lines are skipped and leading list markers ("•", "-", "*") are removed
/// so the file can be written as a simple bulleted list.
/// </summary>
public sealed class DatesFileReader : IDatesFileReader
{
    private static readonly char[] ListMarkers = { '•', '-', '*' };
    private readonly string _path;

    public DatesFileReader(string path)
    {
        _path = path;
    }

    public async Task<IReadOnlyList<string>> ReadLinesAsync(CancellationToken cancellationToken = default)
    {
        if (!File.Exists(_path))
        {
            throw new FileNotFoundException($"Dates file not found: {_path}", _path);
        }

        var lines = await File.ReadAllLinesAsync(_path, cancellationToken);

        return lines
            .Select(CleanLine)
            .Where(line => line.Length > 0)
            .ToList();
    }

    internal static string CleanLine(string line)
    {
        var trimmed = line.Trim();

        // Only strip a marker when it is followed by whitespace, so "Jul-13-2020" keeps its dashes.
        if (trimmed.Length > 1 && ListMarkers.Contains(trimmed[0]) && char.IsWhiteSpace(trimmed[1]))
        {
            trimmed = trimmed[1..].Trim();
        }

        return trimmed;
    }
}
