using Marten;
using SciFiLarpNetwork.Backend.Application.Contacts;
using SciFiLarpNetwork.Backend.Application.ContentBodies;
using SciFiLarpNetwork.Backend.Domain.Contacts;
using SciFiLarpNetwork.Backend.Infrastructure.Contacts.ContactDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;
using SciFiLarpNetwork.Common.ContentMarkdown.Blocks;

namespace SciFiLarpNetwork.Backend.Infrastructure.Contacts;

internal sealed class ContactListService(AttributedSessionFactory sessions, IContentBlockService contentBlocks) : IContactListService
{
    public async Task<ContactResult<IReadOnlyList<ContactSummary>>> GetContactsAsync(ContactOwner owner,
        CancellationToken cancellationToken = default)
    {
        if (await ContactsAsync(owner, cancellationToken) is not { } contacts)
        {
            return new ContactResult<IReadOnlyList<ContactSummary>>(ContactOutcome.NoInbox, null);
        }

        return new ContactResult<IReadOnlyList<ContactSummary>>(ContactOutcome.Succeeded,
        [
            .. contacts
                .OrderBy(contact => contact.Name, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(contact => contact.Address, StringComparer.Ordinal)
                .Select(Summary),
        ]);
    }

    private static ContactSummary Summary(StoredContact contact) =>
        new(contact.ContactId, contact.Name, contact.Address, contact.NotesText.Text, contact.NotesText.FirstLine,
            contact.Version, LinkVersion(contact));

    private static long? LinkVersion(StoredContact contact) => contact.LinkedInboxId is null ? null : contact.LinkVersion;

    public async Task<ContactResult<ContactDetails>> GetContactAsync(ContactOwner owner, Guid contactId,
        CancellationToken cancellationToken = default)
    {
        if (await ContactsAsync(owner, cancellationToken) is not { } contacts)
        {
            return new ContactResult<ContactDetails>(ContactOutcome.NoInbox, null);
        }

        return contacts.FirstOrDefault(contact => contact.ContactId == contactId) is { } found
            ? new ContactResult<ContactDetails>(ContactOutcome.Succeeded, new ContactDetails(found.ContactId, found.Name,
                found.Address, found.Notes, await BlocksAsync(found.Notes, cancellationToken), found.Version,
                LinkVersion(found)))
            : new ContactResult<ContactDetails>(ContactOutcome.NotFound, null);
    }

    public async Task<ContactResult<IReadOnlyList<ContentBlock>>> PreviewNotesAsync(ContactOwner owner, string? notes,
        CancellationToken cancellationToken = default)
    {
        await using var query = sessions.QuerySession();
        if (await query.FindOpenInboxIdAsync(owner, cancellationToken) is null)
        {
            return new ContactResult<IReadOnlyList<ContentBlock>>(ContactOutcome.NoInbox, null);
        }

        return ContactFields.CheckNotes(notes) is { } refused
            ? new ContactResult<IReadOnlyList<ContentBlock>>(refused, null)
            : new ContactResult<IReadOnlyList<ContentBlock>>(ContactOutcome.Succeeded, await BlocksAsync(notes, cancellationToken));
    }

    /// <returns>The contacts as players see them; <see langword="null"/> when the owner has no open inbox.</returns>
    private async Task<StoredContact[]?> ContactsAsync(ContactOwner owner, CancellationToken cancellationToken)
    {
        await using var query = sessions.QuerySession();
        if (await query.FindOpenInboxIdAsync(owner, cancellationToken) is not { } inboxId)
        {
            return null;
        }

        return await query.ShownAsync(
            (await query.LoadAsync<ContactListDocument>(ContactRules.ListId(inboxId), cancellationToken))?.Contacts ?? [],
            cancellationToken);
    }

    private async Task<IReadOnlyList<ContentBlock>> BlocksAsync(string? notes, CancellationToken cancellationToken) =>
        string.IsNullOrWhiteSpace(notes) ? [] : await contentBlocks.BuildAsync(notes, cancellationToken);
}
