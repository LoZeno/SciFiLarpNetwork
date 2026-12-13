namespace SciFiLarpNetwork.Backend.Domain.NetworkSignIn;

/// <summary>
/// Game days do not end at midnight, because play runs into the night: a game day ends at a set hour the next morning.
/// All times are local wall-clock times.
/// </summary>
public static class GameDays
{
    /// <summary>The game day at <paramref name="localNow"/>: before <paramref name="endsAt"/>, still the previous date.</summary>
    public static DateOnly At(DateTime localNow, TimeOnly endsAt)
    {
        var date = DateOnly.FromDateTime(localNow);
        return TimeOnly.FromDateTime(localNow) < endsAt ? date.AddDays(-1) : date;
    }

    /// <summary>The local time <paramref name="gameDay"/> ends: <paramref name="endsAt"/> on the next date.</summary>
    public static DateTime EndOf(DateOnly gameDay, TimeOnly endsAt) => gameDay.AddDays(1).ToDateTime(endsAt);

    /// <summary>
    /// The UTC instant <paramref name="gameDay"/> ends in <paramref name="zone"/>. An end time skipped by a clock change
    /// moves to the first local time after the gap; an end time repeated by a clock change is the later, standard time.
    /// </summary>
    public static DateTimeOffset EndOfInUtc(DateOnly gameDay, TimeOnly endsAt, TimeZoneInfo zone)
    {
        var time = DateTime.SpecifyKind(EndOf(gameDay, endsAt), DateTimeKind.Unspecified);
        while (zone.IsInvalidTime(time))
        {
            time = time.AddMinutes(1);
        }

        return new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(time, zone), TimeSpan.Zero);
    }
}
