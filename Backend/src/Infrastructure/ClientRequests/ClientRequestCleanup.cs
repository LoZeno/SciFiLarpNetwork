using Marten;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SciFiLarpNetwork.Backend.Infrastructure.ClientRequests.ClientRequestDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.ClientRequests;

/// <summary>Deletes client request ids older than <see cref="KeptFor"/>, at start-up and once a day.</summary>
public sealed partial class ClientRequestCleanup(
    IDocumentStore store,
    TimeProvider timeProvider,
    ILogger<ClientRequestCleanup> logger) : BackgroundService
{
    public static readonly TimeSpan KeptFor = TimeSpan.FromDays(7);

    private static readonly TimeSpan Interval = TimeSpan.FromDays(1);

    public async Task DeleteExpiredAsync(CancellationToken cancellationToken)
    {
        var oldest = timeProvider.GetUtcNow() - KeptFor;
        await using var session = store.LightweightSession();
        session.DeleteWhere<ClientRequestDocument>(request => request.SavedAtUtc < oldest);
        await session.SaveChangesAsync(cancellationToken);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval, timeProvider);
        do
        {
            await TryDeleteExpiredAsync(stoppingToken);
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    /// <summary>A failed clean-up only leaves old ids for the next one, so it never stops the server.</summary>
    private async Task TryDeleteExpiredAsync(CancellationToken cancellationToken)
    {
        try
        {
            await DeleteExpiredAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogFailed(exception);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Deleting old client request ids failed; the next clean-up tries again.")]
    private partial void LogFailed(Exception exception);
}
