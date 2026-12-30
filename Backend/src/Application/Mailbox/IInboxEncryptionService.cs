using SciFiLarpNetwork.Backend.Application.Messages;

namespace SciFiLarpNetwork.Backend.Application.Mailbox;

/// <summary>
/// Encrypts the whole inbox of a <see cref="MessageOwner"/> (SPEC-69). It needs that inbox open, and otherwise answers
/// <see cref="MessageOutcome.NoSenderInbox"/>.
/// </summary>
public interface IInboxEncryptionService
{
    /// <summary>
    /// Gives the inbox the level of the approved encryption request, and uses the request up. When the level of the inbox
    /// changed since the owner saw it, it answers <see cref="MessageOutcome.EncryptionLevelsChanged"/> and leaves the
    /// approval usable. The same client request id again returns the first result.
    /// </summary>
    Task<MessageResult<MailboxSummary>> EncryptAsync(MessageOwner owner, Guid requestId, InboxEncryption encryption,
        CancellationToken cancellationToken = default);

    /// <summary>Settles an encryption whose answer never arrived, so the client can safely go on.</summary>
    Task<MessageResult<ClosedInboxEncryption>> CloseRequestAsync(MessageOwner owner, Guid requestId,
        CancellationToken cancellationToken = default);
}
