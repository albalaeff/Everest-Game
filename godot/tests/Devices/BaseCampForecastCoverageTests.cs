using Everest.Content;
using Everest.Core;
using Everest.Core.Devices;
using Everest.Simulation;
using Xunit;

namespace Everest.Tests.Devices;

public sealed class BaseCampForecastCoverageTests
{
    private const double Hour = 3600;
    private static readonly TextFile Words = TextFile.Parse(ContentFiles.Text("devices.json"));

    [Theory]
    [InlineData(false, 12, "Today: clear for the rest of the day, wind up to 10 km/h. Not sure.")]
    [InlineData(false, 18, "Today: clear for the rest of the day, wind up to 10 km/h. Not sure.")]
    [InlineData(true, 12, "Сегодня: до конца дня ясно, ветер до 10 км/ч. Не уверены.")]
    [InlineData(true, 18, "Сегодня: до конца дня ясно, ветер до 10 км/ч. Не уверены.")]
    public void TheRadioDoesNotCallAStillRemainingForecastAnAllDayForecast(bool russian, int firstHour, string expected)
    {
        // Today is the expedition's second day. All earlier six-hour periods are already past.
        var periods = new List<ForecastPeriod>();
        for (var hour = firstHour; hour < 24; hour += 6)
        {
            periods.Add(new ForecastPeriod((24 + hour) * Hour, 0, HazardWeather.Clear, -8, 10));
        }

        Assert.Equal(expected, Radio(russian).ForecastOf(new ForecastDay(0, periods, Confidence.Low)));
    }

    [Theory]
    [InlineData(false, "Today: clear all day, wind up to 10 km/h. Not sure.", "Tomorrow: clear all day, wind up to 10 km/h. Not sure.")]
    [InlineData(true, "Сегодня: весь день ясно, ветер до 10 км/ч. Не уверены.", "Завтра: весь день ясно, ветер до 10 км/ч. Не уверены.")]
    public void TheRadioStillDescribesCompleteSteadyDaysAsAllDay(bool russian, string today, string tomorrow)
    {
        var radio = Radio(russian);

        Assert.Equal(today, radio.ForecastOf(FullDay(0, 24)));
        Assert.Equal(tomorrow, radio.ForecastOf(FullDay(1, 48)));
    }

    [Theory]
    [InlineData(false, "Today: clear, snow by evening, wind up to 10 km/h. Not sure.")]
    [InlineData(true, "Сегодня: ясно, к вечеру снег, ветер до 10 км/ч. Не уверены.")]
    public void TheRadioStillNamesWhenTheRemainingWeatherChanges(bool russian, string expected)
    {
        var day = new ForecastDay(0,
            [new(36 * Hour, 0, HazardWeather.Clear, -8, 10), new(42 * Hour, 0, HazardWeather.Snow, -8, 10)],
            Confidence.Low);

        Assert.Equal(expected, Radio(russian).ForecastOf(day));
    }

    private static BaseCampCalls Radio(bool russian) => new(Words.In(russian ? Language.Russian : Language.English));

    private static ForecastDay FullDay(int day, int midnight) => new(day,
        [.. Enumerable.Range(0, 4).Select(part => new ForecastPeriod((midnight + part * 6) * Hour, day, HazardWeather.Clear, -8, 10))],
        Confidence.Low);
}
