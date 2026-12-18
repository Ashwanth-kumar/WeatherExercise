using WeatherExercise.Api.Weather;

namespace WeatherExercise.Tests;

public class WeatherOptionsTests
{
    [Fact]
    public void CacheFolderName_IncludesLocationAndUnits()
    {
        Assert.Equal("32.78_-96.8_fahrenheit_inch", new WeatherOptions().CacheFolderName());
    }

    [Fact]
    public void CacheFolderName_ChangesWhenUnitsChange()
    {
        var celsius = new WeatherOptions { TemperatureUnit = "celsius", PrecipitationUnit = "mm" };

        Assert.NotEqual(new WeatherOptions().CacheFolderName(), celsius.CacheFolderName());
    }
}
