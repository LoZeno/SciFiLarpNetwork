namespace SciFiLarpNetwork.Backend.Api.Mailbox;

/// <param name="RecipientAddresses">Each address as it was given when the message was sent.</param>
/// <param name="EncryptionLevel">The level the message was sent with; 0 without encryption.</param>
public sealed record SentMessageSummaryProperties(
    Guid MessageId,
    string Title,
    IReadOnlyList<string> RecipientAddresses,
    DateTimeOffset SentAtUtc,
    int EncryptionLevel);
