using Marten;
using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Infrastructure.Inboxes.InboxDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

namespace SciFiLarpNetwork.Backend.Infrastructure.Players;

internal sealed class CharacterInboxService(AttributedSessionFactory sessions) : ICharacterInboxService
{
    public async Task<string?> FindOpenInboxNameAsync(
        Guid characterId,
        Guid networkId,
        CancellationToken cancellationToken = default)
    {
        await using var query = sessions.QuerySession();
        var inbox = await query.Query<InboxDocument>()
            .Where(document => document.CharacterId == characterId && document.NetworkId == networkId && document.IsOpen)
            .FirstOrDefaultAsync(cancellationToken);
        return inbox?.Name;
    }
}
