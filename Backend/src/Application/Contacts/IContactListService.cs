using SciFiLarpNetwork.Common.ContentMarkdown.Blocks;

namespace SciFiLarpNetwork.Backend.Application.Contacts;

/// <summary>
/// Reads the contacts of a player's inbox. Every request needs an open inbox on the network; without one it answers
/// <see cref="ContactOutcome.NoInbox"/>. Nothing here tells whether a contact's address exists.
/// </summary>
public interface IContactListService
{
    /// <returns>Every contact, in name order.</returns>
    Task<ContactResult<IReadOnlyList<ContactSummary>>> GetContactsAsync(ContactOwner owner,
        CancellationToken cancellationToken = default);

    Task<ContactResult<ContactDetails>> GetContactAsync(ContactOwner owner, Guid contactId,
        CancellationToken cancellationToken = default);

    /// <summary>Shows notes that are still being written, by the same rules as saving them. Saves nothing.</summary>
    Task<ContactResult<IReadOnlyList<ContentBlock>>> PreviewNotesAsync(ContactOwner owner, string? notes,
        CancellationToken cancellationToken = default);
}
