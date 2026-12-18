using WeatherExercise.Api.Dates;

namespace WeatherExercise.Tests;

public class DateParserTests
{
    private readonly DateParser _parser = new();

    [Theory]
    [InlineData("02/27/2021", "2021-02-27")]
    [InlineData("June 2, 2022", "2022-06-02")]
    [InlineData("Jul-13-2020", "2020-07-13")]
    [InlineData("  June 2, 2022  ", "2022-06-02")]
    [InlineData("2020-07-13", "2020-07-13")]
    public void Parse_SupportedFormats_ReturnsIsoDate(string input, string expected)
    {
        var result = _parser.Parse(input);

        Assert.True(result.IsValid);
        Assert.Equal(expected, result.IsoDate);
        Assert.Null(result.Error);
    }

    [Theory]
    [InlineData("April 31, 2022")]   // April has 30 days
    [InlineData("02/30/2021")]       // February 30 does not exist
    [InlineData("13/01/2021")]       // month 13
    [InlineData("not a date")]
    [InlineData("")]
    public void Parse_InvalidDates_ReturnsErrorWithoutThrowing(string input)
    {
        var result = _parser.Parse(input);

        Assert.False(result.IsValid);
        Assert.Null(result.IsoDate);
        Assert.False(string.IsNullOrWhiteSpace(result.Error));
    }

    [Theory]
    [InlineData("• 02/27/2021", "02/27/2021")]
    [InlineData("- June 2, 2022", "June 2, 2022")]
    [InlineData("Jul-13-2020", "Jul-13-2020")]
    public void CleanLine_RemovesListMarkersOnly(string line, string expected)
    {
        Assert.Equal(expected, DatesFileReader.CleanLine(line));
    }
}
