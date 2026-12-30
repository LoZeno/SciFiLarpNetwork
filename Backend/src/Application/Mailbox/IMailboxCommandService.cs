using SciFiLarpNetwork.Backend.Application.Messages;
using SciFiLarpNetwork.Backend.Application.Storages;
using SciFiLarpNetwork.Backend.Domain.Mailbox;

namespace SciFiLarpNetwork.Backend.Application.Mailbox;

/// <summary>
/// Marks a <see cref="MessageOwner"/>'s mailbox. Every request needs that inbox open, and otherwise answers
/// <see cref="MessageOutcome.NoSenderInbox"/>; a message not in the view, or hidden from it, answers
/// <see cref="MessageOutcome.NotFound"/>.
/// </summary>
public interface IMailboxCommandService
{
    /// <summary>Marks a received message read. Marking it again changes nothing, so it needs no client request id.</summary>
    Task<MessageResult<MailboxSummary>> MarkReadAsync(MessageOwner owner, Guid messageId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Takes a message out of one view, with no undo. The same request id again returns the first result; another
    /// request answers <see cref="MessageOutcome.RequestIdInUse"/>, and one closed first
    /// <see cref="MessageOutcome.RequestCancelled"/>.
    /// </summary>
    Task<MessageResult<MailboxSummary>> HideAsync(MessageOwner owner, Guid requestId, MailboxView view, Guid messageId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// <b>Save to Storage</b>: copies a message in the view, or one of its attachments when
    /// <paramref name="attachmentId"/> is set, to the top folder of the owner's Storage on the network, by the copy rules
    /// of <see cref="IStorageCopyService"/>. An inbox that is not open answers <see cref="StorageOutcome.NoSenderInbox"/>,
    /// like every other mailbox request; a message not in the view, hidden from it, or without that attachment answers
    /// <see cref="StorageOutcome.NotFound"/>. A save whose answer never arrived is
    /// settled with the Storage's own closing of a <see cref="StorageAction.Copy"/> request.
    /// </summary>
    /// <param name="acceptsLessProtectedCopy">Whether the player agreed to a copy less protected than the message.</param>
    Task<StorageResult<SavedStorageItem>> SaveToStorageAsync(MessageOwner owner, Guid requestId, MailboxView view,
        Guid messageId, Guid? attachmentId, bool acceptsLessProtectedCopy, CancellationToken cancellationToken = default);

    /// <summary>Settles a hide whose answer never arrived, so the client can safely go on.</summary>
    Task<MessageResult<ClosedHideRequest>> CloseHideRequestAsync(MessageOwner owner, Guid requestId,
        CancellationToken cancellationToken = default);
}
