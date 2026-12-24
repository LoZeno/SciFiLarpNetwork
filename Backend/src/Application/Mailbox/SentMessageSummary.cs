namespace SciFiLarpNetwork.Backend.Application.Mailbox;

/// <param name="RecipientAddresses">
/// Each address as it was given when the message was sent; it never follows a rename and tells nothing about delivery.
/// </param>
public sealed record SentMessageSummary(
    Guid MessageId,
    string Title,
    IReadOnlyList<string> RecipientAddresses,
    DateTimeOffset SentAtUtc);
