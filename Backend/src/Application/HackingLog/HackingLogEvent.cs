namespace SciFiLarpNetwork.Backend.Application.HackingLog;

/// <param name="Days">The game days of the event in date order.</param>
public sealed record HackingLogEvent(Guid EventId, int Number, string Name, IReadOnlyList<DateOnly> Days);
