using Marten;
using SciFiLarpNetwork.Backend.Application.HackingLog;
using SciFiLarpNetwork.Backend.Application.NetworkSignIn;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Infrastructure.HackingLog.HackingLogDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.LarpEvents.LarpEventDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

namespace SciFiLarpNetwork.Backend.Infrastructure.HackingLog;

internal sealed class HackingLogService(AttributedSessionFactory sessions, IGameDayClock gameDays) : IHackingLogService
{
    public async Task<HackingLogPage> GetEntriesAsync(HackingLogQuery query, CancellationToken cancellationToken = default)
    {
        await using var session = sessions.QuerySession();
        var events = await EventsAsync(session, cancellationToken);
        var eventId = query.AllEvents ? null : query.EventId ?? DefaultEvent(events)?.EventId;
        var eventDays = eventId is null
            ? null
            : events.FirstOrDefault(larpEvent => larpEvent.EventId == eventId)?.Days ?? [];
        if (eventDays is { Count: 0 })
        {
            return new HackingLogPage([], 1, 1, 0, eventId, events);
        }

        var page = await Filtered(session.Query<HackingLogEntryDocument>(), query, eventDays)
            .OrderByDescending(entry => entry.OccurredAtUtc)
            .ThenByDescending(entry => entry.Sequence)
            .ToExistingPageAsync(query.PageNumber, HackingLogPage.PageSize, cancellationToken);
        var names = await HackingLogNames.LoadAsync(session, [.. page], cancellationToken);
        return new HackingLogPage([.. page.Select(names.Describe)], (int)page.PageNumber, Math.Max(1, (int)page.PageCount),
            page.TotalItemCount, eventId, events);
    }

    /// <returns>The event of the current game day or, without one, the last event before it.</returns>
    private HackingLogEvent? DefaultEvent(IReadOnlyList<HackingLogEvent> events)
    {
        var today = gameDays.Current().Date;
        return events
            .Where(larpEvent => larpEvent.Days[0] <= today)
            .OrderByDescending(larpEvent => larpEvent.Days.Last(day => day <= today))
            .ThenByDescending(larpEvent => larpEvent.Number)
            .FirstOrDefault();
    }

    private IQueryable<HackingLogEntryDocument> Filtered(IQueryable<HackingLogEntryDocument> entries, HackingLogQuery query,
        IReadOnlyList<DateOnly>? eventDays)
    {
        if (eventDays is not null)
        {
            entries = InGameDays(entries, eventDays);
        }

        if (query.Day is { } day)
        {
            entries = InGameDays(entries, [day]);
        }

        if (query.CharacterId is { } characterId)
        {
            entries = entries.Where(entry => entry.CharacterId == characterId);
        }

        if (query.OnlyGameMasters)
        {
            entries = entries.Where(entry => entry.AdministratorId != null);
        }

        if (query.NetworkId is { } networkId)
        {
            entries = entries.Where(entry => entry.NetworkId == networkId);
        }

        if (query.Kind is { } kind)
        {
            entries = entries.Where(entry => entry.Kind == kind);
        }

        if (query.DatapadId is { } datapadId)
        {
            entries = entries.Where(entry => entry.DatapadId == datapadId);
        }

        if (query.BreachId is { } breachId)
        {
            entries = entries.Where(entry => entry.BreachId == breachId);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = CatalogNames.Normalize(query.Search);
            entries = entries.Where(entry => entry.NormalizedTargetName.Contains(search));
        }

        return entries;
    }

    /// <param name="days">At least one day, in date order.</param>
    private IQueryable<HackingLogEntryDocument> InGameDays(IQueryable<HackingLogEntryDocument> entries,
        IReadOnlyList<DateOnly> days)
    {
        var start = gameDays.SpanOf(days[0]).StartsAtUtc;
        var end = gameDays.SpanOf(days[^1]).EndsAtUtc;
        entries = entries.Where(entry => entry.ListedUnderUtc >= start && entry.ListedUnderUtc < end);
        foreach (var (before, after) in days.Zip(days.Skip(1)).Where(pair => pair.First.AddDays(1) < pair.Second))
        {
            var breakStart = gameDays.SpanOf(before).EndsAtUtc;
            var breakEnd = gameDays.SpanOf(after).StartsAtUtc;
            entries = entries.Where(entry => entry.ListedUnderUtc < breakStart || entry.ListedUnderUtc >= breakEnd);
        }

        return entries;
    }

    private static async Task<IReadOnlyList<HackingLogEvent>> EventsAsync(IQuerySession session,
        CancellationToken cancellationToken)
    {
        var events = await session.Query<LarpEventDocument>()
            .Where(larpEvent => larpEvent.FirstDayNumber != null)
            .OrderByDescending(larpEvent => larpEvent.FirstDayNumber)
            .ThenByDescending(larpEvent => larpEvent.Number)
            .Select(larpEvent => new { larpEvent.Id, larpEvent.Number, larpEvent.Name, larpEvent.Days })
            .ToListAsync(cancellationToken);
        return
        [
            .. events.Select(larpEvent => new HackingLogEvent(larpEvent.Id, larpEvent.Number, larpEvent.Name,
                [.. larpEvent.Days.Select(day => day.Date)]))
        ];
    }
}
