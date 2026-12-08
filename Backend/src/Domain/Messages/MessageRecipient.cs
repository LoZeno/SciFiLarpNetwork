namespace SciFiLarpNetwork.Backend.Domain.Messages;

/// <summary>One recipient of a sent message.</summary>
/// <param name="Address">The address as given, trimmed; for a chosen inbox, its address when the message was sent.</param>
/// <param name="InboxId">The inbox the address named, reached or not; <see langword="null"/> when there was none.</param>
/// <param name="CharacterId">The character of <paramref name="InboxId"/>.</param>
/// <param name="IsDelivered">Whether the message reached the inbox.</param>
public sealed record MessageRecipient(string Address, Guid? InboxId, Guid? CharacterId, bool IsDelivered);
