using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using WeatherExercise.Api.Weather;

namespace WeatherExercise.Tests;

public class OpenMeteoClientTests
{
    private const string SampleResponse = """
        {
          "latitude": 32.77,
          "longitude": -96.8,
          "daily_units": { "time": "iso8601", "temperature_2m_max": "°F", "temperature_2m_min": "°F", "precipitation_sum": "inch" },
          "daily": {
            "time": ["2021-02-27"],
            "temperature_2m_max": [61.5],
            "temperature_2m_min": [44.2],
            "precipitation_sum": [0.12]
          }
        }
        """;

    private static readonly DateOnly Date = new(2021, 2, 27);

    private static OpenMeteoClient CreateClient(FakeHttpMessageHandler handler, int maxRetries = 2)
    {
        var options = new WeatherOptions { MaxRetries = maxRetries };
        var http = new HttpClient(handler) { BaseAddress = new Uri(options.BaseUrl) };
        return new OpenMeteoClient(http, options, NullLogger<OpenMeteoClient>.Instance, TimeSpan.Zero);
    }

    [Fact]
    public async Task ValidResponse_ReturnsWeatherValues()
    {
        var handler = new FakeHttpMessageHandler().Returns(HttpStatusCode.OK, SampleResponse);

        var result = await CreateClient(handler).GetDailyWeatherAsync(Date);

        Assert.True(result.IsSuccess);
        Assert.Equal("2021-02-27", result.Weather!.Date);
        Assert.Equal(44.2, result.Weather.MinTemperature);
        Assert.Equal(61.5, result.Weather.MaxTemperature);
        Assert.Equal(0.12, result.Weather.Precipitation);
        Assert.Equal("°F", result.Weather.TemperatureUnit);
    }

    [Fact]
    public async Task Request_ContainsDateLocationAndDailyFields()
    {
        var handler = new FakeHttpMessageHandler().Returns(HttpStatusCode.OK, SampleResponse);

        await CreateClient(handler).GetDailyWeatherAsync(Date);

        var url = handler.Requests.Single().RequestUri!.ToString();
        Assert.Contains("/v1/archive", url);
        Assert.Contains("start_date=2021-02-27", url);
        Assert.Contains("end_date=2021-02-27", url);
        Assert.Contains("latitude=32.78", url);
        Assert.Contains("longitude=-96.8", url);
        Assert.Contains("temperature_2m_max", url);
        Assert.Contains("temperature_2m_min", url);
        Assert.Contains("precipitation_sum", url);
    }

    [Fact]
    public async Task EmptyDailyData_ReturnsFailure()
    {
        var handler = new FakeHttpMessageHandler()
            .Returns(HttpStatusCode.OK, """{ "daily": { "time": [], "temperature_2m_max": [], "temperature_2m_min": [], "precipitation_sum": [] } }""");

        var result = await CreateClient(handler).GetDailyWeatherAsync(Date);

        Assert.False(result.IsSuccess);
        Assert.Contains("No weather data", result.Error);
    }

    [Fact]
    public async Task AllValuesNull_ReturnsFailure()
    {
        var handler = new FakeHttpMessageHandler()
            .Returns(HttpStatusCode.OK, """{ "daily": { "time": ["2021-02-27"], "temperature_2m_max": [null], "temperature_2m_min": [null], "precipitation_sum": [null] } }""");

        var result = await CreateClient(handler).GetDailyWeatherAsync(Date);

        Assert.False(result.IsSuccess);
        Assert.Contains("no recorded values", result.Error);
    }

    [Fact]
    public async Task BadRequest_ReturnsApiReasonWithoutRetrying()
    {
        var handler = new FakeHttpMessageHandler()
            .Returns(HttpStatusCode.BadRequest, """{ "error": true, "reason": "Parameter 'start_date' is out of allowed range" }""");

        var result = await CreateClient(handler).GetDailyWeatherAsync(Date);

        Assert.False(result.IsSuccess);
        Assert.Contains("out of allowed range", result.Error);
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task ServerError_IsRetriedThenSucceeds()
    {
        var handler = new FakeHttpMessageHandler()
            .Returns(HttpStatusCode.ServiceUnavailable, "")
            .Returns(HttpStatusCode.OK, SampleResponse);

        var result = await CreateClient(handler).GetDailyWeatherAsync(Date);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, handler.Requests.Count);
    }

    [Fact]
    public async Task NetworkFailure_AfterRetries_ReturnsFailure()
    {
        var handler = new FakeHttpMessageHandler()
            .Throws(new HttpRequestException("Connection refused"))
            .Throws(new HttpRequestException("Connection refused"));

        var result = await CreateClient(handler, maxRetries: 1).GetDailyWeatherAsync(Date);

        Assert.False(result.IsSuccess);
        Assert.Contains("Could not reach the weather API", result.Error);
        Assert.False(result.Error!.Contains("Connection refused"), "Raw exception text must not leak to clients.");
        Assert.Equal(2, handler.Requests.Count);
    }

    [Fact]
    public async Task MalformedJson_ReturnsFailure()
    {
        var handler = new FakeHttpMessageHandler().Returns(HttpStatusCode.OK, "<html>not json</html>");

        var result = await CreateClient(handler).GetDailyWeatherAsync(Date);

        Assert.False(result.IsSuccess);
        Assert.Contains("could not be read", result.Error);
    }
}
