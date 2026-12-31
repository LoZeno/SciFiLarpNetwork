using Marten;
using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Domain.CharacterSkills;
using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Infrastructure.GameSettings.GameSettingsDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;
using SciFiLarpNetwork.Backend.Infrastructure.Players.PlayerDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Skills.SkillDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Players;

internal sealed class CharacterGameFlagService(AttributedSessionFactory sessions) : ICharacterGameFlagService
{
    public async Task<IReadOnlySet<GameFlag>> GetGameFlagsAsync(
        Guid characterId,
        CancellationToken cancellationToken = default) =>
        (await LoadAsync(characterId, cancellationToken)).Counting;

    public async Task<int> GetLevelAsync(
        Guid characterId,
        GameFlag improvementFlag,
        CancellationToken cancellationToken = default)
    {
        var character = await LoadAsync(characterId, cancellationToken);
        return ImprovementsOf(character, improvementFlag);
    }

    public async Task<int?> GetLevelWithAccessAsync(
        Guid characterId,
        GameFlag improvementFlag,
        CancellationToken cancellationToken = default) =>
        (await GetLevelsWithAccessAsync([characterId], improvementFlag, cancellationToken))
        .TryGetValue(characterId, out var level)
            ? level
            : null;

    public async Task<IReadOnlyDictionary<Guid, int>> GetLevelsWithAccessAsync(
        IReadOnlyCollection<Guid> characterIds,
        GameFlag improvementFlag,
        CancellationToken cancellationToken = default)
    {
        var accessFlag = improvementFlag.AccessFlag
            ?? throw new ArgumentOutOfRangeException(nameof(improvementFlag), improvementFlag, "The flag improves nothing.");
        return (await LoadManyAsync(characterIds, cancellationToken))
            .Where(character => character.Value.Counting.Contains(accessFlag))
            .ToDictionary(character => character.Key, character => 1 + ImprovementsOf(character.Value, improvementFlag));
    }

    private static int ImprovementsOf(FlaggedCharacter character, GameFlag improvementFlag) =>
        character.State is { } state && character.Counting.Contains(improvementFlag)
            ? CharacterSkillRules.CountSkills(state, skillId =>
                character.Skills.TryGetValue(skillId, out var skill) && skill.GameFlags.Contains(improvementFlag))
            : 0;

    private async Task<FlaggedCharacter> LoadAsync(Guid characterId, CancellationToken cancellationToken) =>
        (await LoadManyAsync([characterId], cancellationToken)).GetValueOrDefault(characterId)
        ?? new FlaggedCharacter(new HashSet<GameFlag>(), null, new Dictionary<Guid, SkillDocument>());

    /// <returns>The characters that exist, by their identifiers.</returns>
    private async Task<IReadOnlyDictionary<Guid, FlaggedCharacter>> LoadManyAsync(
        IReadOnlyCollection<Guid> characterIds,
        CancellationToken cancellationToken)
    {
        await using var query = sessions.QuerySession();
        var states = (await query.LoadManyAsync<CharacterDocument>(cancellationToken, [.. characterIds]))
            .ToDictionary(character => character.Id, CharacterSkillCatalog.StateOf);
        if (states.Count == 0)
        {
            return new Dictionary<Guid, FlaggedCharacter>();
        }

        var open = await query.LoadAsync<OpenToEveryoneDocument>(OpenToEveryoneDocument.StreamId, cancellationToken);
        var waived = (open?.Values ?? OpenToEveryone.Default).WaivedAccessFlags();
        Guid[] skillIds = [.. states.Values.SelectMany(state => state.OwnedSkillIds).Distinct()];
        var skills = (skillIds.Length == 0
                ? []
                : await query.LoadManyAsync<SkillDocument>(cancellationToken, skillIds))
            .ToDictionary(skill => skill.Id);
        return states.ToDictionary(
            character => character.Key,
            character => new FlaggedCharacter(
                CountingGameFlags.Of(
                    character.Value.OwnedSkillIds.Where(skills.ContainsKey).SelectMany(skillId => skills[skillId].GameFlags),
                    waived),
                character.Value,
                skills));
    }

    /// <param name="Counting">The flags with an effect.</param>
    /// <param name="State"><see langword="null"/> for an unknown character.</param>
    /// <param name="Skills">At least the skills the character owns.</param>
    private sealed record FlaggedCharacter(
        IReadOnlySet<GameFlag> Counting,
        CharacterSkillState? State,
        IReadOnlyDictionary<Guid, SkillDocument> Skills);
}
