namespace SciFiLarpNetwork.Backend.Application.Contacts;

/// <summary>
/// Changes the contacts of a player's inbox. Every request needs an open inbox on the network; without one it answers
/// <see cref="ContactOutcome.NoInbox"/>. Each command carries a client request id, recognised before every other rule: the
/// same id and content again returns the first result and changes nothing more.
/// </summary>
public interface IContactCommandService
{
    Task<ContactResult<SavedContact>> AddAsync(ContactOwner owner, Guid requestId, NewContact contact,
        CancellationToken cancellationToken = default);

    Task<ContactResult<SavedContact>> EditAsync(ContactOwner owner, Guid requestId, Guid contactId, ContactEdit edit,
        CancellationToken cancellationToken = default);

    Task<ContactResult<SavedContact>> RemoveAsync(ContactOwner owner, Guid requestId, Guid contactId, long expectedVersion,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// <b>Add to contacts</b>: adds the sender of a message the owner's inbox received. The contact follows the sender's
    /// inbox, taken from the message; a message not in the owner's Inbox view answers <see cref="ContactOutcome.NotFound"/>.
    /// A contact added by hand that shows the sender's address answers <see cref="ContactOutcome.LinkableContactExists"/>.
    /// </summary>
    Task<ContactResult<SavedContact>> AddFromMessageAsync(ContactOwner owner, Guid requestId, NewContactFromMessage contact,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Links a contact added by hand to the sender of a received message: its name and notes stay. The contact must still
    /// be unlinked, at the version read, and show the sender's address.
    /// </summary>
    Task<ContactResult<SavedContact>> LinkAsync(ContactOwner owner, Guid requestId, ContactLink link,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Settles a request whose answer never arrived: gives its first result when it succeeded, and otherwise makes sure
    /// a late copy of it is refused.
    /// </summary>
    Task<ContactResult<ClosedContactRequest>> CloseRequestAsync(ContactOwner owner, ContactAction action, Guid requestId,
        CancellationToken cancellationToken = default);
}
