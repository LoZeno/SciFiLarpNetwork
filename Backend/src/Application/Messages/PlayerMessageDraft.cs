using SciFiLarpNetwork.Backend.Application.Encryption;

namespace SciFiLarpNetwork.Backend.Application.Messages;

/// <summary>A message a player writes from the inbox of a <see cref="MessageOwner"/>.</summary>
/// <param name="RecipientAddresses">Addresses as typed; one given twice, in any letter case, is kept once.</param>
/// <param name="ReplyToMessageId">The message this one answers, if any; it must have reached the owner's inbox.</param>
/// <param name="ToReplySender">
/// Whether the answered message's sender is a recipient, as the reply filled it in and the player left it: the server
/// takes that inbox from the answered message, so the reply still arrives after the inbox was renamed.
/// </param>
/// <param name="AttachmentFileIds">
/// Files of the owner's Storage on the network. The message keeps a copy of each as it is when the message is sent.
/// </param>
/// <param name="Contacts">
/// Picked contacts that follow an inbox. The message goes to that inbox, and only while the contact still has the link
/// version the draft showed; a contact added by hand is sent as its typed address instead.
/// </param>
/// <param name="Encryption">The approved encryption request; <see langword="null"/> to send without encryption.</param>
/// <param name="AttachmentLevels">The levels of the attached files the sender saw; a file left out counts as 0.</param>
public sealed record PlayerMessageDraft(
    IReadOnlyList<string> RecipientAddresses,
    string? Title,
    string? Body,
    Guid? ReplyToMessageId = null,
    bool ToReplySender = false,
    IReadOnlyList<PickedContact>? Contacts = null,
    IReadOnlyList<Guid>? AttachmentFileIds = null,
    EncryptionProof? Encryption = null,
    IReadOnlyList<ShownAttachmentLevel>? AttachmentLevels = null)
{
    /// <summary>The attached Storage files, each once, in the order they were given.</summary>
    public IReadOnlyList<Guid> DistinctAttachmentFileIds => [.. (AttachmentFileIds ?? []).Distinct()];

    /// <summary>The picked contacts, each once; a request body can carry a null list.</summary>
    public IReadOnlyList<PickedContact> DistinctContacts => [.. (Contacts ?? []).DistinctBy(contact => contact.ContactId)];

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

    /// <summary>The recipients the draft names, before any of them is resolved to an inbox.</summary>
    public int RecipientCount => DistinctRecipientAddresses.Count + DistinctContacts.Count + (ToReplySender ? 1 : 0);
}
