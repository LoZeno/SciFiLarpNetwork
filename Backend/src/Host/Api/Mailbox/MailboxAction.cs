namespace SciFiLarpNetwork.Backend.Api.Mailbox;

/// <summary>The mailbox commands that carry a client request id. An id counts for one action only.</summary>
public enum MailboxAction
{
    Send,
    Hide,
    EncryptInbox
}
