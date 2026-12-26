using SciFiLarpNetwork.Backend.Application.Items;
using SciFiLarpNetwork.Backend.Domain.Copies;
using SciFiLarpNetwork.Backend.Infrastructure.Copies;
using SciFiLarpNetwork.Backend.Infrastructure.Items.ItemDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

namespace SciFiLarpNetwork.Backend.Infrastructure.Items;

internal sealed class ItemIdentificationService(AttributedSessionFactory sessions, ScannedCards cards) : IItemIdentificationService
{
    public async Task<ItemIdentificationResult> IdentifyAsync(string? code, CancellationToken cancellationToken = default)
    {
        var card = await cards.FindAsync(code, cancellationToken);
        if (card.Copy is not { Kind: CopySubjectKind.Item } copy)
        {
            return new ItemIdentificationResult(
                card.IsKnown ? ItemIdentificationOutcome.NotAnItem : ItemIdentificationOutcome.CodeNotRecognized, null);
        }

        await using var query = sessions.QuerySession();
        var item = await query.LoadAsync<ItemDocument>(copy.SubjectId, cancellationToken)
                   ?? throw new InvalidOperationException($"Copy {copy.CopyId} names the missing item {copy.SubjectId}.");
        return new ItemIdentificationResult(
            ItemIdentificationOutcome.Succeeded,
            await query.DescribeForPlayersAsync(item, isUsedUp: !copy.IsActive, cancellationToken));
    }
}
