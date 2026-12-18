using Microsoft.Extensions.Options;
using WeatherExercise.Api.Dates;
using WeatherExercise.Api.Storage;
using WeatherExercise.Api.Weather;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddProblemDetails();

builder.Services.Configure<WeatherOptions>(builder.Configuration.GetSection(WeatherOptions.SectionName));

// Relative paths in config are resolved against the API project's folder (the content root),
// so the app behaves the same from Visual Studio and from `dotnet run`.
string ResolvePath(string path) =>
    Path.IsPathRooted(path) ? path : Path.Combine(builder.Environment.ContentRootPath, path);

builder.Services.AddSingleton<IDateParser, DateParser>();
builder.Services.AddSingleton<IDatesFileReader>(sp =>
    new DatesFileReader(ResolvePath(sp.GetRequiredService<IOptions<WeatherOptions>>().Value.DatesFilePath)));
builder.Services.AddSingleton<IWeatherStore>(sp =>
{
    var options = sp.GetRequiredService<IOptions<WeatherOptions>>().Value;
    return new FileWeatherStore(
        Path.Combine(ResolvePath(options.DataDirectory), options.CacheFolderName()),
        sp.GetRequiredService<ILogger<FileWeatherStore>>());
});

builder.Services.AddHttpClient<IWeatherClient, OpenMeteoClient>((sp, client) =>
{
    var options = sp.GetRequiredService<IOptions<WeatherOptions>>().Value;
    client.BaseAddress = new Uri(options.BaseUrl);
    client.Timeout = TimeSpan.FromSeconds(options.RequestTimeoutSeconds);
});

builder.Services.AddScoped<IWeatherService, WeatherService>();

// Only needed if the UI is served from a different origin without the Vite dev proxy.
const string UiCorsPolicy = "ui";
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? Array.Empty<string>();
builder.Services.AddCors(options =>
    options.AddPolicy(UiCorsPolicy, policy => policy.WithOrigins(allowedOrigins).AllowAnyHeader().WithMethods("GET")));

var app = builder.Build();

app.UseExceptionHandler();
app.UseCors(UiCorsPolicy);
app.MapControllers();

app.Run();

// Exposed for integration tests (WebApplicationFactory).
public partial class Program;
