namespace SciFiLarpNetwork.Backend.Api.Mailbox;

/// <param name="UnreadCount">The received messages not yet opened, hidden ones left out.</param>
/// <param name="ProtectionLevel">The level of the whole inbox; 0 while it is not protected (SPEC-69).</param>
public sealed record MailboxProperties(
    int UnreadCount,
    int ProtectionLevel,
    int PageSize,
    int MaximumTitleLength,
    int MaximumBodyLength,
    int MaximumRecipients,
    int MaximumAttachments);
