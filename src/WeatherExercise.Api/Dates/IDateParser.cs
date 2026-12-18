namespace WeatherExercise.Api.Dates;

public interface IDateParser
{
    DateParseResult Parse(string input);
}
