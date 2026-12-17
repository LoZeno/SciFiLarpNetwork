using Marten;
using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;
using SciFiLarpNetwork.Backend.Infrastructure.Players.PlayerDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Skills.SkillDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Players;

internal sealed class CharacterGameFlagService(AttributedSessionFactory sessions) : ICharacterGameFlagService
{
    public async Task<IReadOnlySet<GameFlag>> GetGameFlagsAsync(
        Guid characterId,
        CancellationToken cancellationToken = default)
    {
        await using var query = sessions.QuerySession();
        var character = await query.LoadAsync<CharacterDocument>(characterId, cancellationToken);
        Guid[] skillIds = character is null ? [] : [.. CharacterSkillCatalog.StateOf(character).OwnedSkillIds];
        var skills = skillIds.Length == 0
            ? []
            : await query.LoadManyAsync<SkillDocument>(cancellationToken, skillIds);
        return skills.SelectMany(skill => skill.GameFlags).ToHashSet();
    }
}
