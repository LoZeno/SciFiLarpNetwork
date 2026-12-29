using SciFiLarpNetwork.Backend.Domain.Encryption;

namespace SciFiLarpNetwork.Backend.Application.Encryption;

/// <summary>
/// Encryption requests (WEBFORM-22): an owner asks for help with a code, a helper with Access Cybersecurity approves on
/// their own session, and the owner confirms. An approval saves only the level the helper gave on the request; the confirmation of
/// what the request is for uses it up.
/// </summary>
public interface IEncryptionRequestService
{
    /// <param name="itemKind">A folder, a file or the Storage itself; a message and an inbox have their own methods.</param>
    Task<EncryptionResult<EncryptionRequest>> RequestForItemAsync(EncryptionOwner owner, EncryptedItemKind itemKind,
        Guid itemId, CancellationToken cancellationToken = default);

    /// <summary>Asks for help with a message. The draft was checked and is not kept.</summary>
    /// <param name="inboxId">The owner's sending inbox.</param>
    Task<EncryptionResult<EncryptionRequest>> RequestForMessageAsync(EncryptionOwner owner, Guid inboxId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Asks for help with the owner's whole inbox on its network. A closed one answers <see cref="EncryptionOutcome.NoInbox"/>.
    /// </summary>
    Task<EncryptionResult<EncryptionRequest>> RequestForInboxAsync(EncryptionOwner owner,
        CancellationToken cancellationToken = default);

    /// <summary>Reads the owner's own request; one of another session answers <see cref="EncryptionOutcome.NotFound"/>.</summary>
    Task<EncryptionResult<EncryptionRequest>> GetAsync(EncryptionOwner owner, Guid encryptionRequestId,
        CancellationToken cancellationToken = default);

    /// <summary>Cancels the owner's request. One that is already over, or not the owner's, changes nothing.</summary>
    Task CancelAsync(EncryptionOwner owner, Guid encryptionRequestId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Finds the request with the code, in any letter case. Each helper's first opening gives it time for a slow game at that
    /// helper's highest level. Opening it again gives more time only when that game has become longer, by a higher level or
    /// changed game settings. No opening shortens the time.
    /// </summary>
    Task<EncryptionResult<OpenedEncryptionRequest>> OpenAsync(EncryptionHelper helper, string? code,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Approves the request with the level the helper chose and starts its time again. The client request id is recognised first:
    /// the same helper's repeat returns the first level, whatever became of the request, and changes nothing more.
    /// </summary>
    /// <param name="level">From <see cref="EncryptionRules.MinimumLevel"/> to the helper's own level.</param>
    Task<EncryptionResult<EncryptionApproval>> ApproveAsync(EncryptionHelper helper, Guid requestId,
        Guid encryptionRequestId, int level, CancellationToken cancellationToken = default);
}
