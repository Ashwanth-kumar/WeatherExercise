using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using WeatherExercise.Api.Dates;
using WeatherExercise.Api.Storage;
using WeatherExercise.Api.Weather;

namespace WeatherExercise.Tests;

public class WeatherServiceTests
{
    private sealed class FakeDatesReader : IDatesFileReader
    {
        private readonly IReadOnlyList<string> _lines;
        public FakeDatesReader(params string[] lines) => _lines = lines;
        public Task<IReadOnlyList<string>> ReadLinesAsync(CancellationToken ct = default) => Task.FromResult(_lines);
    }

    private sealed class InMemoryStore : IWeatherStore
    {
        public Dictionary<DateOnly, DailyWeather> Items { get; } = new();
        public Task<DailyWeather?> TryGetAsync(DateOnly date, CancellationToken ct = default) =>
            Task.FromResult(Items.TryGetValue(date, out var w) ? w : null);
        public Task SaveAsync(DateOnly date, DailyWeather weather, CancellationToken ct = default)
        {
            Items[date] = weather;
            return Task.CompletedTask;
        }
    }

    private sealed class ReadOnlyStore : IWeatherStore
    {
        public Task<DailyWeather?> TryGetAsync(DateOnly date, CancellationToken ct = default) =>
            Task.FromResult<DailyWeather?>(null);
        public Task SaveAsync(DateOnly date, DailyWeather weather, CancellationToken ct = default) =>
            throw new UnauthorizedAccessException("Access to the path is denied.");
    }

    private sealed class FakeClient : IWeatherClient
    {
        public List<DateOnly> Calls { get; } = new();
        public HashSet<DateOnly> FailingDates { get; } = new();
        public HashSet<DateOnly> MissingPrecipitationDates { get; } = new();

        public Task<WeatherFetchResult> GetDailyWeatherAsync(DateOnly date, CancellationToken ct = default)
        {
            lock (Calls) { Calls.Add(date); }
            if (FailingDates.Contains(date))
            {
                return Task.FromResult(WeatherFetchResult.Failure("Weather API returned 503"));
            }

            var weather = Weather(date);
            if (MissingPrecipitationDates.Contains(date))
            {
                weather = weather with { Precipitation = null };
            }

            return Task.FromResult(WeatherFetchResult.Success(weather));
        }
    }

    private static DailyWeather Weather(DateOnly date) =>
        new(date.ToString("yyyy-MM-dd"), "Dallas, TX", 50, 70, 0.1, "°F", "inch", DateTimeOffset.UtcNow);

    private static WeatherService CreateService(IDatesFileReader reader, IWeatherStore store, IWeatherClient client) =>
        new(reader, new DateParser(), store, client, Options.Create(new WeatherOptions()), NullLogger<WeatherService>.Instance);

    [Fact]
    public async Task InvalidDate_IsReportedAndNotFetched()
    {
        var client = new FakeClient();
        var service = CreateService(new FakeDatesReader("02/27/2021", "April 31, 2022"), new InMemoryStore(), client);

        var report = await service.GetReportAsync();

        Assert.Single(report.Entries);
        Assert.Equal("2021-02-27", report.Entries[0].Date);
        Assert.Single(report.InvalidDates);
        Assert.Equal("April 31, 2022", report.InvalidDates[0].Input);
        Assert.Single(client.Calls);
    }

    [Fact]
    public async Task StoredDate_IsServedFromCacheWithoutCallingApi()
    {
        var store = new InMemoryStore();
        store.Items[new DateOnly(2022, 6, 2)] = Weather(new DateOnly(2022, 6, 2));
        var client = new FakeClient();
        var service = CreateService(new FakeDatesReader("June 2, 2022"), store, client);

        var report = await service.GetReportAsync();

        Assert.Equal(WeatherSource.Cache, report.Entries[0].Source);
        Assert.Empty(client.Calls);
    }

    [Fact]
    public async Task FetchedDate_IsStoredForNextTime()
    {
        var store = new InMemoryStore();
        var service = CreateService(new FakeDatesReader("Jul-13-2020"), store, new FakeClient());

        var report = await service.GetReportAsync();

        Assert.Equal(WeatherSource.Api, report.Entries[0].Source);
        Assert.True(store.Items.ContainsKey(new DateOnly(2020, 7, 13)));
    }

    [Fact]
    public async Task PartialData_IsReturnedButNotStored()
    {
        var store = new InMemoryStore();
        var client = new FakeClient();
        client.MissingPrecipitationDates.Add(new DateOnly(2020, 7, 13));
        var service = CreateService(new FakeDatesReader("Jul-13-2020"), store, client);

        var report = await service.GetReportAsync();

        Assert.Equal(WeatherStatus.Ok, report.Entries[0].Status);
        Assert.Null(report.Entries[0].Precipitation);
        Assert.Empty(store.Items);
    }

    [Fact]
    public async Task RecentDate_IsReturnedButNotStored()
    {
        var store = new InMemoryStore();
        var yesterday = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1);
        var service = CreateService(new FakeDatesReader(yesterday.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture)), store, new FakeClient());

        var report = await service.GetReportAsync();

        Assert.Equal(WeatherStatus.Ok, report.Entries[0].Status);
        Assert.Empty(store.Items);
    }

    [Fact]
    public async Task StoreWithoutWriteAccess_StillReturnsFetchedWeather()
    {
        var service = CreateService(new FakeDatesReader("Jul-13-2020"), new ReadOnlyStore(), new FakeClient());

        var report = await service.GetReportAsync();

        Assert.Equal(WeatherStatus.Ok, report.Entries[0].Status);
    }

    [Fact]
    public async Task FailedFetch_ReturnsErrorEntryAndIsNotStored()
    {
        var store = new InMemoryStore();
        var client = new FakeClient();
        client.FailingDates.Add(new DateOnly(2021, 2, 27));
        var service = CreateService(new FakeDatesReader("02/27/2021", "June 2, 2022"), store, client);

        var report = await service.GetReportAsync();

        var failed = Assert.Single(report.Entries, e => e.Date == "2021-02-27");
        Assert.Equal(WeatherStatus.Error, failed.Status);
        Assert.Contains("503", failed.Error);
        Assert.False(store.Items.ContainsKey(new DateOnly(2021, 2, 27)));

        var ok = Assert.Single(report.Entries, e => e.Date == "2022-06-02");
        Assert.Equal(WeatherStatus.Ok, ok.Status);
    }

    [Fact]
    public async Task SameDateInTwoFormats_IsFetchedOnce()
    {
        var client = new FakeClient();
        var service = CreateService(new FakeDatesReader("02/27/2021", "2021-02-27"), new InMemoryStore(), client);

        var report = await service.GetReportAsync();

        Assert.Single(report.Entries);
        Assert.Single(client.Calls);
    }

    [Fact]
    public async Task Entries_KeepTheOrderOfTheDatesFile()
    {
        var service = CreateService(new FakeDatesReader("June 2, 2022", "02/27/2021", "Jul-13-2020"), new InMemoryStore(), new FakeClient());

        var report = await service.GetReportAsync();

        Assert.Equal("2022-06-02", report.Entries[0].Date);
        Assert.Equal("2021-02-27", report.Entries[1].Date);
        Assert.Equal("2020-07-13", report.Entries[2].Date);
    }
}
