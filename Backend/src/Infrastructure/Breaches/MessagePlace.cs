using SciFiLarpNetwork.Backend.Domain.Mailbox;

namespace SciFiLarpNetwork.Backend.Infrastructure.Breaches;

/// <summary>Where a message is: one view of one inbox.</summary>
/// <param name="Id">Of its mailbox entry.</param>
internal sealed record MessagePlace(string Id, Guid InboxId, MailboxView View, Guid MessageId);
