namespace SciFiLarpNetwork.Management.Api.HackingLog;

/// <param name="Days">The game days of the event in date order.</param>
internal sealed record HackingLogEventProperties(Guid EventId, int Number, string Name, IReadOnlyList<DateOnly> Days);
