using Marten;
using SciFiLarpNetwork.Backend.Application.Breaches;
using SciFiLarpNetwork.Backend.Application.NetworkSignIn;
using SciFiLarpNetwork.Backend.Domain.Breaches;
using SciFiLarpNetwork.Backend.Domain.Inboxes;
using SciFiLarpNetwork.Backend.Domain.Characters;
using SciFiLarpNetwork.Backend.Infrastructure.Inboxes.InboxDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Networks;
using SciFiLarpNetwork.Backend.Infrastructure.Networks.NetworkDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.NetworkSignIn;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;
using SciFiLarpNetwork.Backend.Infrastructure.Players;
using SciFiLarpNetwork.Backend.Infrastructure.Players.PlayerDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Storages.StorageDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Breaches;

internal sealed class BreachNodeService(AttributedSessionFactory sessions, IGameDayClock gameDayClock) : IBreachNodeService
{
    public async Task<IReadOnlyList<BreachNode>> ListAsync(OpenBreach breach, CancellationToken cancellationToken = default)
    {
        await using var session = sessions.QuerySession();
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
            .Select(storage => new StorageKeys(storage.StorageId, storage.CharacterId, storage.NetworkId))
            .ToListAsync(cancellationToken);
        var present = await LoadPresentAsync(session,
            [.. inboxes.Select(inbox => inbox.CharacterId).Union(storages.Select(storage => storage.CharacterId))],
            cancellationToken);
        var defaultNetworkId = await session.LoadDefaultNetworkIdAsync(cancellationToken);
        var inboxNames = inboxes.ToDictionary(inbox => inbox.CharacterId, inbox => inbox.Name);
        var inboxNodes = inboxes
            .Where(inbox => present.ContainsKey(inbox.CharacterId))
            .Select(inbox => new BreachNode(inbox.Id, BreachNodeKind.Inbox, InboxAddresses.Format(inbox.Name, network.Code)));
        var storageNodes = storages
            .Where(storage => present.TryGetValue(storage.CharacterId, out var character)
                              && new CharacterNetworkSet(character.NetworkIds, character.HasDefaultNetwork)
                                  .Held(defaultNetworkId).Contains(network.Id))
            .Select(storage => new BreachNode(storage.StorageId, BreachNodeKind.Storage, InboxAddresses.Format(
                inboxNames.GetValueOrDefault(storage.CharacterId) ?? storage.StorageId.ToString("D"), network.Code)));
        return
        [
            .. inboxNodes.Concat(storageNodes)
                .OrderBy(node => node.Label, StringComparer.OrdinalIgnoreCase)
                .ThenBy(node => node.Kind)
        ];
    }

    public async Task<BreachNode?> FindAsync(OpenBreach breach, BreachNodeKind kind, Guid nodeId,
        CancellationToken cancellationToken = default) =>
        (await ListAsync(breach, cancellationToken)).FirstOrDefault(node => node.Kind == kind && node.NodeId == nodeId);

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
