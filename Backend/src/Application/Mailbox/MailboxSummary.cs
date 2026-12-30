namespace SciFiLarpNetwork.Backend.Application.Mailbox;

/// <param name="UnreadCount">The received messages not yet opened, hidden ones left out.</param>
/// <param name="ProtectionLevel">The level of the whole inbox; 0 while it is not protected (SPEC-69).</param>
public sealed record MailboxSummary(int UnreadCount, int ProtectionLevel);
