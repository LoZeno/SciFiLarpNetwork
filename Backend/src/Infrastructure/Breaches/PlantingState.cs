using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Domain.News;
using SciFiLarpNetwork.Backend.Infrastructure.Breaches.BreachDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Breaches;

/// <summary>What planting a story in a breached network depends on, as it is now.</summary>
/// <param name="Unused">The won challenge the hacker can still plant a story with.</param>
/// <param name="HackerLevel">The level from skills alone: plugs never count.</param>
internal sealed record PlantingState(
    string NetworkName,
    int NetworkLevel,
    WonPlanting? Unused,
    int? HackerLevel,
    HackingSettings Settings)
{
    /// <summary>A challenge already won keeps its worth when the hacker's level or the setting changes afterwards.</summary>
    public bool IsOffered => Unused is not null || PlantingRules.MayPlant(HackerLevel, Settings);

    public int Bonus => PlantingRules.Bonus(NetworkLevel, Settings);

    public int Difficulty => PlantingRules.Difficulty(NetworkLevel, Settings);
}
