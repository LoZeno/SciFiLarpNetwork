namespace SciFiLarpNetwork.Backend.Application.HackingLog;

/// <param name="Entries">The newest entry first.</param>
/// <param name="EventId">The event whose entries are listed; <see langword="null"/> when entries of every time are.</param>
/// <param name="Events">The events with game days, the latest first.</param>
public sealed record HackingLogPage(
    IReadOnlyList<HackingLogEntry> Entries,
    int PageNumber,
    int PageCount,
    long TotalCount,
    Guid? EventId,
    IReadOnlyList<HackingLogEvent> Events)
{
    public const int PageSize = 50;
}
