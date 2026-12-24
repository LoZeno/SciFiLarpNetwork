using Marten;
using SciFiLarpNetwork.Backend.Application.Players;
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
        CancellationToken cancellationToken = default)
    {
        await using var query = sessions.QuerySession();
        var character = await query.LoadAsync<CharacterDocument>(characterId, cancellationToken);
        if (character is null)
        {
            return new HashSet<GameFlag>();
        }

        var open = await query.LoadAsync<OpenToEveryoneDocument>(OpenToEveryoneDocument.StreamId, cancellationToken);
        Guid[] skillIds = [.. CharacterSkillCatalog.StateOf(character).OwnedSkillIds];
        var skills = skillIds.Length == 0
            ? []
            : await query.LoadManyAsync<SkillDocument>(cancellationToken, skillIds);
        return CountingGameFlags.Of(
            skills.SelectMany(skill => skill.GameFlags),
            (open?.Values ?? OpenToEveryone.Default).WaivedAccessFlags());
    }
}
