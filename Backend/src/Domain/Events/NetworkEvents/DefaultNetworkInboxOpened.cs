namespace SciFiLarpNetwork.Backend.Domain.Events.NetworkEvents;

/// <summary>
/// Appended to the single network-default stream when an inbox opens on the current default network of a character
/// that does not store that network, so the opening conflicts with a concurrent Make default, which must keep that
/// network on the character.
/// </summary>
public sealed record DefaultNetworkInboxOpened(Guid NetworkId, Guid InboxId, DateTimeOffset OccurredAtUtc);
