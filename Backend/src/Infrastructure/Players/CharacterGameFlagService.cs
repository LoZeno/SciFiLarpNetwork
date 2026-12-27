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
        CancellationToken cancellationToken = default)
    {
        var accessFlag = improvementFlag.AccessFlag
            ?? throw new ArgumentOutOfRangeException(nameof(improvementFlag), improvementFlag, "The flag improves nothing.");
        var character = await LoadAsync(characterId, cancellationToken);
        return character.Counting.Contains(accessFlag) ? 1 + ImprovementsOf(character, improvementFlag) : null;
    }

    private static int ImprovementsOf(FlaggedCharacter character, GameFlag improvementFlag) =>
        character.State is { } state && character.Counting.Contains(improvementFlag)
            ? CharacterSkillRules.CountSkills(state, skillId =>
                character.Skills.TryGetValue(skillId, out var skill) && skill.GameFlags.Contains(improvementFlag))
            : 0;

    private async Task<FlaggedCharacter> LoadAsync(Guid characterId, CancellationToken cancellationToken)
    {
        await using var query = sessions.QuerySession();
        var character = await query.LoadAsync<CharacterDocument>(characterId, cancellationToken);
        if (character is null)
        {
            return new FlaggedCharacter(new HashSet<GameFlag>(), null, new Dictionary<Guid, SkillDocument>());
        }

        var open = await query.LoadAsync<OpenToEveryoneDocument>(OpenToEveryoneDocument.StreamId, cancellationToken);
        var state = CharacterSkillCatalog.StateOf(character);
        Guid[] skillIds = [.. state.OwnedSkillIds];
        var skills = skillIds.Length == 0
            ? []
            : await query.LoadManyAsync<SkillDocument>(cancellationToken, skillIds);
        var counting = CountingGameFlags.Of(
            skills.SelectMany(skill => skill.GameFlags),
            (open?.Values ?? OpenToEveryone.Default).WaivedAccessFlags());
        return new FlaggedCharacter(counting, state, skills.ToDictionary(skill => skill.Id));
    }

    /// <param name="Counting">The flags with an effect.</param>
    /// <param name="State"><see langword="null"/> for an unknown character.</param>
    private sealed record FlaggedCharacter(
        IReadOnlySet<GameFlag> Counting,
        CharacterSkillState? State,
        IReadOnlyDictionary<Guid, SkillDocument> Skills);
}
