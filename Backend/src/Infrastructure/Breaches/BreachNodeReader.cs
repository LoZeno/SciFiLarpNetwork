using Marten;
using SciFiLarpNetwork.Backend.Application.Breaches;
using SciFiLarpNetwork.Backend.Application.NetworkSignIn;
using SciFiLarpNetwork.Backend.Domain.Breaches;
using SciFiLarpNetwork.Backend.Domain.Characters;
using SciFiLarpNetwork.Backend.Domain.Inboxes;
using SciFiLarpNetwork.Backend.Infrastructure.Inboxes.InboxDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Networks;
using SciFiLarpNetwork.Backend.Infrastructure.Networks.NetworkDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.NetworkSignIn;
using SciFiLarpNetwork.Backend.Infrastructure.Players;
using SciFiLarpNetwork.Backend.Infrastructure.Players.PlayerDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.ProtectionLevels;
using SciFiLarpNetwork.Backend.Infrastructure.Storages.StorageDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Breaches;

/// <summary>Decides which inboxes and Storages a hacker can see (SPEC-68), in the session of the caller's own work.</summary>
internal sealed class BreachNodeReader(IGameDayClock gameDayClock)
{
    /// <returns>The nodes by label, an inbox before the Storage of the same label.</returns>
    public async Task<IReadOnlyList<ReachableNode>> ListAsync(IQuerySession session, OpenBreach breach,
        CancellationToken cancellationToken)
    {
        if (await session.LoadAsync<NetworkDocument>(breach.NetworkId, cancellationToken) is not { } network)
        {
            return [];
        }

        var inboxes = await session.Query<InboxDocument>()
            .Where(inbox => inbox.NetworkId == network.Id && inbox.IsOpen && inbox.CharacterId != breach.CharacterId)
            .ToListAsync(cancellationToken);
        var storages = await session.Query<StorageDocument>()
            .Where(storage => storage.NetworkId == network.Id && storage.CurrentItemCount > 0
                              && storage.CharacterId != breach.CharacterId)
            .Select(storage => new ReachableStorage(storage.StorageId, storage.CharacterId, storage.ProtectionLevel,
                storage.LevelRaisedVersion, storage.Version))
            .ToListAsync(cancellationToken);
        var present = await LoadPresentAsync(session,
            [.. inboxes.Select(inbox => inbox.CharacterId).Union(storages.Select(storage => storage.CharacterId))],
            cancellationToken);
        var defaultNetworkId = await session.LoadDefaultNetworkIdAsync(cancellationToken);
        var inboxNames = inboxes.ToDictionary(inbox => inbox.CharacterId, inbox => inbox.Name);
        var inboxNodes = inboxes
            .Where(inbox => present.ContainsKey(inbox.CharacterId))
            .Select(inbox => new ReachableNode(inbox.Id, BreachNodeKind.Inbox,
                InboxAddresses.Format(inbox.Name, network.Code),
                NodeTargetNames.Format(inbox.Name, network.Code, present[inbox.CharacterId].Name),
                inbox.ProtectionLevel, inbox.LevelRaisedVersion, inbox.Version));
        var storageNodes = storages
            .Where(storage => present.TryGetValue(storage.CharacterId, out var character)
                              && new CharacterNetworkSet(character.NetworkIds, character.HasDefaultNetwork)
                                  .Held(defaultNetworkId).Contains(network.Id))
            .Select(storage =>
            {
                var storageName = storage.StorageId.ToString("D");
                return new ReachableNode(storage.StorageId, BreachNodeKind.Storage,
                    InboxAddresses.Format(inboxNames.GetValueOrDefault(storage.CharacterId) ?? storageName, network.Code),
                    NodeTargetNames.Format(storageName, network.Code, present[storage.CharacterId].Name),
                    storage.ProtectionLevel ?? 0, storage.LevelRaisedVersion ?? 0, storage.Version);
            });
        return
        [
            .. inboxNodes.Concat(storageNodes)
                .OrderBy(node => node.Label, StringComparer.OrdinalIgnoreCase)
                .ThenBy(node => node.Kind)
        ];
    }

    /// <returns><see langword="null"/> for a node that is not listed, whether or not it exists.</returns>
    public async Task<ReachableNode?> FindAsync(IQuerySession session, OpenBreach breach, Guid nodeId,
        CancellationToken cancellationToken) =>
        (await ListAsync(session, breach, cancellationToken)).FirstOrDefault(node => node.NodeId == nodeId);

    /// <returns>The node of the kind when it is open, or else why it is not.</returns>
    public async Task<(BreachNodeRefusal? Refusal, OpenNode? Found)> FindOpenAsync(IQuerySession session, OpenBreach breach,
        Guid nodeId, BreachNodeKind kind, CancellationToken cancellationToken)
    {
        if (await session.FindOpenBreachAsync(breach, cancellationToken) is not { } open)
        {
            return (BreachNodeRefusal.BreachEnded, null);
        }

        return await FindAsync(session, breach, nodeId, cancellationToken) is not { } node || node.Kind != kind
            ? (BreachNodeRefusal.NotFound, null)
            : node.IsOpenIn(open) ? (null, new OpenNode(node, open)) : (BreachNodeRefusal.NotOpen, null);
    }

    /// <returns>The nodes of the kind that are open right now; none when the breach has ended.</returns>
    public async Task<IReadOnlyList<OpenNode>> ListOpenAsync(IQuerySession session, OpenBreach breach, BreachNodeKind kind,
        CancellationToken cancellationToken) =>
        await session.FindOpenBreachAsync(breach, cancellationToken) is { } open
            ?
            [
                .. (await ListAsync(session, breach, cancellationToken))
                    .Where(node => node.Kind == kind && node.IsOpenIn(open))
                    .Select(node => new OpenNode(node, open))
            ]
            : [];

    /// <returns>Those of the characters that are Active and registered for the current game day.</returns>
    private async Task<IReadOnlyDictionary<Guid, CharacterDocument>> LoadPresentAsync(IQuerySession session,
        Guid[] characterIds, CancellationToken cancellationToken)
    {
        if (characterIds.Length == 0)
        {
            return new Dictionary<Guid, CharacterDocument>();
        }

        var registeredIds = await SignInCandidates.LoadRegisteredCharacterIdsAsync(
            session, gameDayClock.Current().Date, cancellationToken);
        return (await session.LoadManyAsync<CharacterDocument>(cancellationToken, characterIds))
            .Where(character => character is { Status: CharacterStatus.Active, IsArchived: false }
                                && registeredIds.Contains(character.Id))
            .ToDictionary(character => character.Id);
    }
}
