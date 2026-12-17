using SciFiLarpNetwork.Backend.Domain.Skills;

namespace SciFiLarpNetwork.Backend.Application.Players;

/// <summary>What a character's skills let it do (MANAGER-02).</summary>
public interface ICharacterGameFlagService
{
    /// <returns>The flags of every skill the character owns: bought, baseline from its species, and archived after it
    /// got them. An improvement flag is returned even when the character lacks the matching access flag, so read it
    /// only together with that flag; features never need one. Empty for an unknown character.</returns>
    Task<IReadOnlySet<GameFlag>> GetGameFlagsAsync(Guid characterId, CancellationToken cancellationToken = default);
}
