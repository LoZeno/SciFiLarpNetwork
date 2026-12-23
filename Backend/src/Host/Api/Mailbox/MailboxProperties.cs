namespace SciFiLarpNetwork.Backend.Api.Mailbox;

/// <param name="UnreadCount">The received messages not yet opened, hidden ones left out.</param>
public sealed record MailboxProperties(
    int UnreadCount,
    int PageSize,
    int MaximumTitleLength,
    int MaximumBodyLength,
    int MaximumRecipients,
    int MaximumAttachments);
