using System.Globalization;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SciFiLarpNetwork.Backend.Application.NetworkSignIn;

namespace SciFiLarpNetwork.Backend.Infrastructure.NetworkSignIn;

/// <summary>
/// On start, logs the game-day end hour, the time zone that decides it and the end of the current game day. The zone
/// is the host's own, which a container often sets to UTC; the log line lets an operator see that before play starts.
/// </summary>
internal sealed partial class GameDayStartupLog(
    IGameDayClock clock,
    TimeProvider timeProvider,
    TimeOnly endsAt,
    ILogger<GameDayStartupLog> logger) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (!logger.IsEnabled(LogLevel.Information))
        {
            return Task.CompletedTask;
        }

        var gameDay = clock.Current();
        var endHour = endsAt.ToString("HH:mm", CultureInfo.InvariantCulture);
        var date = gameDay.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var endsAtUtc = gameDay.EndsAtUtc.ToString("O", CultureInfo.InvariantCulture);
        LogGameDay(endHour, timeProvider.LocalTimeZone.Id, date, endsAtUtc);
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Game days end at {EndsAt} in the time zone {TimeZone}; the current game day, {GameDay}, ends at {EndsAtUtc}.")]
    private partial void LogGameDay(string endsAt, string timeZone, string gameDay, string endsAtUtc);
}
