namespace SciFiLarpNetwork.Backend.Domain.Events.HackingPlugEvents;

/// <summary>The plug got a new code, and its old one stopped working. The event holds neither.</summary>
public sealed record HackingPlugCodeRegenerated(Guid PlugId, DateTimeOffset OccurredAtUtc);
