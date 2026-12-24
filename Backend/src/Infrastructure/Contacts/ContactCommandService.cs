using JasperFx;
using JasperFx.Events;
using Marten;
using Marten.Events;
using SciFiLarpNetwork.Backend.Application.Contacts;
using SciFiLarpNetwork.Backend.Domain.Contacts;
using SciFiLarpNetwork.Backend.Domain.Events.ContactEvents;
using SciFiLarpNetwork.Backend.Domain.Mailbox;
using SciFiLarpNetwork.Backend.Infrastructure.ClientRequests;
using SciFiLarpNetwork.Backend.Infrastructure.Contacts.ContactDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Mailbox;
using SciFiLarpNetwork.Backend.Infrastructure.Messages.MessageDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

namespace SciFiLarpNetwork.Backend.Infrastructure.Contacts;

/// <summary>
/// Every change is appended to the one stream of the inbox's contacts, so two overlapping changes can never both pass
/// the limit or add the same address. A change that loses that race runs again on the contacts that won; a contact edited
/// meanwhile is then found by its own version. Commands decide on the contacts as players see them, with a linked
/// contact showing its inbox's current address.
/// </summary>
internal sealed class ContactCommandService(
    AttributedSessionFactory sessions,
    ClientRequestStore requests,
    TimeProvider timeProvider) : IContactCommandService
{
    private const int Attempts = 5;

    public Task<ContactResult<SavedContact>> AddAsync(ContactOwner owner, Guid requestId, NewContact contact,
        CancellationToken cancellationToken = default) =>
        ChangeAsync(owner, ContactAction.Add, requestId, new { owner.NetworkId, contact },
            (list, _, _) => Task.FromResult(Add(list, contact)), cancellationToken);

    public Task<ContactResult<SavedContact>> EditAsync(ContactOwner owner, Guid requestId, Guid contactId, ContactEdit edit,
        CancellationToken cancellationToken = default) =>
        ChangeAsync(owner, ContactAction.Edit, requestId, new { owner.NetworkId, contactId, edit },
            (list, _, _) => Task.FromResult(Edit(list, contactId, edit)), cancellationToken);

    public Task<ContactResult<SavedContact>> RemoveAsync(ContactOwner owner, Guid requestId, Guid contactId,
        long expectedVersion, CancellationToken cancellationToken = default) =>
        ChangeAsync(owner, ContactAction.Remove, requestId, new { owner.NetworkId, contactId, expectedVersion },
            (list, _, _) => Task.FromResult(Remove(list, contactId, expectedVersion)), cancellationToken);

    public Task<ContactResult<SavedContact>> AddFromMessageAsync(ContactOwner owner, Guid requestId,
        NewContactFromMessage contact, CancellationToken cancellationToken = default) =>
        ChangeAsync(owner, ContactAction.AddFromMessage, requestId, new { owner.NetworkId, contact },
            async (list, session, token) => await SenderInboxIdAsync(session, list, contact.MessageId, token) is { } senderInboxId
                ? await AddFromMessageAsync(session, list, contact, senderInboxId, token)
                : ContactDecision.Refused(ContactOutcome.NotFound),
            cancellationToken);

    public Task<ContactResult<SavedContact>> LinkAsync(ContactOwner owner, Guid requestId, ContactLink link,
        CancellationToken cancellationToken = default) =>
        ChangeAsync(owner, ContactAction.Link, requestId, new { owner.NetworkId, link },
            async (list, session, token) => await SenderInboxIdAsync(session, list, link.MessageId, token) is { } senderInboxId
                ? await LinkAsync(session, list, link, senderInboxId, token)
                : ContactDecision.Refused(ContactOutcome.NotFound),
            cancellationToken);

    public async Task<ContactResult<ClosedContactRequest>> CloseRequestAsync(ContactOwner owner, ContactAction action,
        Guid requestId, CancellationToken cancellationToken = default)
    {
        if (requestId == Guid.Empty)
        {
            return new ContactResult<ClosedContactRequest>(ContactOutcome.InvalidRequestId, null);
        }

        await using (var query = sessions.QuerySession())
        {
            if (await query.FindOpenInboxIdAsync(owner, cancellationToken) is null)
            {
                return new ContactResult<ClosedContactRequest>(ContactOutcome.NoInbox, null);
            }
        }

        var first = await requests.CloseAsync(owner.CharacterId, ActionName(action), requestId, cancellationToken);
        return new ContactResult<ClosedContactRequest>(ContactOutcome.Succeeded,
            new ClosedContactRequest(first is null ? null : ToSavedContact(first)));
    }

    /// <param name="content">Everything the request says, so the same id with anything else is told apart.</param>
    /// <param name="decide">Checks the command against the current contacts.</param>
    private async Task<ContactResult<SavedContact>> ChangeAsync<TContent>(
        ContactOwner owner,
        ContactAction action,
        Guid requestId,
        TContent content,
        Func<ContactList, IQuerySession, CancellationToken, Task<ContactDecision>> decide,
        CancellationToken cancellationToken)
    {
        if (requestId == Guid.Empty)
        {
            return Failure(ContactOutcome.InvalidRequestId);
        }

        var request = ClientRequest.Create(owner.CharacterId, ActionName(action), requestId, content);
        for (var attempt = 0; attempt < Attempts; attempt++)
        {
            if (await TryChangeAsync(owner, request, decide, cancellationToken) is { } answer)
            {
                return answer;
            }
        }

        return Failure(ContactOutcome.ConcurrentChange);
    }

    /// <returns><see langword="null"/> when another change was saved first and nothing was written.</returns>
    private async Task<ContactResult<SavedContact>?> TryChangeAsync(
        ContactOwner owner,
        ClientRequest request,
        Func<ContactList, IQuerySession, CancellationToken, Task<ContactDecision>> decide,
        CancellationToken cancellationToken)
    {
        await using var session = sessions.OpenSession(owner.CharacterId.ToString("D"));
        if (await session.FindOpenInboxIdAsync(owner, cancellationToken) is not { } inboxId)
        {
            return Failure(ContactOutcome.NoInbox);
        }

        var (match, first) = await ClientRequestStore.FindAsync(session, request, cancellationToken);
        if (match != ClientRequestMatch.New)
        {
            return Known(match, first);
        }

        var listId = ContactRules.ListId(inboxId);
        var stream = await session.LoadAsync<ContactListDocument>(listId, cancellationToken) is null
            ? null
            : await session.Events.FetchForWriting<ContactListDocument>(listId, cancellationToken);
        var shown = await session.ShownAsync(stream?.Aggregate?.Contacts ?? [], cancellationToken);
        var decision = await decide(new ContactList(listId, inboxId, shown), session, cancellationToken);
        if (decision is not { Outcome: ContactOutcome.Succeeded, Saved: { } saved })
        {
            return await RefuseAsync(session, request, decision, cancellationToken);
        }

        if (decision.Change is { } change)
        {
            Append(session, stream, listId, change);
        }

        requests.SaveResult(session, request, new SavedClientRequest(saved.ContactId, saved.Version));
        return await TrySaveAsync(session, cancellationToken) ? Success(saved) : null;
    }

    /// <summary>
    /// Another copy of the request may have been saved after its id was looked up, and the command is then refused because
    /// of its own change. The id is saved with that change, so looking it up again tells.
    /// </summary>
    private static async Task<ContactResult<SavedContact>> RefuseAsync(
        IQuerySession session,
        ClientRequest request,
        ContactDecision refusal,
        CancellationToken cancellationToken)
    {
        var (match, first) = await ClientRequestStore.FindAsync(session, request, cancellationToken);
        return match == ClientRequestMatch.New
            ? new ContactResult<SavedContact>(refusal.Outcome, refusal.Saved)
            : Known(match, first);
    }

    private static void Append(IDocumentSession session, IEventStream<ContactListDocument>? stream, Guid listId, object change)
    {
        if (stream is null)
        {
            session.Events.StartStream<ContactListDocument>(listId, change);
        }
        else
        {
            stream.AppendOne(change);
        }
    }

    /// <returns>
    /// <see langword="false"/> when the list moved on, or its first contact or another copy of this request was saved first.
    /// </returns>
    private static async Task<bool> TrySaveAsync(IDocumentSession session, CancellationToken cancellationToken)
    {
        try
        {
            return await session.TrySaveChangesAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is ExistingStreamIdCollisionException or DocumentAlreadyExistsException)
        {
            return false;
        }
    }

    private ContactDecision Add(ContactList list, NewContact contact)
    {
        if (ContactFields.Check(contact.Name, contact.Address ?? "", contact.Notes) is { } invalid)
        {
            return ContactDecision.Refused(invalid);
        }

        var address = ContactFields.NormalizeAddress(contact.Address!);
        if (list.Contacts.Any(other => other.Address == address))
        {
            return ContactDecision.Refused(ContactOutcome.AddressAlreadyUsed);
        }

        if (list.Contacts.Count >= ContactRules.MaximumContacts)
        {
            return ContactDecision.Refused(ContactOutcome.TooManyContacts);
        }

        var contactId = Guid.NewGuid();
        return ContactDecision.Changed(
            new SavedContact(contactId, Version: 1),
            new ContactAdded(list.ListId, list.InboxId, contactId, contact.Name!.Trim(), address,
                ContactFields.NormalizeNotes(contact.Notes), timeProvider.GetUtcNow()));
    }

    private ContactDecision Edit(ContactList list, Guid contactId, ContactEdit edit)
    {
        if (ContactFields.Check(edit.Name, edit.Address, edit.Notes) is { } invalid)
        {
            return ContactDecision.Refused(invalid);
        }

        if (list.Find(contactId, edit.ExpectedVersion) is not { } current)
        {
            return ContactDecision.Refused(ContactOutcome.ChangedSinceRead);
        }

        var address = edit.Address is null ? current.Address : ContactFields.NormalizeAddress(edit.Address);
        if (edit.Address is not null && list.Contacts.Any(other => other.ContactId != contactId && other.Address == address))
        {
            return ContactDecision.Refused(ContactOutcome.AddressAlreadyUsed);
        }

        var edited = current with
        {
            Name = edit.Name!.Trim(),
            Address = address,
            Notes = ContactFields.NormalizeNotes(edit.Notes),
            LinkedInboxId = edit.Address is null ? current.LinkedInboxId : null
        };
        return edited == current
            ? ContactDecision.Unchanged(new SavedContact(contactId, current.Version))
            : ContactDecision.Changed(
                new SavedContact(contactId, current.Version + 1),
                new ContactEdited(list.ListId, contactId, edited.Name, edited.Address, edited.Notes, edited.LinkedInboxId,
                    timeProvider.GetUtcNow()));
    }

    private async Task<ContactDecision> AddFromMessageAsync(IQuerySession session, ContactList list,
        NewContactFromMessage contact, Guid senderInboxId, CancellationToken cancellationToken)
    {
        if (ContactFields.Check(contact.Name, null, contact.Notes) is { } invalid)
        {
            return ContactDecision.Refused(invalid);
        }

        var address = await session.CurrentAddressAsync(senderInboxId, cancellationToken);
        if (list.Contacts.FirstOrDefault(other => other.Address == address) is { } existing)
        {
            return existing.LinkedInboxId is null
                ? new ContactDecision(ContactOutcome.LinkableContactExists, new SavedContact(existing.ContactId, existing.Version), null)
                : ContactDecision.Refused(ContactOutcome.AddressAlreadyUsed);
        }

        if (list.Contacts.Count >= ContactRules.MaximumContacts)
        {
            return ContactDecision.Refused(ContactOutcome.TooManyContacts);
        }

        var contactId = Guid.NewGuid();
        return ContactDecision.Changed(
            new SavedContact(contactId, Version: 1),
            new ContactAdded(list.ListId, list.InboxId, contactId, contact.Name!.Trim(), address,
                ContactFields.NormalizeNotes(contact.Notes), timeProvider.GetUtcNow(), senderInboxId));
    }

    private async Task<ContactDecision> LinkAsync(IQuerySession session, ContactList list, ContactLink link,
        Guid senderInboxId, CancellationToken cancellationToken)
    {
        var address = await session.CurrentAddressAsync(senderInboxId, cancellationToken);
        return list.Find(link.ContactId, link.ExpectedVersion) is { LinkedInboxId: null } current && current.Address == address
            ? ContactDecision.Changed(
                new SavedContact(current.ContactId, current.Version + 1),
                new ContactLinked(list.ListId, current.ContactId, senderInboxId, timeProvider.GetUtcNow()))
            : ContactDecision.Refused(ContactOutcome.ChangedSinceRead);
    }

    /// <returns>
    /// The sender's inbox of a message the list's inbox received and still shows; <see langword="null"/> otherwise.
    /// </returns>
    private static async Task<Guid?> SenderInboxIdAsync(IQuerySession session, ContactList list, Guid messageId,
        CancellationToken cancellationToken) =>
        await session.FindVisibleEntryAsync(list.InboxId, MailboxView.Inbox, messageId, cancellationToken) is null
            ? null
            : (await session.LoadAsync<MessageDocument>(messageId, cancellationToken))?.SenderInboxId;

    private ContactDecision Remove(ContactList list, Guid contactId, long expectedVersion) =>
        list.Find(contactId, expectedVersion) is { } current
            ? ContactDecision.Changed(
                new SavedContact(contactId, current.Version),
                new ContactRemoved(list.ListId, contactId, timeProvider.GetUtcNow()))
            : ContactDecision.Refused(ContactOutcome.ChangedSinceRead);

    private static ContactResult<SavedContact> Known(ClientRequestMatch match, SavedClientRequest? first) =>
        match switch
        {
            ClientRequestMatch.Repeated when first is not null => Success(ToSavedContact(first)),
            ClientRequestMatch.Cancelled => Failure(ContactOutcome.RequestCancelled),
            _ => Failure(ContactOutcome.RequestIdInUse)
        };

    private static string ActionName(ContactAction action) =>
        action switch
        {
            ContactAction.Add => "contact/add",
            ContactAction.Edit => "contact/edit",
            ContactAction.Remove => "contact/remove",
            ContactAction.AddFromMessage => "contact/add-from-message",
            ContactAction.Link => "contact/link",
            _ => throw new ArgumentOutOfRangeException(nameof(action), action, "Not a contact action.")
        };

    private static SavedContact ToSavedContact(SavedClientRequest saved) => new(saved.RecordId, saved.RecordVersion);

    private static ContactResult<SavedContact> Success(SavedContact saved) => new(ContactOutcome.Succeeded, saved);

    private static ContactResult<SavedContact> Failure(ContactOutcome outcome) => new(outcome, null);
}
