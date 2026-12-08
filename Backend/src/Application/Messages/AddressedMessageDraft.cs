namespace SciFiLarpNetwork.Backend.Application.Messages;

/// <summary>A message a player sends from their inbox to typed inbox addresses.</summary>
/// <param name="MessageId">Chosen by the client before the first try, so a repeated submission is recognized.</param>
/// <param name="SenderInboxId">The inbox it is sent from; it must be open.</param>
/// <param name="RecipientAddresses">Addresses as typed; one given twice, in any letter case, is kept once.</param>
/// <param name="ReplyToMessageId">The message this one replies to, if any.</param>
public sealed record AddressedMessageDraft(
    Guid MessageId,
    Guid SenderInboxId,
    IReadOnlyList<string> RecipientAddresses,
    string? Title,
    string? Body,
    Guid? ReplyToMessageId = null)
{
    /// <summary>The addresses in the order they were given, trimmed, each once whatever its letter case.</summary>
    public IReadOnlyList<string> DistinctRecipientAddresses =>
    [
        .. RecipientAddresses.Select(address => address.Trim()).DistinctBy(address => address.ToLowerInvariant())
    ];
}
