namespace SciFiLarpNetwork.Backend.Domain.Events.InboxEvents;

/// <summary>A character's first inbox in a network. The inbox starts open.</summary>
/// <param name="Name">The normalized inbox name.</param>
public sealed record InboxOpened(Guid InboxId, Guid CharacterId, Guid NetworkId, string Name, DateTimeOffset OccurredAtUtc);
