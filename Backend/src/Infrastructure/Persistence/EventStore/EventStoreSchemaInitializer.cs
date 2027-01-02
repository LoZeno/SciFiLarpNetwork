using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

/// <summary>
/// Prepares the schema before anything else of the backend starts. After a restart of the computer the backend can start
/// before PostgreSQL, so outside development it waits for the server; until then it answers no calls.
/// </summary>
internal sealed partial class EventStoreSchemaInitializer(
    IEventStoreSchema schema,
    EventStoreSettings settings,
    TimeProvider timeProvider,
    HostStartLog hostStartLog,
    ILogger<EventStoreSchemaInitializer> logger) : IHostedService
{
    private static readonly TimeSpan FirstDelay = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan LongestDelay = TimeSpan.FromSeconds(30);

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (settings.HasUnusedMaintenanceConnection)
        {
            LogMaintenanceConnection();
        }

        try
        {
            await WaitUntilReadyAsync(cancellationToken);
        }
        catch (EventStoreStartException exception)
        {
            hostStartLog.Silence();
            LogStopped(exception.Message);
            throw;
        }
        catch (OperationCanceledException)
        {
            hostStartLog.Silence();
            throw;
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private async Task WaitUntilReadyAsync(CancellationToken cancellationToken)
    {
        var delay = FirstDelay;
        while (await FindReasonToWaitAsync(cancellationToken) is { } reason)
        {
            LogWaiting(reason, delay.TotalSeconds);
            await Task.Delay(delay, timeProvider, cancellationToken);
            delay = delay * 2 < LongestDelay ? delay * 2 : LongestDelay;
        }
    }

    /// <returns><see langword="null"/> when the schema is ready.</returns>
    private async Task<string?> FindReasonToWaitAsync(CancellationToken cancellationToken)
    {
        try
        {
            await schema.PrepareAsync(cancellationToken);
            return null;
        }
        catch (EventStoreStartException exception) when (exception.ServerIsUnavailable && settings.WaitsForServer)
        {
            return exception.Message;
        }
    }

    [LoggerMessage(
        Level = LogLevel.Critical,
        Message = "{Reason}")]
    private partial void LogStopped(string reason);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "{Reason} Trying again in {Seconds} seconds.")]
    private partial void LogWaiting(string reason, double seconds);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "ConnectionStrings:EventStoreMaintenance is in the configuration of the running backend, which never uses it. " +
                  "Remove it: only the operator who runs a schema command needs it, in that one shell.")]
    private partial void LogMaintenanceConnection();
}
