using Marten;
using Marten.Pagination;
using SciFiLarpNetwork.Backend.Application.Workbenches;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;
using SciFiLarpNetwork.Backend.Infrastructure.Workbenches.WorkbenchDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Workbenches;

/// <summary>A product is still to collect while it has an open pickup code.</summary>
internal sealed class CharacterProductService(AttributedSessionFactory sessions) : ICharacterProductService
{
    public async Task<CharacterProductPage> GetProductsAsync(Guid characterId, bool includeAll, int pageNumber,
        CancellationToken cancellationToken = default)
    {
        await using var session = sessions.QuerySession();
        var products = session.Query<WorkbenchProductDocument>().Where(product => product.CharacterId == characterId);
        if (!includeAll)
        {
            products = products.Where(product => product.OpenPickupCode != null);
        }

        var page = await products
            .OrderByDescending(product => product.MadeAtUtc)
            .ThenBy(product => product.Id)
            .ToPagedListAsync(pageNumber, CharacterProductPage.PageSize, cancellationToken);
        var names = await session.LoadProductNamesAsync([.. page], cancellationToken);
        return new CharacterProductPage(
            [
                .. page.Select(product => new CharacterProduct(names[product.SubjectId], product.Workbench,
                    product.PickupCode, product.State, product.MadeAtUtc))
            ],
            (int)page.PageNumber,
            Math.Max(1, (int)page.PageCount),
            page.TotalItemCount);
    }

    public async Task<bool> HasProductToCollectAsync(Guid characterId, CancellationToken cancellationToken = default)
    {
        await using var session = sessions.QuerySession();
        return await session.Query<WorkbenchProductDocument>()
            .AnyAsync(product => product.CharacterId == characterId && product.OpenPickupCode != null, cancellationToken);
    }
}
