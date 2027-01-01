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

        var delay = FirstDelay;
        while (!await TryPrepareAsync(cancellationToken))
        {
            LogWaiting(delay.TotalSeconds);
            await Task.Delay(delay, timeProvider, cancellationToken);
            delay = delay * 2 < LongestDelay ? delay * 2 : LongestDelay;
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private async Task<bool> TryPrepareAsync(CancellationToken cancellationToken)
    {
        try
        {
            await schema.PrepareAsync(cancellationToken);
            return true;
        }
        catch (EventStoreStartException exception) when (exception.ServerIsUnavailable && settings.WaitsForServer)
        {
            return false;
        }
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "The database server cannot be reached or is still starting. Trying again in {Seconds} seconds.")]
    private partial void LogWaiting(double seconds);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "ConnectionStrings:EventStoreMaintenance is in the configuration of the running backend, which never uses it. " +
                  "Remove it: only the operator who runs a schema command needs it, in that one shell.")]
    private partial void LogMaintenanceConnection();
}
