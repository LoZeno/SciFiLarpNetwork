using SciFiLarpNetwork.Backend.Application.HackingLog;

namespace SciFiLarpNetwork.Backend.Api.HackingLog;

/// <param name="EventId">The event whose entries are listed; <see langword="null"/> when entries of every time are.</param>
/// <param name="Events">The events with game days, the latest first.</param>
public sealed record HackingLogProperties(
    string Title,
    string Description,
    Guid? EventId,
    int PageNumber,
    int PageCount,
    long TotalCount,
    IReadOnlyList<HackingLogEvent> Events);
