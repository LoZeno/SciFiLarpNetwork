namespace SciFiLarpNetwork.Backend.Application.Players;

/// <param name="IsOpen">Whether the inbox receives messages. A closed inbox keeps its messages, its name and its level.</param>
/// <param name="ProtectionLevel">The level of the whole inbox; 0 while it is not protected.</param>
public sealed record InboxSummary(Guid InboxId, Guid NetworkId, string Name, bool IsOpen, int ProtectionLevel);
