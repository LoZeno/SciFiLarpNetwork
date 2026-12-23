namespace SciFiLarpNetwork.Backend.Api.PlayerLive;

/// <summary>
/// Checks every open player connection at least once a minute and closes those whose session ended, so a connection
/// that hears no signal still closes when its game day ends or its card is printed again.
/// </summary>
public sealed partial class PlayerConnectionSweep(
    PlayerConnections connections,
    PlayerSessionCheck sessions,
    TimeProvider timeProvider,
    ILogger<PlayerConnectionSweep> logger) : BackgroundService
{
    public static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);

    /// <summary>Closes each open connection whose session ended.</summary>
    public async Task SweepAsync(CancellationToken cancellationToken)
    {
        foreach (var connection in connections.Current)
        {
            if (!await sessions.IsCurrentAsync(connection, cancellationToken))
            {
                connections.Close(connection);
            }
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval, timeProvider);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await SweepAsync(stoppingToken);
            }
            catch (Exception failure) when (failure is not OperationCanceledException)
            {
                LogSweepFailed(failure);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not check the open player connections; trying again next minute.")]
    private partial void LogSweepFailed(Exception exception);
}
