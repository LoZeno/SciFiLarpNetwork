namespace SciFiLarpNetwork.Backend.Domain.Events.HackingPlugEvents;

/// <summary>
/// The plug's card was printed with a new code, and its old code, if it had one, stopped working. The event holds neither.
/// </summary>
public sealed record HackingPlugCodeRegenerated(Guid PlugId, DateTimeOffset OccurredAtUtc);
