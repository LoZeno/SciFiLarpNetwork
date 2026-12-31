using SciFiLarpNetwork.Backend.Domain.Mailbox;

namespace SciFiLarpNetwork.Backend.Application.Breaches;

/// <summary>
/// The messages of the inboxes a hacker has opened (WEBFORM-12). A locked one opens by a hacking challenge only. Nothing here
/// marks a message as read or changes the mailbox of its owner.
/// </summary>
public interface IBreachInboxService
{
    /// <param name="pageNumber">From 1. A page past the end gives the last page.</param>
    Task<BreachContentResult<BreachMessagePage>> GetPageAsync(OpenBreach breach, Guid nodeId, MailboxView view,
        int pageNumber = 1, CancellationToken cancellationToken = default);

    /// <summary>Reads an open message. The first time in the breach is recorded; again changes nothing.</summary>
    Task<BreachContentResult<BreachMessageDetails>> OpenMessageAsync(OpenBreach breach, Guid nodeId, Guid placeId,
        CancellationToken cancellationToken = default);

    /// <summary>Records that the text of the message was shown decoding, so it does not decode again in the breach.</summary>
    /// <returns><see langword="null"/> when it is recorded, or was before.</returns>
    Task<BreachNodeRefusal?> MarkDecodedAsync(OpenBreach breach, Guid nodeId, Guid placeId,
        CancellationToken cancellationToken = default);
}
