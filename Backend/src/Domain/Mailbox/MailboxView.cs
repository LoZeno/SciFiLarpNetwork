namespace SciFiLarpNetwork.Backend.Domain.Mailbox;

/// <summary>The two views of an inbox's mailbox.</summary>
public enum MailboxView
{
    /// <summary>The messages the inbox received.</summary>
    Inbox,

    /// <summary>The messages the inbox sent.</summary>
    Sent
}
