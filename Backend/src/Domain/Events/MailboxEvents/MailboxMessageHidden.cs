using SciFiLarpNetwork.Backend.Domain.Mailbox;

namespace SciFiLarpNetwork.Backend.Domain.Events.MailboxEvents;

/// <summary>
/// The inbox's owner took a message out of one view of its mailbox. The message itself never changes, and
/// administrators still see it.
/// </summary>
/// <param name="MailboxId">The stream, made from <paramref name="InboxId"/> by <c>MailboxRules.MailboxId</c>.</param>
public sealed record MailboxMessageHidden(
    Guid MailboxId,
    Guid InboxId,
    Guid MessageId,
    MailboxView View,
    DateTimeOffset OccurredAtUtc);
