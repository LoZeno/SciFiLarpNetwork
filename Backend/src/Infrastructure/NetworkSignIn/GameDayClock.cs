using System.Globalization;
using Microsoft.Extensions.Configuration;
using SciFiLarpNetwork.Backend.Application.NetworkSignIn;
using SciFiLarpNetwork.Backend.Domain.NetworkSignIn;

namespace SciFiLarpNetwork.Backend.Infrastructure.NetworkSignIn;

/// <summary>Works out the game day in the server's local time zone.</summary>
internal sealed class GameDayClock(TimeProvider timeProvider, TimeOnly endsAt) : IGameDayClock
{
    public const string EndsAtSetting = "Events:GameDayEndsAt";
    private const string EndsAtFormat = "HH:mm";
    private static readonly TimeOnly DefaultEndsAt = new(6, 0);

    public GameDay Current()
    {
        var zone = timeProvider.LocalTimeZone;
        var localNow = TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), zone).DateTime;
        var date = GameDays.At(localNow, endsAt);
        return new GameDay(date, ToUtc(GameDays.EndOf(date, endsAt), zone));
    }

    /// <summary>Reads <c>Events:GameDayEndsAt</c>, an <c>HH:mm</c> time; an invalid value stops the server at start-up.</summary>
    public static TimeOnly ReadEndsAt(IConfiguration configuration)
    {
        var value = configuration[EndsAtSetting];
        if (string.IsNullOrWhiteSpace(value))
        {
            return DefaultEndsAt;
        }

        return TimeOnly.TryParseExact(value, EndsAtFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var time)
            ? time
            : throw new InvalidOperationException(
                $"The setting {EndsAtSetting} must be a time written as {EndsAtFormat}, for example 06:00; it is '{value}'.");
    }

    /// <summary>A local end time skipped by a clock change moves to the first local time after the gap.</summary>
    private static DateTimeOffset ToUtc(DateTime localTime, TimeZoneInfo zone)
    {
        var time = DateTime.SpecifyKind(localTime, DateTimeKind.Unspecified);
        while (zone.IsInvalidTime(time))
        {
            time = time.AddMinutes(1);
        }

        return new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(time, zone), TimeSpan.Zero);
    }
}
