namespace SciFiLarpNetwork.Management.Api.HackingLog;

/// <param name="EventId">The event whose entries are listed; <see langword="null"/> when entries of every time are.</param>
/// <param name="Events">The events with game days, the latest first.</param>
internal sealed record HackingLogProperties(
    Guid? EventId,
    int PageNumber,
    int PageCount,
    long TotalCount,
    IReadOnlyList<HackingLogEventProperties> Events);
