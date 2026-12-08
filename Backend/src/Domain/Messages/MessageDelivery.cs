namespace SciFiLarpNetwork.Backend.Domain.Messages;

/// <summary>
/// Decides, for one recipient, whether a message reaches it: the address must name an open inbox of a character that
/// is not archived, and the two characters must have at least one network in common.
/// </summary>
public static class MessageDelivery
{
    /// <param name="senderNetworks">Every network the sender's character has, inboxes not counted.</param>
    /// <param name="target">The inbox the address names; <see langword="null"/> when there is none.</param>
    public static RecipientDelivery Decide(IReadOnlySet<Guid> senderNetworks, DeliveryTarget? target) =>
        target switch
        {
            null => RecipientDelivery.UnknownInbox,
            { IsCharacterArchived: true } => RecipientDelivery.ArchivedCharacter,
            { IsOpen: false } => RecipientDelivery.ClosedInbox,
            _ when !senderNetworks.Overlaps(target.CharacterNetworks) => RecipientDelivery.NoCommonNetwork,
            _ => RecipientDelivery.Delivered
        };
}
