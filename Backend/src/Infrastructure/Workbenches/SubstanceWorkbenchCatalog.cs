using Marten;
using SciFiLarpNetwork.Backend.Application.Workbenches;
using SciFiLarpNetwork.Backend.Domain.Copies;
using SciFiLarpNetwork.Backend.Domain.Substances;
using SciFiLarpNetwork.Backend.Domain.Workbenches;
using SciFiLarpNetwork.Backend.Infrastructure.Substances;
using SciFiLarpNetwork.Backend.Infrastructure.Substances.SubstanceDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Workbenches;

/// <summary>Only ingredients go on a bench, and each lab makes the substances of its own roles.</summary>
internal sealed class SubstanceWorkbenchCatalog : IWorkbenchCatalog
{
    public async Task<IReadOnlyDictionary<Guid, string>> LoadInputNamesAsync(IQuerySession session,
        IReadOnlyList<Guid> subjectIds, CancellationToken cancellationToken) =>
        (await session.LoadManyAsync<SubstanceDocument>(cancellationToken, [.. subjectIds]))
        .Where(substance => substance.Role == SubstanceRole.Ingredient)
        .ToDictionary(substance => substance.Id, substance => substance.Name);

    public async Task<WorkbenchMix> MatchAsync(IQuerySession session, WorkbenchDefinition workbench,
        IReadOnlyList<Guid> subjectIds, int characterLevel, CancellationToken cancellationToken)
    {
        SubstanceIngredient[] mix =
            [.. subjectIds.CountBy(id => id).Select(input => new SubstanceIngredient(input.Key, input.Value))];
        var recipeKey = SubstanceRecipes.Key(Guid.Empty, mix);
        var product = await session.Query<SubstanceDocument>()
            .FirstOrDefaultAsync(substance => substance.RecipeKey == recipeKey, cancellationToken);
        return product is null || product.IsArchived || !workbench.MadeRoles.Contains(product.Role)
            ? WorkbenchMix.Nothing
            : WorkbenchMix.Of(CopySubjectKind.Substance, product.Id, product.RecipeLevel, characterLevel);
    }

    public async Task<bool> CanStillBeMadeAsync(IDocumentSession session, Guid subjectId, CancellationToken cancellationToken)
    {
        var product = await session.Events.FetchForWriting<SubstanceDocument>(subjectId, cancellationToken);
        product.AlwaysEnforceConsistency = true;
        return product.Aggregate is { IsArchived: false };
    }

    public async Task<MadeProduct> DescribeAsync(IQuerySession session, string pickupCode, Guid subjectId,
        CancellationToken cancellationToken)
    {
        var substance = await session.LoadAsync<SubstanceDocument>(subjectId, cancellationToken)
                        ?? throw new InvalidOperationException($"The made substance {subjectId} is missing.");
        return MadeProduct.Of(pickupCode, await session.DescribeForPlayersAsync(substance, isUsedUp: false, cancellationToken));
    }

    public async Task<IReadOnlyDictionary<Guid, string>> LoadNamesAsync(IQuerySession session,
        IReadOnlyList<Guid> subjectIds, CancellationToken cancellationToken) =>
        (await session.LoadManyAsync<SubstanceDocument>(cancellationToken, [.. subjectIds]))
        .ToDictionary(substance => substance.Id, substance => substance.Name);
}
