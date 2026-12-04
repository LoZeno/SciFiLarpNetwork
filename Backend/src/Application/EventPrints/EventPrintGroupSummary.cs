using SciFiLarpNetwork.Backend.Domain.EventPrints;

namespace SciFiLarpNetwork.Backend.Application.EventPrints;

/// <param name="Entries">Every entry of the group, archived ones included, in name order.</param>
/// <param name="CardCount">The cards a print makes: the copies of the entries that are not archived.</param>
/// <param name="PartCount">The files a print makes, each of at most 200 cards; 0 when there is nothing to print.</param>
public sealed record EventPrintGroupSummary(
    EventPrintGroup Group,
    IReadOnlyList<EventPrintEntrySummary> Entries,
    int CardCount,
    int PartCount);
