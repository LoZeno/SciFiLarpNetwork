using JasperFx.Events;
using JasperFx.Events.Daemon;
using Marten;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

/// <summary>
/// Heals every stream whose event an async projection skipped. A skipped projection error only drops the event from
/// the read model; FetchForWriting still folds it and fails again, which would block every later write to the stream.
/// Marten's recipe (docs, "Marking Events as Skipped") is to mark the event skipped and rebuild the stream's document.
/// </summary>
internal sealed partial class FailedEventSkipper(IDocumentStore documentStore, ILogger<FailedEventSkipper> logger)
    : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(2);

    private readonly HashSet<long> healedSequences = [];

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await HealNewDeadLettersAsync(stoppingToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                LogHealingFailed(exception);
            }
        }
    }

    private async Task HealNewDeadLettersAsync(CancellationToken cancellationToken)
    {
        await using var session = documentStore.QuerySession();
        var deadLetters = await session.Query<DeadLetterEvent>().ToListAsync(cancellationToken);
        foreach (var deadLetter in deadLetters.Where(deadLetter => !healedSequences.Contains(deadLetter.EventSequence)))
        {
            await HealAsync(session, deadLetter, cancellationToken);
            healedSequences.Add(deadLetter.EventSequence);
        }
    }

    private async Task HealAsync(IQuerySession session, DeadLetterEvent deadLetter, CancellationToken cancellationToken)
    {
        var streamId = await session.Events.QueryAllRawEvents()
            .Where(storedEvent => storedEvent.Sequence == deadLetter.EventSequence)
            .Select(storedEvent => storedEvent.StreamId)
            .SingleAsync(cancellationToken);
        await documentStore.Storage.Database.MarkEventsAsSkipped([deadLetter.EventSequence], cancellationToken);
        await ((IEventStore)documentStore).RebuildSingleStreamAsync(deadLetter.ProjectionName, streamId, tenantId: null,
            cancellationToken);
        LogHealed(deadLetter.EventSequence, deadLetter.ProjectionName, streamId);
    }

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "Marked event {Sequence} skipped and rebuilt {Projection} stream {StreamId}, so writes to it go on.")]
    private partial void LogHealed(long sequence, string projection, Guid streamId);

    [LoggerMessage(Level = LogLevel.Error, Message = "Could not heal a stream after a skipped event; will try again.")]
    private partial void LogHealingFailed(Exception exception);
}
