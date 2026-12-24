namespace SciFiLarpNetwork.Backend.Api.Mailbox;

/// <param name="RecipientAddresses">Each address as it was given when the message was sent.</param>
public sealed record SentMessageSummaryProperties(
    Guid MessageId,
    string Title,
    IReadOnlyList<string> RecipientAddresses,
    DateTimeOffset SentAtUtc);
