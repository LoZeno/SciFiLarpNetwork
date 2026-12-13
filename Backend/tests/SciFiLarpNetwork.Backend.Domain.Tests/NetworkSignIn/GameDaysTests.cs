using System.Globalization;
using SciFiLarpNetwork.Backend.Domain.NetworkSignIn;

namespace SciFiLarpNetwork.Backend.Tests.Domain.NetworkSignIn;

public sealed class GameDaysTests
{
    private static readonly TimeOnly SixInTheMorning = new(6, 0);
    private static readonly TimeOnly HalfPastTwo = new(2, 30);

    private static TimeZoneInfo Rome => TimeZoneInfo.FindSystemTimeZoneById("Europe/Rome");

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

    [Fact]
    public void GameDayEndIsConvertedFromTheZonesLocalTime()
    {
        Assert.Equal(new DateTimeOffset(2026, 7, 11, 4, 0, 0, TimeSpan.Zero),
            GameDays.EndOfInUtc(new DateOnly(2026, 7, 10), SixInTheMorning, Rome));
    }

    [Fact]
    public void GameDayEndSkippedBySpringForwardMovesToTheFirstTimeAfterTheGap()
    {
        Assert.Equal(new DateTimeOffset(2026, 3, 29, 1, 0, 0, TimeSpan.Zero),
            GameDays.EndOfInUtc(new DateOnly(2026, 3, 28), HalfPastTwo, Rome));
    }

    [Fact]
    public void GameDayEndRepeatedByFallBackIsTheLaterStandardTime()
    {
        Assert.Equal(new DateTimeOffset(2026, 10, 25, 1, 30, 0, TimeSpan.Zero),
            GameDays.EndOfInUtc(new DateOnly(2026, 10, 24), HalfPastTwo, Rome));
    }
}
