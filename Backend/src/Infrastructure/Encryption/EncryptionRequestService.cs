using JasperFx;
using Marten;
using SciFiLarpNetwork.Backend.Application.Encryption;
using SciFiLarpNetwork.Backend.Application.GameSettings;
using SciFiLarpNetwork.Backend.Application.Messages;
using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Application.Storages;
using SciFiLarpNetwork.Backend.Domain.ContentTrees;
using SciFiLarpNetwork.Backend.Domain.Encryption;
using SciFiLarpNetwork.Backend.Domain.Events.EncryptionEvents;
using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Domain.Identifiers;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Domain.Storages;
using SciFiLarpNetwork.Backend.Infrastructure.ClientRequests;
using SciFiLarpNetwork.Backend.Infrastructure.Encryption.EncryptionDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Inboxes.InboxDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Messages;
using SciFiLarpNetwork.Backend.Infrastructure.NetworkSignIn.CharacterSessionDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;
using SciFiLarpNetwork.Backend.Infrastructure.Secrets;
using SciFiLarpNetwork.Backend.Infrastructure.Storages;
using SciFiLarpNetwork.Backend.Infrastructure.Storages.StorageDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Encryption;

/// <summary>
/// Each request is its own stream, so an opening, an approval, a cancellation and the owner's confirmation race for its next
/// version and only one commits; the others run again on the request as the winner left it. A request ends with its owner's
/// session, because the session's document is deleted then.
/// </summary>
internal sealed class EncryptionRequestService(
    AttributedSessionFactory sessions,
    ClientRequestStore requests,
    ICharacterGameFlagService gameFlags,
    IGameSettingsService<HackingSettings> hackingSettings,
    TimeProvider timeProvider) : IEncryptionRequestService
{
    private const string ApproveAction = "encryption/approve";
    private const int Attempts = 5;

    private static readonly GroupedCodeText Codes = new(EncryptionRules.RequestCodeLength);

    public async Task<EncryptionResult<EncryptionRequest>> RequestForItemAsync(EncryptionOwner owner,
        EncryptedItemKind itemKind, Guid itemId, CancellationToken cancellationToken = default)
    {
        await using (var query = sessions.QuerySession())
        {
            if (!await query.HasStorageNetworkAsync(new StorageOwner(owner.CharacterId, owner.NetworkId), cancellationToken))
            {
                return Failure<EncryptionRequest>(EncryptionOutcome.StorageClosed);
            }

            var storage = await LoadStorageAsync(query, owner.CharacterId, owner.NetworkId, cancellationToken);
            if (StorageTrees.VersionOf(storage, itemKind, itemId) is null)
            {
                return Failure<EncryptionRequest>(EncryptionOutcome.NotFound);
            }
        }

        return await RequestAsync(new EncryptionTarget(owner, itemKind, ItemId: itemId), cancellationToken);
    }

    public async Task<EncryptionResult<EncryptionRequest>> RequestForMoveAsync(EncryptionOwner owner,
        EncryptedItemKind itemKind, Guid itemId, Guid destinationFolderId, CancellationToken cancellationToken = default)
    {
        await using (var query = sessions.QuerySession())
        {
            if (!await query.HasStorageNetworkAsync(new StorageOwner(owner.CharacterId, owner.NetworkId), cancellationToken))
            {
                return Failure<EncryptionRequest>(EncryptionOutcome.StorageClosed);
            }

            var storage = await LoadStorageAsync(query, owner.CharacterId, owner.NetworkId, cancellationToken);
            if (MoveRefusal(storage, itemKind, itemId, destinationFolderId) is { } refusal)
            {
                return Failure<EncryptionRequest>(refusal);
            }
        }

        return await RequestAsync(
            new EncryptionTarget(owner, itemKind, ItemId: itemId, DestinationFolderId: destinationFolderId), cancellationToken);
    }

    public Task<EncryptionResult<EncryptionRequest>> RequestForMessageAsync(EncryptionOwner owner, Guid inboxId,
        CancellationToken cancellationToken = default) =>
        RequestAsync(new EncryptionTarget(owner, EncryptedItemKind.Message, InboxId: inboxId), cancellationToken);

    public async Task<EncryptionResult<EncryptionRequest>> RequestForInboxAsync(EncryptionOwner owner,
        CancellationToken cancellationToken = default)
    {
        await using var query = sessions.QuerySession();
        return await query.FindOpenInboxIdAsync(new MessageOwner(owner.CharacterId, owner.NetworkId), cancellationToken)
            is { } inboxId
            ? await RequestAsync(new EncryptionTarget(owner, EncryptedItemKind.Inbox, InboxId: inboxId), cancellationToken)
            : Failure<EncryptionRequest>(EncryptionOutcome.NoInbox);
    }

    public async Task<EncryptionResult<EncryptionRequest>> GetAsync(EncryptionOwner owner, Guid encryptionRequestId,
        CancellationToken cancellationToken = default)
    {
        await using var query = sessions.QuerySession();
        return await query.LoadAsync<EncryptionRequestDocument>(encryptionRequestId, cancellationToken) is { } request
            && IsOwnedBy(request, owner)
                ? Success(await ToRequestAsync(query, request, cancellationToken))
                : Failure<EncryptionRequest>(EncryptionOutcome.NotFound);
    }

    public Task CancelAsync(EncryptionOwner owner, Guid encryptionRequestId,
        CancellationToken cancellationToken = default) =>
        LostRaces.RetriedAsync(async () =>
        {
            await using var session = sessions.OpenSession(owner.CharacterId.ToString("D"));
            var request = await session.LoadAsync<EncryptionRequestDocument>(encryptionRequestId, cancellationToken);
            if (request is null || !IsOwnedBy(request, owner) || !IsLive(request))
            {
                return false;
            }

            var stream = await session.Events.FetchForWriting<EncryptionRequestDocument>(encryptionRequestId, cancellationToken);
            if (stream.Aggregate is not { } current || !IsLive(current))
            {
                return false;
            }

            stream.AppendOne(new EncryptionRequestCancelled(encryptionRequestId, timeProvider.GetUtcNow()));
            await session.SaveChangesAsync(cancellationToken);
            return true;
        });

    public async Task<EncryptionResult<OpenedEncryptionRequest>> OpenAsync(EncryptionHelper helper, string? code,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(code) || Codes.Normalize(code) is not { } normalized)
        {
            return Failure<OpenedEncryptionRequest>(EncryptionOutcome.UnknownCode);
        }

        var level = await LevelAsync(helper.CharacterId, cancellationToken);
        var settings = (await hackingSettings.GetAsync(cancellationToken)).Values;
        return await LostRaces.RetriedAsync(() => OpenOnceAsync(helper, normalized, level, settings, cancellationToken));
    }

    public async Task<EncryptionResult<EncryptionApproval>> ApproveAsync(EncryptionHelper helper, Guid requestId,
        Guid encryptionRequestId, int level, CancellationToken cancellationToken = default)
    {
        if (requestId == Guid.Empty)
        {
            return Failure<EncryptionApproval>(EncryptionOutcome.InvalidRequestId);
        }

        var request = ClientRequest.Create(helper.CharacterId, ApproveAction, requestId,
            new { helper.NetworkId, encryptionRequestId, level });
        var highestLevel = await LevelAsync(helper.CharacterId, cancellationToken);
        for (var attempt = 0; attempt < Attempts; attempt++)
        {
            if (await TryApproveAsync(helper, request, encryptionRequestId, level, highestLevel, cancellationToken) is { } answer)
            {
                return answer;
            }
        }

        return Failure<EncryptionApproval>(EncryptionOutcome.ConcurrentChange);
    }

    /// <summary>A code already taken, live or not, is replaced by a new one.</summary>
    private async Task<EncryptionResult<EncryptionRequest>> RequestAsync(EncryptionTarget target,
        CancellationToken cancellationToken)
    {
        var owner = target.Owner;
        for (var attempt = 0; attempt < Attempts; attempt++)
        {
            var id = Guid.NewGuid();
            var now = timeProvider.GetUtcNow();
            await using var session = sessions.OpenSession(owner.CharacterId.ToString("D"));
            session.Events.StartStream<EncryptionRequestDocument>(id, new EncryptionRequested(id, Codes.Create(),
                owner.CharacterId, owner.NetworkId, owner.SessionId, target.ItemKind, target.ItemId,
                target.InboxId, target.DestinationFolderId,
                now + EncryptionRules.RequestLifetime, now));
            try
            {
                await session.SaveChangesAsync(cancellationToken);
            }
            catch (DocumentAlreadyExistsException)
            {
                continue;
            }

            await using var query = sessions.QuerySession();
            var created = await query.LoadAsync<EncryptionRequestDocument>(id, cancellationToken);
            return Success(await ToRequestAsync(query, created!, cancellationToken));
        }

        return Failure<EncryptionRequest>(EncryptionOutcome.ConcurrentChange);
    }

    private async Task<EncryptionResult<OpenedEncryptionRequest>> OpenOnceAsync(EncryptionHelper helper, string code,
        int highestLevel, HackingSettings settings, CancellationToken cancellationToken)
    {
        await using var session = sessions.OpenSession(helper.CharacterId.ToString("D"));
        var found = await session.Query<EncryptionRequestDocument>()
            .FirstOrDefaultAsync(request => request.Code == code, cancellationToken);
        if (found is null)
        {
            return Failure<OpenedEncryptionRequest>(EncryptionOutcome.UnknownCode);
        }

        var stream = await session.Events.FetchForWriting<EncryptionRequestDocument>(found.Id, cancellationToken);
        var request = stream.Aggregate!;
        if (!await CanBeApprovedAsync(session, request, helper, cancellationToken))
        {
            return Failure<OpenedEncryptionRequest>(EncryptionOutcome.NoLongerValid);
        }

        var opening = request.Openings.GetValueOrDefault(helper.CharacterId);
        if ((opening?.Game ?? await session.LoadGameAsync(request, settings, cancellationToken)) is not { } game)
        {
            return Failure<OpenedEncryptionRequest>(EncryptionOutcome.NoLongerValid);
        }

        var choices = game.Choices(EncryptionRules.MinimumLevel, highestLevel);
        if (choices.Count == 0)
        {
            return new EncryptionResult<OpenedEncryptionRequest>(EncryptionOutcome.LevelTooLow, null, game.OnlyLevel);
        }

        var lifetime = EncryptionRules.OpenedRequestLifetime(game.Settings, choices.Max(choice => choice.Seconds));
        if (opening is null || lifetime > opening.Lifetime)
        {
            var now = timeProvider.GetUtcNow();
            var enoughUntil = now + lifetime;
            var expiresAt = enoughUntil > request.ExpiresAtUtc ? enoughUntil : request.ExpiresAtUtc;
            stream.AppendOne(new EncryptionRequestOpened(request.Id, helper.CharacterId, game, lifetime, expiresAt, now));
            await session.SaveChangesAsync(cancellationToken);
        }

        return Success(new OpenedEncryptionRequest(request.Id,
            NameBasedIds.Create(request.Id, helper.CharacterId.ToString("D")), request.ItemKind,
            await OwnerInboxNameAsync(request, cancellationToken), game.OnlyLevel is not null, choices,
            game.Settings.MaxKeystrokesPerSecond));
    }

    /// <returns><see langword="null"/> when another change was saved first and nothing was written.</returns>
    private async Task<EncryptionResult<EncryptionApproval>?> TryApproveAsync(EncryptionHelper helper, ClientRequest request,
        Guid encryptionRequestId, int level, int highestLevel, CancellationToken cancellationToken)
    {
        await using var session = sessions.OpenSession(helper.CharacterId.ToString("D"));
        if (await KnownAsync(session, request, cancellationToken) is { } known)
        {
            return known;
        }

        if (await session.LoadAsync<EncryptionRequestDocument>(encryptionRequestId, cancellationToken) is null)
        {
            return Failure<EncryptionApproval>(EncryptionOutcome.NoLongerValid);
        }

        var stream = await session.Events.FetchForWriting<EncryptionRequestDocument>(encryptionRequestId, cancellationToken);
        var current = stream.Aggregate!;
        if (!await CanBeApprovedAsync(session, current, helper, cancellationToken))
        {
            // Another copy of this approval may have been saved after its id was looked up.
            return await KnownAsync(session, request, cancellationToken)
                ?? Failure<EncryptionApproval>(EncryptionOutcome.NoLongerValid);
        }

        var now = timeProvider.GetUtcNow();
        if (LevelRefusal(current.Openings.GetValueOrDefault(helper.CharacterId), level, highestLevel, now) is { } refusal)
        {
            return Failure<EncryptionApproval>(refusal);
        }

        stream.AppendOne(new EncryptionRequestApproved(encryptionRequestId, helper.CharacterId, current.OwnerCharacterId,
            level, now + EncryptionRules.ApprovedLifetime, now));
        requests.SaveResult(session, request, new SavedClientRequest(encryptionRequestId, RecordVersion: 1));
        try
        {
            return await session.TrySaveChangesAsync(cancellationToken)
                ? Success(new EncryptionApproval(encryptionRequestId, level))
                : null;
        }
        catch (DocumentAlreadyExistsException)
        {
            return null;
        }
    }

    /// <returns>Why the level cannot be given now, or <see langword="null"/> when it can.</returns>
    private static EncryptionOutcome? LevelRefusal(StoredEncryptionOpening? opening, int level, int highestLevel,
        DateTimeOffset now)
    {
        if (level < EncryptionRules.MinimumLevel || level > highestLevel || (opening?.Game.OnlyLevel ?? level) != level)
        {
            return EncryptionOutcome.LevelNotAllowed;
        }

        return opening is null || (now - opening.OpenedAtUtc).TotalSeconds < opening.Game.Seconds(level)
            ? EncryptionOutcome.TooEarly
            : null;
    }

    /// <returns>Why the move cannot be asked for, or <see langword="null"/> when it can.</returns>
    private static EncryptionOutcome? MoveRefusal(StorageDocument? storage, EncryptedItemKind itemKind, Guid itemId,
        Guid destinationFolderId)
    {
        if (StorageTrees.VersionOf(storage, itemKind, itemId) is null)
        {
            return EncryptionOutcome.NotFound;
        }

        var nodes = StorageTrees.CurrentNodes(storage);
        var moved = nodes.Single(node => node.Id == itemId) with { ParentId = destinationFolderId };
        return ContentTree.CheckPlacement(nodes, moved) switch
        {
            ContentTreeProblem.None => StorageTrees.NeedsEncryptionToMove(storage!, itemId, destinationFolderId)
                ? null
                : EncryptionOutcome.NotNeeded,
            ContentTreeProblem.NameAlreadyUsed => EncryptionOutcome.NameUsedInFolder,
            _ => EncryptionOutcome.NotFound
        };
    }

    /// <returns>The answer to a client request id already saved, or <see langword="null"/> for a new one.</returns>
    private static async Task<EncryptionResult<EncryptionApproval>?> KnownAsync(IQuerySession session,
        ClientRequest request, CancellationToken cancellationToken)
    {
        var (match, first) = await ClientRequestStore.FindAsync(session, request, cancellationToken);
        return match switch
        {
            ClientRequestMatch.New => null,
            ClientRequestMatch.Cancelled => Failure<EncryptionApproval>(EncryptionOutcome.RequestCancelled),
            ClientRequestMatch.Repeated when first is not null &&
                await session.LoadAsync<EncryptionRequestDocument>(first.RecordId, cancellationToken) is { Level: { } level } =>
                Success(new EncryptionApproval(first.RecordId, level)),
            _ => Failure<EncryptionApproval>(EncryptionOutcome.RequestIdInUse)
        };
    }

    private async Task<bool> CanBeApprovedAsync(IQuerySession session, EncryptionRequestDocument request,
        EncryptionHelper helper, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        return request.NetworkId == helper.NetworkId
            && request.StateAt(now) == EncryptionRequestState.Open
            && await session.LoadAsync<CharacterSessionDocument>(request.OwnerSessionId, cancellationToken) is { } ownerSession
            && ownerSession.ExpiresAtUtc > now;
    }

    private async Task<string?> OwnerInboxNameAsync(EncryptionRequestDocument request, CancellationToken cancellationToken)
    {
        await using var query = sessions.QuerySession();
        var inboxId = await query.FindOpenInboxIdAsync(
            new MessageOwner(request.OwnerCharacterId, request.NetworkId), cancellationToken);
        return inboxId is { } id ? (await query.LoadAsync<InboxDocument>(id, cancellationToken))?.Name : null;
    }

    private async Task<EncryptionRequest> ToRequestAsync(IQuerySession query, EncryptionRequestDocument request,
        CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var state = request.StateAt(now);
        var isLive = state is EncryptionRequestState.Open or EncryptionRequestState.Approved;
        return new EncryptionRequest(
            request.Id,
            request.Code,
            request.ItemKind,
            state,
            isLive ? (int)Math.Ceiling((request.ExpiresAtUtc - now).TotalSeconds) : 0,
            request.Level,
            request.Openings.Count > 0,
            state == EncryptionRequestState.Open
                && await OwnLevelAsync(request.OwnerCharacterId, cancellationToken) is not null,
            state == EncryptionRequestState.Approved
                ? await ComparisonAsync(query, request, cancellationToken)
                : null);
    }

    private static async Task<EncryptionComparison?> ComparisonAsync(IQuerySession query, EncryptionRequestDocument request,
        CancellationToken cancellationToken)
    {
        if (request.Level is not { } level)
        {
            return null;
        }

        if (request is { ItemKind: EncryptedItemKind.Inbox, InboxId: { } inboxId })
        {
            return (await query.LoadAsync<InboxDocument>(inboxId, cancellationToken))?.CompareEncryption(level);
        }

        if (request.ItemId is not { } itemId)
        {
            return null;
        }

        var storage = await LoadStorageAsync(query, request.OwnerCharacterId, request.NetworkId, cancellationToken);
        return StorageTrees.VersionOf(storage, request.ItemKind, itemId) is { } version
            ? CompareLevels(storage!, request, itemId, version, level)
            : null;
    }

    /// <returns>For a move, the levels of the item before and after it; <see langword="null"/> when its folder is gone.</returns>
    private static EncryptionComparison? CompareLevels(StorageDocument storage, EncryptionRequestDocument request,
        Guid itemId, long version, int level)
    {
        if (request.DestinationFolderId is not { } folderId)
        {
            return StorageTrees.CompareEncryption(storage, itemId, version, level);
        }

        return StorageTrees.CurrentFolder(storage, folderId) is null
            ? null
            : new EncryptionComparison(version, StorageTrees.EffectiveLevels(storage)[itemId],
                StorageTrees.EffectiveLevelWith(storage, itemId, node => node with { ParentId = folderId }));
    }

    private Task<int?> OwnLevelAsync(Guid characterId, CancellationToken cancellationToken) =>
        gameFlags.GetLevelWithAccessAsync(characterId, GameFlag.ImprovesCybersecurity, cancellationToken);

    /// <summary>The level of a helper whose access was checked before; one that lost it since gives the lowest.</summary>
    private async Task<int> LevelAsync(Guid characterId, CancellationToken cancellationToken) =>
        await OwnLevelAsync(characterId, cancellationToken) ?? EncryptionRules.MinimumLevel;

    private static Task<StorageDocument?> LoadStorageAsync(IQuerySession query, Guid characterId, Guid networkId,
        CancellationToken cancellationToken) =>
        query.LoadAsync<StorageDocument>(StorageRules.StreamId(characterId, networkId), cancellationToken);

    private bool IsLive(EncryptionRequestDocument request) =>
        request.StateAt(timeProvider.GetUtcNow()) is EncryptionRequestState.Open or EncryptionRequestState.Approved;

    private static bool IsOwnedBy(EncryptionRequestDocument request, EncryptionOwner owner) =>
        request.OwnerCharacterId == owner.CharacterId
        && request.NetworkId == owner.NetworkId
        && request.OwnerSessionId == owner.SessionId;

    private static EncryptionResult<T> Success<T>(T value)
        where T : class =>
        new(EncryptionOutcome.Succeeded, value);

    private static EncryptionResult<T> Failure<T>(EncryptionOutcome outcome)
        where T : class =>
        new(outcome, null);
}
