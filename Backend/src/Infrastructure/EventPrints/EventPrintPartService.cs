using Marten;
using SciFiLarpNetwork.Backend.Application.Copies;
using SciFiLarpNetwork.Backend.Application.EventPrints;
using SciFiLarpNetwork.Backend.Domain.EventPrints;
using SciFiLarpNetwork.Backend.Infrastructure.EventPrints.EventPrintDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.LarpEvents.LarpEventDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

namespace SciFiLarpNetwork.Backend.Infrastructure.EventPrints;

internal sealed class EventPrintPartService(AttributedSessionFactory sessions) : IEventPrintPartService
{
    public async Task<EventPrintResult<EventPrintPart>> GetPartAsync(
        Guid eventId,
        EventPrintGroup group,
        int part,
        string fingerprint,
        Guid? runId,
        CancellationToken cancellationToken = default)
    {
        if (runId == Guid.Empty)
        {
            return Failure(EventPrintOutcome.InvalidRunId);
        }

        await using var query = sessions.QuerySession();
        if (await query.LoadAsync<LarpEventDocument>(eventId, cancellationToken) is null)
        {
            return Failure(EventPrintOutcome.NotFound);
        }

        var entries = (await query.LoadAsync<EventPrintListDocument>(EventPrintIds.PrintList(eventId), cancellationToken))
            ?.Entries ?? [];
        var subjects = await EventPrintSubjects.LoadAsync(query, entries, cancellationToken);
        var owned = EventPrintGroups.Of(group, entries, subjects);
        if (EventPrintGroups.Fingerprint(owned) != fingerprint)
        {
            return Failure(EventPrintOutcome.UnknownPart);
        }

        var parts = EventPrintGroups.PrintableParts(owned);
        if (parts.Count == 0)
        {
            return Failure(EventPrintOutcome.NothingToPrint);
        }

        if (part < 1 || part > parts.Count)
        {
            return Failure(EventPrintOutcome.UnknownPart);
        }

        return new EventPrintResult<EventPrintPart>(EventPrintOutcome.Succeeded, new EventPrintPart(
            eventId,
            group,
            part,
            parts.Count,
            runId is { } run ? EventPrintIds.Print(run, group, part) : null,
            [.. parts[part - 1].Select(entry => new PrintLine(entry.SubjectId, entry.Copies))]));
    }

    private static EventPrintResult<EventPrintPart> Failure(EventPrintOutcome outcome) => new(outcome, null);
}
