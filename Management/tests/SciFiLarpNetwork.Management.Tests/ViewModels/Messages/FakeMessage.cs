namespace SciFiLarpNetwork.Management.Tests.ViewModels.Messages;

/// <param name="RecipientInboxIds">The inboxes the message reached.</param>
/// <param name="Undelivered">The addresses the message did not reach.</param>
internal sealed record FakeMessage(
    Guid Id,
    Guid SenderInboxId,
    IReadOnlyList<Guid> RecipientInboxIds,
    string Title,
    string Body,
    DateTimeOffset SentAtUtc,
    Guid? ReplyToMessageId,
    IReadOnlyList<string>? Undelivered = null)
{
    public IReadOnlyList<string> UndeliveredAddresses => Undelivered ?? [];
}
