using Marten;
using SciFiLarpNetwork.Backend.Application.Mailbox;
using SciFiLarpNetwork.Backend.Application.Messages;
using SciFiLarpNetwork.Backend.Domain.Encryption;
using SciFiLarpNetwork.Backend.Domain.Events.CharacterEvents;
using SciFiLarpNetwork.Backend.Domain.Events.EncryptionEvents;
using SciFiLarpNetwork.Backend.Infrastructure.ClientRequests;
using SciFiLarpNetwork.Backend.Infrastructure.Encryption;
using SciFiLarpNetwork.Backend.Infrastructure.Inboxes.InboxDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Messages;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;
using SciFiLarpNetwork.Backend.Infrastructure.Players.PlayerDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.ProtectionLevels;

namespace SciFiLarpNetwork.Backend.Infrastructure.Mailbox;

/// <summary>
/// Like every inbox change, an encryption takes the character's stream for writing. So a game master's dialog opened
/// before it is stale and overwrites nothing, and an encryption that loses the commit runs again on the level that won.
/// </summary>
internal sealed class InboxEncryptionService(
    AttributedSessionFactory sessions,
    ClientRequestStore requests,
    IMailboxService mailbox,
    TimeProvider timeProvider) : IInboxEncryptionService
{
    private const string EncryptAction = "mailbox/encrypt-inbox";
    private const int Attempts = 5;

    public async Task<MessageResult<MailboxSummary>> EncryptAsync(MessageOwner owner, Guid requestId,
        InboxEncryption encryption, CancellationToken cancellationToken = default)
    {
        if (requestId == Guid.Empty)
        {
            return MessageResults.Failure<MailboxSummary>(MessageOutcome.InvalidRequestId);
        }

        var request = ClientRequest.Create(owner.CharacterId, EncryptAction, requestId,
            new { owner.NetworkId, encryption.Proof.EncryptionRequestId, encryption.Levels });
        for (var attempt = 0; attempt < Attempts; attempt++)
        {
            if (await TryEncryptAsync(owner, request, encryption, cancellationToken) is { } outcome)
            {
                return outcome == MessageOutcome.Succeeded
                    ? await mailbox.GetMailboxAsync(owner, cancellationToken)
                    : MessageResults.Failure<MailboxSummary>(outcome);
            }
        }

        return MessageResults.Failure<MailboxSummary>(MessageOutcome.ConcurrentChange);
    }

    public async Task<MessageResult<ClosedInboxEncryption>> CloseRequestAsync(MessageOwner owner, Guid requestId,
        CancellationToken cancellationToken = default)
    {
        if (requestId == Guid.Empty)
        {
            return MessageResults.Failure<ClosedInboxEncryption>(MessageOutcome.InvalidRequestId);
        }

        await using (var query = sessions.QuerySession())
        {
            if (await query.FindOpenInboxIdAsync(owner, cancellationToken) is null)
            {
                return MessageResults.Failure<ClosedInboxEncryption>(MessageOutcome.NoSenderInbox);
            }
        }

        var first = await requests.CloseAsync(owner.CharacterId, EncryptAction, requestId, cancellationToken);
        return MessageResults.Success(new ClosedInboxEncryption(first is not null));
    }

    /// <returns><see langword="null"/> when another change was saved first and nothing was written.</returns>
    private async Task<MessageOutcome?> TryEncryptAsync(MessageOwner owner, ClientRequest request,
        InboxEncryption encryption, CancellationToken cancellationToken)
    {
        await using var session = sessions.OpenSession(owner.CharacterId.ToString("D"));
        if (await KnownAsync(session, request, cancellationToken) is { } known)
        {
            return known;
        }

        var character = await session.Events.FetchForWriting<CharacterDocument>(owner.CharacterId, cancellationToken);
        if (character.Aggregate is not { } current
            || await session.FindOpenInboxIdAsync(owner, cancellationToken) is not { } inboxId
            || await session.LoadAsync<InboxDocument>(inboxId, cancellationToken) is not { } inbox)
        {
            return MessageOutcome.NoSenderInbox;
        }

        var now = timeProvider.GetUtcNow();
        var approved = await session.FetchApprovedAsync(encryption.Proof, owner.CharacterId, owner.NetworkId,
            asked => asked.ItemKind == EncryptedItemKind.Inbox && asked.InboxId == inboxId, now, cancellationToken);
        if (approved?.Aggregate is not { HelperCharacterId: { } helperId, Level: { } level } help)
        {
            // Another copy of this confirmation may have used the approval after its id was looked up.
            return await KnownAsync(session, request, cancellationToken) ?? MessageOutcome.EncryptionProofInvalid;
        }

        if (inbox.CompareEncryption(level) != encryption.Levels)
        {
            return MessageOutcome.EncryptionLevelsChanged;
        }

        approved.AppendOne(new EncryptionRequestUsed(help.Id, now));
        character.AppendOne(new CharacterInboxesChanged(owner.CharacterId, [inboxId], now));
        session.Events.Append(inboxId, await session.InboxLevelChangedAsync(inbox, current.Name, level,
            new LevelHelp(helperId, help.Id), now, cancellationToken));
        requests.SaveResult(session, request, new SavedClientRequest(inboxId, inbox.Version + 1));
        return await session.TrySaveFirstAsync(cancellationToken) ? MessageOutcome.Succeeded : null;
    }

    /// <returns>The outcome of a client request id already saved, or <see langword="null"/> for a new one.</returns>
    private static async Task<MessageOutcome?> KnownAsync(IQuerySession session, ClientRequest request,
        CancellationToken cancellationToken) =>
        (await ClientRequestStore.FindAsync(session, request, cancellationToken)).Match switch
        {
            ClientRequestMatch.New => null,
            ClientRequestMatch.Repeated => MessageOutcome.Succeeded,
            ClientRequestMatch.Cancelled => MessageOutcome.RequestCancelled,
            _ => MessageOutcome.RequestIdInUse
        };
}
