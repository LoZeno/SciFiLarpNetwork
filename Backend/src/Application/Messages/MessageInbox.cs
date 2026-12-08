namespace SciFiLarpNetwork.Backend.Application.Messages;

/// <summary>A sender or reached inbox, with its current address, state, and character.</summary>
/// <param name="Address">The current address; <see langword="null"/> when the inbox or its network cannot be found.</param>
/// <param name="IsOpen">Whether the inbox can send and receive now; <see langword="false"/> when it cannot be found.</param>
public sealed record MessageInbox(Guid InboxId, string? Address, bool IsOpen, MessageCharacter Character);
