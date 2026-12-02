namespace SciFiLarpNetwork.Backend.Domain.Events.MediaEvents;

/// <summary>The media left the library and its file was deleted; no content used it.</summary>
public sealed record MediaRemoved(Guid MediaId, DateTimeOffset OccurredAtUtc);
