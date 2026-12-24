namespace SciFiLarpNetwork.Backend.Domain.Events.MailboxEvents;

/// <summary>The inbox's owner opened a message the inbox received.</summary>
/// <param name="MailboxId">The stream, made from <paramref name="InboxId"/> by <c>MailboxRules.MailboxId</c>.</param>
public sealed record MailboxMessageRead(Guid MailboxId, Guid InboxId, Guid MessageId, DateTimeOffset OccurredAtUtc);
