namespace SciFiLarpNetwork.Backend.Application.Messages;

/// <summary>
/// A message a player sends to typed inbox addresses, from the inbox of the character they are signed in as on the
/// network they are signed in to. The caller takes <see cref="SenderCharacterId"/> and <see cref="SenderNetworkId"/> from
/// the player's session, never from the request, so a player can only send from their own inbox.
/// </summary>
/// <param name="MessageId">Chosen by the client before the first try, so a repeated submission is recognized.</param>
/// <param name="SenderCharacterId">The signed-in character.</param>
/// <param name="SenderNetworkId">The network the character is signed in to; its inbox there must be open.</param>
/// <param name="RecipientAddresses">Addresses as typed; one given twice, in any letter case, is kept once.</param>
/// <param name="ReplyToMessageId">The message this one replies to, if any; it must have reached the sender's inbox.</param>
public sealed record AddressedMessageDraft(
    Guid MessageId,
    Guid SenderCharacterId,
    Guid SenderNetworkId,
    IReadOnlyList<string> RecipientAddresses,
    string? Title,
    string? Body,
    Guid? ReplyToMessageId = null)
{
    /// <summary>
    /// The addresses in the order they were given, trimmed, each once whatever its letter case. A request body can carry
    /// a null list or null entries: the list counts as empty, and an entry as an empty, so malformed, address.
    /// </summary>
    public IReadOnlyList<string> DistinctRecipientAddresses =>
    [
        .. (RecipientAddresses ?? [])
            .Select(address => address?.Trim() ?? "")
            .DistinctBy(address => address.ToLowerInvariant())
    ];
}
