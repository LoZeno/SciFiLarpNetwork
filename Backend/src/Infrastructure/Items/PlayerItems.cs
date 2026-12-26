using Marten;
using SciFiLarpNetwork.Backend.Application.Items;
using SciFiLarpNetwork.Backend.Infrastructure.Items.ItemDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Items;

/// <summary>Turns item documents into what players may know of them.</summary>
internal static class PlayerItems
{
    extension(IQuerySession session)
    {
        /// <param name="isUsedUp">Whether the card the player holds is deactivated.</param>
        public async Task<IdentifiedItem> DescribeForPlayersAsync(ItemDocument item, bool isUsedUp,
            CancellationToken cancellationToken)
        {
            var type = await session.LoadAsync<ItemTypeDocument>(item.ItemTypeId, cancellationToken)
                       ?? throw new InvalidOperationException($"Item {item.Id} names the missing item type {item.ItemTypeId}.");
            return new IdentifiedItem(
                item.Name, type.Name, item.Description, item.Effect, item.Charges, item.ExpiresOn, item.ImageId, isUsedUp);
        }
    }
}
