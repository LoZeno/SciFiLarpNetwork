using Marten;
using SciFiLarpNetwork.Backend.Application.Workbenches;
using SciFiLarpNetwork.Backend.Domain.Copies;
using SciFiLarpNetwork.Backend.Domain.Items;
using SciFiLarpNetwork.Backend.Domain.Workbenches;
using SciFiLarpNetwork.Backend.Infrastructure.Items;
using SciFiLarpNetwork.Backend.Infrastructure.Items.ItemDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Workbenches;

/// <summary>Every item goes on a bench, because an item with components can be a component itself.</summary>
internal sealed class ItemWorkbenchCatalog : IWorkbenchCatalog
{
    public Task<IReadOnlyDictionary<Guid, string>> LoadInputNamesAsync(IQuerySession session,
        IReadOnlyList<Guid> subjectIds, CancellationToken cancellationToken) =>
        LoadNamesAsync(session, subjectIds, cancellationToken);

    public async Task<WorkbenchMix> MatchAsync(IQuerySession session, WorkbenchDefinition workbench,
        IReadOnlyList<Guid> subjectIds, int characterLevel, CancellationToken cancellationToken)
    {
        ItemComponent[] mix = [.. subjectIds.CountBy(id => id).Select(input => new ItemComponent(input.Key, input.Value))];
        var recipeKey = ItemRecipes.Key(Guid.Empty, mix);
        var product = await session.Query<ItemDocument>()
            .FirstOrDefaultAsync(item => item.RecipeKey == recipeKey, cancellationToken);
        return product is null || product.IsArchived
            ? WorkbenchMix.Nothing
            : WorkbenchMix.Of(CopySubjectKind.Item, product.Id, product.RecipeLevel, characterLevel, product.MakesEmptyDatapad);
    }

    public async Task<bool> CanStillBeMadeAsync(IDocumentSession session, Guid subjectId, CancellationToken cancellationToken)
    {
        var product = await session.Events.FetchForWriting<ItemDocument>(subjectId, cancellationToken);
        product.AlwaysEnforceConsistency = true;
        return product.Aggregate is { IsArchived: false };
    }

    public async Task<MadeProduct> DescribeAsync(IQuerySession session, string pickupCode, Guid subjectId,
        CancellationToken cancellationToken)
    {
        var item = await session.LoadAsync<ItemDocument>(subjectId, cancellationToken)
                   ?? throw new InvalidOperationException($"The made item {subjectId} is missing.");
        return MadeProduct.Of(pickupCode, await session.DescribeForPlayersAsync(item, isUsedUp: false, cancellationToken));
    }

    public async Task<IReadOnlyDictionary<Guid, string>> LoadNamesAsync(IQuerySession session,
        IReadOnlyList<Guid> subjectIds, CancellationToken cancellationToken) =>
        (await session.LoadManyAsync<ItemDocument>(cancellationToken, [.. subjectIds]))
        .ToDictionary(item => item.Id, item => item.Name);
}
