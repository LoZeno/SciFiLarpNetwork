using System.Globalization;
using SciFiLarpNetwork.Backend.Domain.NetworkSignIn;

namespace SciFiLarpNetwork.Backend.Tests.Domain.NetworkSignIn;

public sealed class GameDaysTests
{
    private static readonly TimeOnly SixInTheMorning = new(6, 0);

    [Theory]
    [InlineData("2026-05-01T23:59", "2026-05-01")]
    [InlineData("2026-05-02T00:00", "2026-05-01")]
    [InlineData("2026-05-02T05:59", "2026-05-01")]
    [InlineData("2026-05-02T06:00", "2026-05-02")]
    [InlineData("2026-05-02T12:00", "2026-05-02")]
    public void GameDayLastsUntilTheEndHourNextMorning(string localNow, string expected)
    {
        Assert.Equal(DateOnly.Parse(expected, CultureInfo.InvariantCulture),
            GameDays.At(DateTime.Parse(localNow, CultureInfo.InvariantCulture), SixInTheMorning));
    }

    [Fact]
    public void GameDayEndingAtMidnightIsTheCalendarDate()
    {
        Assert.Equal(new DateOnly(2026, 5, 2), GameDays.At(new DateTime(2026, 5, 2, 0, 0, 0), TimeOnly.MinValue));
    }

    [Fact]
    public void GameDayEndsAtTheEndHourOfTheNextDate()
    {
        Assert.Equal(new DateTime(2026, 5, 2, 6, 0, 0), GameDays.EndOf(new DateOnly(2026, 5, 1), SixInTheMorning));
    }
}
