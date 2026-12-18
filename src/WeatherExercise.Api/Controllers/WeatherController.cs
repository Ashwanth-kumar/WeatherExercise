using Microsoft.AspNetCore.Mvc;
using WeatherExercise.Api.Weather;

namespace WeatherExercise.Api.Controllers;

[ApiController]
[Route("api/weather")]
public sealed class WeatherController : ControllerBase
{
    private readonly IWeatherService _weatherService;
    private readonly ILogger<WeatherController> _logger;

    public WeatherController(IWeatherService weatherService, ILogger<WeatherController> logger)
    {
        _weatherService = weatherService;
        _logger = logger;
    }

    /// <summary>
    /// Returns weather for every valid date in dates.txt plus the list of invalid inputs.
    /// Per-date problems are reported inside each entry, so this still returns 200
    /// when some dates fail.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(WeatherReport), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<WeatherReport>> Get(CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await _weatherService.GetReportAsync(cancellationToken));
        }
        catch (FileNotFoundException ex)
        {
            _logger.LogError(ex, "Dates file is missing.");
            return Problem(title: "Dates file not found", detail: "The server could not find its dates.txt file.",
                statusCode: StatusCodes.Status500InternalServerError);
        }
    }
}
