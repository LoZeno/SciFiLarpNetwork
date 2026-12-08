namespace SciFiLarpNetwork.Backend.Domain.Messages;

/// <summary>Whether a recipient is reached, decided once when the message is sent, and why not.</summary>
public enum RecipientDelivery
{
    Delivered,

    /// <summary>No inbox has this address.</summary>
    UnknownInbox,

    /// <summary>The inbox belongs to an archived character.</summary>
    ArchivedCharacter,

    /// <summary>The inbox is closed.</summary>
    ClosedInbox,

    /// <summary>The sender's character and the recipient's character have no network in common.</summary>
    NoCommonNetwork
}
