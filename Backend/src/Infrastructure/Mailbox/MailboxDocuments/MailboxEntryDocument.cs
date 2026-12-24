using SciFiLarpNetwork.Backend.Domain.Mailbox;

namespace SciFiLarpNetwork.Backend.Infrastructure.Mailbox.MailboxDocuments;

/// <summary>One message in one view of one inbox's mailbox.</summary>
/// <param name="Id">Made by <see cref="MailboxRules.EntryId"/>.</param>
/// <param name="IsRead">Always true in the Sent view.</param>
public sealed record MailboxEntryDocument(
    string Id,
    Guid InboxId,
    MailboxView View,
    Guid MessageId,
    DateTimeOffset SentAtUtc,
    bool IsRead,
    bool IsHidden);
