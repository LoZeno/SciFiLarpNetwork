using Marten;
using SciFiLarpNetwork.Backend.Application.GameSettings;
using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Infrastructure.Breaches.BreachDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Networks.NetworkDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Breaches;

internal sealed class PlantingStateReader(
    ICharacterGameFlagService gameFlags,
    IGameSettingsService<HackingSettings> hackingSettings)
{
    /// <returns><see langword="null"/> when the network is gone.</returns>
    public async Task<PlantingState?> ReadAsync(IQuerySession session, BreachDocument open, CancellationToken cancellationToken) =>
        await session.LoadAsync<NetworkDocument>(open.NetworkId, cancellationToken) is { } network
            ? new PlantingState(network.Name, network.ProtectionLevel, open.Planting,
                await gameFlags.GetLevelWithAccessAsync(open.CharacterId, GameFlag.ImprovesHacking, cancellationToken),
                (await hackingSettings.GetAsync(cancellationToken)).Values)
            : null;
}
