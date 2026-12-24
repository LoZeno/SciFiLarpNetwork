namespace SciFiLarpNetwork.Backend.Api.Mailbox;

/// <param name="Succeeded">Whether the closed send had been carried out; if not, it never will be.</param>
/// <param name="MessageId">The message it sent, when it succeeded.</param>
/// <param name="SentAtUtc">When that message was sent.</param>
public sealed record ClosedMailboxRequestProperties(bool Succeeded, Guid? MessageId, DateTimeOffset? SentAtUtc);
