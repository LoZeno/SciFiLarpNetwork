using Marten;
using SciFiLarpNetwork.Backend.Application.Copies;
using SciFiLarpNetwork.Backend.Domain.CardIdentifications;
using SciFiLarpNetwork.Backend.Domain.Copies;
using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Infrastructure.Items;
using SciFiLarpNetwork.Backend.Infrastructure.Items.ItemDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.CardIdentifications;

/// <summary>Item cards, which every character can identify (WEBFORM-19).</summary>
internal sealed class IdentifiableItemCards : IIdentifiableCards
{
    public CopySubjectKind Kind => CopySubjectKind.Item;

    public int WaitSeconds(WaitTimes waitTimes) => waitTimes.ItemIdentificationSeconds;

    public async Task<IdentifiedCard?> ReadAsync(IQuerySession session, CopyReference copy, Guid characterId,
        CancellationToken cancellationToken)
    {
        var item = await session.LoadAsync<ItemDocument>(copy.SubjectId, cancellationToken)
                   ?? throw new InvalidOperationException($"Copy {copy.CopyId} names the missing item {copy.SubjectId}.");
        return new IdentifiedCard(
            Item: await session.DescribeForPlayersAsync(item, isUsedUp: !copy.IsActive, cancellationToken));
    }
}
