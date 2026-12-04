using SciFiLarpNetwork.Backend.Domain.LarpEvents;

namespace SciFiLarpNetwork.Backend.Application.EventPrints;

/// <summary>An event's print list.</summary>
/// <param name="Groups">The four groups, always all of them, in the order of
/// <see cref="Domain.EventPrints.EventPrintGroup"/>.</param>
public sealed record EventPrintListSummary(
    Guid EventId,
    int EventNumber,
    string EventName,
    LarpEventStatus EventStatus,
    IReadOnlyList<EventPrintGroupSummary> Groups);
