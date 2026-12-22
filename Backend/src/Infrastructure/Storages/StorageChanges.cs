using JasperFx;
using JasperFx.Events;
using Marten;
using Microsoft.Extensions.Logging;
using SciFiLarpNetwork.Backend.Application.Storages;
using SciFiLarpNetwork.Backend.Domain.Events.StorageEvents;
using SciFiLarpNetwork.Backend.Domain.Storages;
using SciFiLarpNetwork.Backend.Infrastructure.ClientRequests;
using SciFiLarpNetwork.Backend.Infrastructure.Networks;
using SciFiLarpNetwork.Backend.Infrastructure.Networks.NetworkDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;
using SciFiLarpNetwork.Backend.Infrastructure.Storages.StorageDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Storages;

/// <summary>
/// Runs a Storage command. The client request id is looked up first; then the command decides on the Storage as it is
/// now, and its event is committed with the request's first result. Every change is appended to the Storage's one stream,
/// so the tree rules are decided on the whole Storage; a command that loses the commit runs again on the Storage that won,
/// so only a change to the same folder or file refuses it. A Storage never used before is started with its random
/// identifier in the same commit; two first uses start the same stream, and only one commits.
/// </summary>
/// <remarks>
/// The first item of an empty Storage on the default network first takes the lock of the network-default stream, which
/// Make default also takes before deciding which characters keep the old default network. So Make default always sees
/// that first item, or the first item sees the new default and that the character no longer has the network. First
/// items of different characters take turns on that lock instead of failing on each other; first items on other
/// networks never take it, since Make default never takes those away.
/// </remarks>
internal sealed partial class StorageChanges(
    AttributedSessionFactory sessions,
    ClientRequestStore requests,
    StreamLocks streamLocks,
    TimeProvider timeProvider,
    ILogger<StorageChanges> logger)
{
    private const int Attempts = 5;

    /// <param name="content">Everything the request says, so the same id with anything else is told apart.</param>
    /// <param name="addsItem">Whether the command adds a folder or file, so it may be the Storage's first item.</param>
    public async Task<StorageResult<SavedStorageItem>> ChangeAsync<TContent>(
        StorageOwner owner,
        StorageAction action,
        Guid requestId,
        TContent content,
        bool addsItem,
        Func<StorageContext, Task<StorageDecision>> decide,
        CancellationToken cancellationToken)
    {
        if (requestId == Guid.Empty)
        {
            return Failure(StorageOutcome.InvalidRequestId);
        }

        var request = ClientRequest.Create(owner.CharacterId, StorageActions.Name(action), requestId,
            new { owner.NetworkId, content });
        for (var attempt = 0; attempt < Attempts; attempt++)
        {
            try
            {
                if (await TryChangeAsync(owner, request, addsItem, decide, cancellationToken) is { } answer)
                {
                    return answer;
                }
            }
            catch (Exception exception) when (exception.IsLockTimeout())
            {
                // Nothing was written. Another wait could outlast the web client's 15 s, so the user saves again instead.
                LogLockTimeout(exception);
                return Failure(StorageOutcome.ConcurrentChange);
            }
        }

        return Failure(StorageOutcome.ConcurrentChange);
    }

    public async Task<StorageResult<ClosedStorageRequest>> CloseRequestAsync(StorageOwner owner, StorageAction action,
        Guid requestId, CancellationToken cancellationToken)
    {
        if (requestId == Guid.Empty)
        {
            return new StorageResult<ClosedStorageRequest>(StorageOutcome.InvalidRequestId, null);
        }

        await using (var query = sessions.QuerySession())
        {
            if (!await query.HasStorageNetworkAsync(owner, cancellationToken))
            {
                return new StorageResult<ClosedStorageRequest>(StorageOutcome.Closed, null);
            }
        }

        var first = await requests.CloseAsync(owner.CharacterId, StorageActions.Name(action), requestId, cancellationToken);
        return new StorageResult<ClosedStorageRequest>(StorageOutcome.Succeeded,
            new ClosedStorageRequest(first is null ? null : new SavedStorageItem(first.RecordId, first.RecordVersion)));
    }

    /// <returns><see langword="null"/> when another change was saved first and nothing was written.</returns>
    private async Task<StorageResult<SavedStorageItem>?> TryChangeAsync(
        StorageOwner owner,
        ClientRequest request,
        bool addsItem,
        Func<StorageContext, Task<StorageDecision>> decide,
        CancellationToken cancellationToken)
    {
        await using var session = sessions.OpenSession(owner.CharacterId.ToString("D"));
        var (match, first) = await ClientRequestStore.FindAsync(session, request, cancellationToken);
        if (match != ClientRequestMatch.New)
        {
            return Known(match, first);
        }

        var streamId = StorageRules.StreamId(owner.CharacterId, owner.NetworkId);
        var current = await session.LoadAsync<StorageDocument>(streamId, cancellationToken);
        var isLocked = addsItem && IsEmpty(current);
        if (isLocked)
        {
            await LockNetworkDefaultAsync(session, owner.NetworkId, cancellationToken);
        }

        if (!await session.HasStorageNetworkAsync(owner, cancellationToken))
        {
            return Failure(StorageOutcome.Closed);
        }

        var stream = current is null
            ? null
            : await session.Events.FetchForWriting<StorageDocument>(streamId, cancellationToken);
        if (addsItem && !isLocked && IsEmpty(stream?.Aggregate))
        {
            // The last item was removed between the two reads, so this add is now a first item and runs again locked.
            return null;
        }

        var decision = await decide(new StorageContext(session, streamId, stream?.Aggregate));
        if (decision.Outcome != StorageOutcome.Succeeded)
        {
            return await RefuseAsync(session, request, decision.Outcome, cancellationToken);
        }

        var saved = decision.Unchanged ?? Append(session, owner, streamId, stream, decision);
        requests.SaveResult(session, request, new SavedClientRequest(saved.ItemId, saved.Version));
        return await TrySaveAsync(session, cancellationToken) ? Success(saved) : null;
    }

    /// <summary>A Storage never used before starts with its random identifier, at version 1.</summary>
    private SavedStorageItem Append(
        IDocumentSession session,
        StorageOwner owner,
        Guid streamId,
        IEventStream<StorageDocument>? stream,
        StorageDecision decision)
    {
        if (stream is null)
        {
            session.Events.StartStream<StorageDocument>(streamId, Created(owner, streamId), decision.Change!);
            return new SavedStorageItem(decision.ItemId, 2);
        }

        stream.AppendOne(decision.Change!);
        var fetchedVersion = stream.StartingVersion
            ?? throw new InvalidOperationException("A fetched Storage stream has a version.");
        return new SavedStorageItem(decision.ItemId, fetchedVersion + 1);
    }

    public StorageCreated Created(StorageOwner owner, Guid streamId) =>
        new(streamId, Guid.NewGuid(), owner.CharacterId, owner.NetworkId, timeProvider.GetUtcNow());

    private static bool IsEmpty(StorageDocument? storage) => (storage?.CurrentItemCount ?? 0) == 0;

    /// <summary>
    /// Make default keeps only the old default network, so only a Storage on the default network has anything to lock.
    /// </summary>
    private async Task LockNetworkDefaultAsync(IDocumentSession session, Guid networkId,
        CancellationToken cancellationToken)
    {
        if (await session.LoadDefaultNetworkIdAsync(cancellationToken) == networkId)
        {
            await streamLocks.FetchForExclusiveWritingAsync<NetworkDefaultDocument>(session,
                NetworkDefaultDocument.StreamId, cancellationToken);
        }
    }

    /// <summary>
    /// Another copy of the request may have been saved after its id was looked up, and the command is then refused because
    /// of its own change. The id is saved with that change, so looking it up again tells.
    /// </summary>
    private static async Task<StorageResult<SavedStorageItem>> RefuseAsync(
        IQuerySession session,
        ClientRequest request,
        StorageOutcome refusal,
        CancellationToken cancellationToken)
    {
        var (match, first) = await ClientRequestStore.FindAsync(session, request, cancellationToken);
        return match == ClientRequestMatch.New ? Failure(refusal) : Known(match, first);
    }

    /// <returns>
    /// <see langword="false"/> when the Storage moved on, or it was started or another copy of this request was saved first.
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

    private static StorageResult<SavedStorageItem> Known(ClientRequestMatch match, SavedClientRequest? first) =>
        match switch
        {
            ClientRequestMatch.Repeated when first is not null =>
                Success(new SavedStorageItem(first.RecordId, first.RecordVersion)),
            ClientRequestMatch.Cancelled => Failure(StorageOutcome.RequestCancelled),
            _ => Failure(StorageOutcome.RequestIdInUse)
        };

    private static StorageResult<SavedStorageItem> Success(SavedStorageItem saved) => new(StorageOutcome.Succeeded, saved);

    private static StorageResult<SavedStorageItem> Failure(StorageOutcome outcome) => new(outcome, null);

    [LoggerMessage(Level = LogLevel.Warning, Message = "A Storage change waited too long for a stream lock and was asked to save again.")]
    private partial void LogLockTimeout(Exception exception);
}
