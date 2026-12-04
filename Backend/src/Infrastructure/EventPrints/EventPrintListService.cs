using Marten;
using SciFiLarpNetwork.Backend.Application.EventPrints;
using SciFiLarpNetwork.Backend.Domain.Copies;
using SciFiLarpNetwork.Backend.Domain.EventPrints;
using SciFiLarpNetwork.Backend.Domain.Events.EventPrintListEvents;
using SciFiLarpNetwork.Backend.Domain.LarpEvents;
using SciFiLarpNetwork.Backend.Infrastructure.EventPrints.EventPrintDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.LarpEvents.LarpEventDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;
using ExistingStreamIdCollisionException = Marten.Exceptions.ExistingStreamIdCollisionException;

namespace SciFiLarpNetwork.Backend.Infrastructure.EventPrints;

/// <summary>
/// The print list is its own stream, so editing it never conflicts with the event. The event and the subjects are only
/// read: a list change that races a close of the event is harmless, and the specification keeps an entry whose subject
/// is archived later, so neither stream is locked. A change that loses the race on the list itself runs again against
/// the list that won.
/// </summary>
internal sealed class EventPrintListService(AttributedSessionFactory sessions, TimeProvider timeProvider) : IEventPrintListService
{
    private const int Attempts = 5;

    public async Task<EventPrintListSummary?> GetPrintListAsync(Guid eventId, CancellationToken cancellationToken = default)
    {
        await using var query = sessions.QuerySession();
        return await query.LoadAsync<LarpEventDocument>(eventId, cancellationToken) is { } larpEvent
            ? await ToSummaryAsync(query, larpEvent, cancellationToken)
            : null;
    }

    public async Task<EventPrintResult<EventPrintListSummary>> SetEntryAsync(
        Guid eventId,
        CopySubjectKind kind,
        Guid subjectId,
        int copies,
        CancellationToken cancellationToken = default)
    {
        if (!EventPrintRules.IsValidCopyCount(copies))
        {
            return Failure(EventPrintOutcome.InvalidCopyCount);
        }

        return await ChangeAsync(eventId, async (session, _, now) =>
        {
            var subject = await EventPrintSubjects.LoadAsync(session, kind, subjectId, cancellationToken);
            return subject switch
            {
                null => (EventPrintOutcome.UnknownSubject, null),
                { IsArchived: true } => (EventPrintOutcome.SubjectArchived, null),
                _ => (EventPrintOutcome.Succeeded,
                    new EventPrintEntrySet(EventPrintIds.PrintList(eventId), eventId, kind, subjectId, copies, now))
            };
        }, cancellationToken);
    }

    public async Task<EventPrintResult<EventPrintListSummary>> RemoveEntryAsync(
        Guid eventId,
        CopySubjectKind kind,
        Guid subjectId,
        CancellationToken cancellationToken = default) =>
        await ChangeAsync(eventId, (_, list, now) => Task.FromResult<(EventPrintOutcome, object?)>(
            list?.Entries.Any(entry => entry.Kind == kind && entry.SubjectId == subjectId) == true
                ? (EventPrintOutcome.Succeeded,
                    new EventPrintEntryRemoved(EventPrintIds.PrintList(eventId), eventId, kind, subjectId, now))
                : (EventPrintOutcome.NotOnPrintList, null)), cancellationToken);

    /// <param name="decide">Checks the change against the current list and gives its event, or says why not.</param>
    /// <remarks>
    /// The list's first change starts its stream, so two first changes collide. Later changes follow Marten's command
    /// handler workflow: <c>FetchForWriting</c> on the list, then one save, which Marten rejects when the list moved on.
    /// </remarks>
    private async Task<EventPrintResult<EventPrintListSummary>> ChangeAsync(
        Guid eventId,
        Func<IDocumentSession, EventPrintListDocument?, DateTimeOffset, Task<(EventPrintOutcome Outcome, object? Change)>> decide,
        CancellationToken cancellationToken)
    {
        var listId = EventPrintIds.PrintList(eventId);
        for (var attempt = 0; attempt < Attempts; attempt++)
        {
            await using var session = sessions.OpenSession();
            switch (await session.LoadAsync<LarpEventDocument>(eventId, cancellationToken))
            {
                case null:
                    return Failure(EventPrintOutcome.NotFound);
                case { Status: LarpEventStatus.Closed }:
                    return Failure(EventPrintOutcome.EventClosed);
            }

            var stream = await session.LoadAsync<EventPrintListDocument>(listId, cancellationToken) is null
                ? null
                : await session.Events.FetchForWriting<EventPrintListDocument>(listId, cancellationToken);
            var (outcome, change) = await decide(session, stream?.Aggregate, timeProvider.GetUtcNow());
            if (change is null)
            {
                return Failure(outcome);
            }

            if (stream is null)
            {
                session.Events.StartStream<EventPrintListDocument>(listId, change);
            }
            else
            {
                stream.AppendOne(change);
            }

            if (await TrySaveAsync(session, cancellationToken))
            {
                // Once committed, a cancelled read-back must not look like a failed command.
                return new EventPrintResult<EventPrintListSummary>(EventPrintOutcome.Succeeded,
                    await GetPrintListAsync(eventId, CancellationToken.None));
            }
        }

        return Failure(EventPrintOutcome.ConcurrentChange);
    }

    private static async Task<bool> TrySaveAsync(IDocumentSession session, CancellationToken cancellationToken)
    {
        try
        {
            return await session.TrySaveChangesAsync(cancellationToken);
        }
        catch (ExistingStreamIdCollisionException)
        {
            return false;
        }
    }

    private static async Task<EventPrintListSummary> ToSummaryAsync(IQuerySession session, LarpEventDocument larpEvent,
        CancellationToken cancellationToken)
    {
        var entries = (await session.LoadAsync<EventPrintListDocument>(EventPrintIds.PrintList(larpEvent.Id), cancellationToken))
            ?.Entries ?? [];
        var subjects = await EventPrintSubjects.LoadAsync(session, entries, cancellationToken);
        return new EventPrintListSummary(
            larpEvent.Id,
            larpEvent.Number,
            larpEvent.Name,
            larpEvent.Status,
            [.. Enum.GetValues<EventPrintGroup>().Select(group => ToGroup(group, EventPrintGroups.Of(group, entries, subjects)))]);
    }

    private static EventPrintGroupSummary ToGroup(
        EventPrintGroup group,
        IReadOnlyList<(EventPrintListEntry Entry, EventPrintSubject Subject)> entries) =>
        new(
            group,
            [
                .. entries.Select(owned => new EventPrintEntrySummary(owned.Entry.Kind, owned.Entry.SubjectId, owned.Subject.Name,
                    owned.Subject.Detail, owned.Entry.Copies, owned.Subject.IsArchived))
            ],
            entries.Where(owned => !owned.Subject.IsArchived).Sum(owned => owned.Entry.Copies),
            EventPrintGroups.PrintableParts(entries).Count,
            EventPrintGroups.Fingerprint(entries));

    private static EventPrintResult<EventPrintListSummary> Failure(EventPrintOutcome outcome) => new(outcome, null);
}
