using SciFiLarpNetwork.Backend.Domain.Skills;

namespace SciFiLarpNetwork.Backend.Application.Players;

/// <summary>What a character's skills let it do (MANAGER-02).</summary>
public interface ICharacterGameFlagService
{
    /// <returns>The flags of every skill the character owns: bought, baseline from its species, and archived after it
    /// got them; and the access flags of the features open to everyone (SPEC-55). An improvement flag is returned
    /// only with its access flag, owned or waived. Empty for an unknown character.</returns>
    Task<IReadOnlySet<GameFlag>> GetGameFlagsAsync(Guid characterId, CancellationToken cancellationToken = default);
}
