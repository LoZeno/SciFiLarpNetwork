using SciFiLarpNetwork.Backend.Domain.Skills;

namespace SciFiLarpNetwork.Backend.Application.Players;

/// <summary>What a character's skills let it do (MANAGER-02).</summary>
public interface ICharacterGameFlagService
{
    /// <returns>The flags of every skill the character owns: bought, baseline from its species, and archived after it
    /// got them; and the access flags of the features open to everyone (SPEC-55). An improvement flag is returned
    /// only with its access flag, owned or waived. Empty for an unknown character.</returns>
    Task<IReadOnlySet<GameFlag>> GetGameFlagsAsync(Guid characterId, CancellationToken cancellationToken = default);

    /// <param name="improvementFlag">The flag that raises the level; it counts by the same rule as above.</param>
    /// <returns>The character's level: 1 for each time it has a skill with the flag. 0 when the flag does not
    /// count.</returns>
    Task<int> GetLevelAsync(Guid characterId, GameFlag improvementFlag, CancellationToken cancellationToken = default);

    /// <summary>
    /// The hacking or cybersecurity level of a character (SPEC-26, WEBFORM-22), which starts at 1 with access alone.
    /// </summary>
    /// <returns>1 plus 1 for each time the character has a skill with the improvement flag; <see langword="null"/>
    /// without its access flag, whatever the character improves.</returns>
    Task<int?> GetLevelWithAccessAsync(Guid characterId, GameFlag improvementFlag, CancellationToken cancellationToken = default);

    /// <summary>The same level for many characters, in as many round trips as for one.</summary>
    /// <returns>The level of each character that has the access flag; the others are left out.</returns>
    Task<IReadOnlyDictionary<Guid, int>> GetLevelsWithAccessAsync(IReadOnlyCollection<Guid> characterIds,
        GameFlag improvementFlag, CancellationToken cancellationToken = default);
}
