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

        List<ContactSummary> summaries = [];
        foreach (var contact in contacts
                     .OrderBy(contact => contact.Name, StringComparer.CurrentCultureIgnoreCase)
                     .ThenBy(contact => contact.Address, StringComparer.Ordinal))
        {
            var notes = await BlocksAsync(contact.Notes, cancellationToken);
            summaries.Add(new ContactSummary(contact.ContactId, contact.Name, contact.Address, PlainText(notes),
                FirstLine(notes), contact.Version));
        }

        return new ContactResult<IReadOnlyList<ContactSummary>>(ContactOutcome.Succeeded, summaries);
    }

    public async Task<ContactResult<ContactDetails>> GetContactAsync(ContactOwner owner, Guid contactId,
        CancellationToken cancellationToken = default)
    {
        if (await ContactsAsync(owner, cancellationToken) is not { } contacts)
        {
            return new ContactResult<ContactDetails>(ContactOutcome.NoInbox, null);
        }

        return contacts.FirstOrDefault(contact => contact.ContactId == contactId) is { } found
            ? new ContactResult<ContactDetails>(ContactOutcome.Succeeded, new ContactDetails(found.ContactId, found.Name,
                found.Address, found.Notes, await BlocksAsync(found.Notes, cancellationToken), found.Version))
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

    /// <returns><see langword="null"/> when the owner has no open inbox.</returns>
    private async Task<StoredContact[]?> ContactsAsync(ContactOwner owner, CancellationToken cancellationToken)
    {
        await using var query = sessions.QuerySession();
        if (await query.FindOpenInboxIdAsync(owner, cancellationToken) is not { } inboxId)
        {
            return null;
        }

        return (await query.LoadAsync<ContactListDocument>(ContactRules.ListId(inboxId), cancellationToken))?.Contacts ?? [];
    }

    private async Task<IReadOnlyList<ContentBlock>> BlocksAsync(string? notes, CancellationToken cancellationToken) =>
        string.IsNullOrWhiteSpace(notes) ? [] : await contentBlocks.BuildAsync(notes, cancellationToken);

    private static string PlainText(IEnumerable<ContentBlock> blocks) =>
        string.Join('\n', blocks.OfType<ContentTextBlock>().Select(text => text.PlainText));

    private static string FirstLine(IEnumerable<ContentBlock> blocks) =>
        blocks.OfType<ContentTextBlock>()
            .SelectMany(text => string.Concat(text.Inlines.Select(run => run.IsLineBreak ? "\n" : run.Text)).Split('\n'))
            .FirstOrDefault(line => !string.IsNullOrWhiteSpace(line)) ?? string.Empty;
}
