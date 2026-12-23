namespace SciFiLarpNetwork.Backend.Application.Mailbox;

/// <param name="UnreadCount">The received messages not yet opened, hidden ones left out.</param>
public sealed record MailboxSummary(int UnreadCount);
