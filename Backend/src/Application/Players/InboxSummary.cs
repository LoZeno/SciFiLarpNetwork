namespace SciFiLarpNetwork.Backend.Application.Players;

/// <param name="IsOpen">Whether the inbox receives messages. A closed inbox keeps its messages and its name.</param>
public sealed record InboxSummary(Guid InboxId, Guid NetworkId, string Name, bool IsOpen);
