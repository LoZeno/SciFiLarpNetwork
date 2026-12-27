using Marten;
using SciFiLarpNetwork.Backend.Application.HackingPlugs;
using SciFiLarpNetwork.Backend.Infrastructure.HackingPlugs.HackingPlugDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;
using SciFiLarpNetwork.Backend.Infrastructure.Players.PlayerDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.HackingPlugs;

internal sealed class HackingPlugHistory(AttributedSessionFactory sessions) : IHackingPlugHistory
{
    public async Task<PlugUsePage?> GetUsesAsync(Guid plugId, int pageNumber, CancellationToken cancellationToken = default)
    {
        await using var query = sessions.QuerySession();
        if (await query.LoadAsync<HackingPlugDocument>(plugId, cancellationToken) is null)
        {
            return null;
        }

        var page = await query.Query<HackingPlugUseDocument>()
            .Where(use => use.PlugId == plugId)
            .OrderByDescending(use => use.UsedAtUtc)
            .ThenBy(use => use.Id)
            .ToExistingPageAsync(pageNumber, PlugUsePage.PageSize, cancellationToken);
        Guid[] characterIds = [.. page.Select(use => use.CharacterId).Distinct()];
        var names = (await query.LoadManyAsync<CharacterDocument>(cancellationToken, characterIds))
            .ToDictionary(character => character.Id, character => character.Name);
        return new PlugUsePage(
            [
                .. page.Select(use => new PlugUseSummary(use.UsedAtUtc, use.CharacterId,
                    names.GetValueOrDefault(use.CharacterId, string.Empty), use.Target, use.ChallengeId, use.Kind))
            ],
            (int)page.PageNumber,
            Math.Max(1, (int)page.PageCount),
            page.TotalItemCount);
    }
}
