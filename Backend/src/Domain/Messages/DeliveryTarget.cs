namespace SciFiLarpNetwork.Backend.Domain.Messages;

/// <summary>An existing inbox a message is addressed to, with what delivery depends on.</summary>
/// <param name="CharacterNetworks">Every network the inbox's character has, inboxes not counted.</param>
public sealed record DeliveryTarget(bool IsOpen, bool IsCharacterArchived, IReadOnlySet<Guid> CharacterNetworks);
