namespace SciFiLarpNetwork.Backend.Application.Players;

/// <summary>The wanted state of the character's inbox in one of its networks.</summary>
/// <param name="IsOpen">Whether the inbox is open. An unlisted inbox keeps its state unless its network is removed.</param>
/// <param name="Name">The inbox name; it renames an existing inbox.</param>
/// <param name="ProtectionLevel">The level of the whole inbox (SPEC-69); <see langword="null"/> keeps it as it is.</param>
public sealed record InboxInput(Guid NetworkId, bool IsOpen, string Name, int? ProtectionLevel = null);
