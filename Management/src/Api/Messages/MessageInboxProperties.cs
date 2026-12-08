namespace SciFiLarpNetwork.Management.Api.Messages;

/// <param name="Address">The inbox address as it is now; missing when the inbox cannot be found.</param>
internal sealed record MessageInboxProperties(Guid InboxId, string? Address, bool IsOpen, MessageCharacterProperties Character);
