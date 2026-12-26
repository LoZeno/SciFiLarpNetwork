using Marten;
using SciFiLarpNetwork.Backend.Application.Substances;
using SciFiLarpNetwork.Backend.Infrastructure.Substances.SubstanceDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Substances;

/// <summary>Turns substance documents into summaries, with the current names of their ingredients.</summary>
internal static class SubstanceSummaries
{
    extension(IQuerySession session)
    {
        public async Task<SubstanceSummary> SummarizeAsync(SubstanceDocument substance, CancellationToken cancellationToken) =>
            (await session.SummarizeAsync([substance], cancellationToken))[0];

        public async Task<IReadOnlyList<SubstanceSummary>> SummarizeAsync(IReadOnlyList<SubstanceDocument> substances,
            CancellationToken cancellationToken)
        {
            Guid[] ingredientIds =
                [.. substances.SelectMany(substance => substance.Ingredients).Select(ingredient => ingredient.SubstanceId).Distinct()];
            var ingredients = ingredientIds.Length == 0
                ? new Dictionary<Guid, SubstanceDocument>()
                : (await session.LoadManyAsync<SubstanceDocument>(cancellationToken, ingredientIds))
                    .ToDictionary(substance => substance.Id);
            return [.. substances.Select(substance => ToSummary(substance, ingredients))];
        }
    }

    private static SubstanceSummary ToSummary(SubstanceDocument substance, IReadOnlyDictionary<Guid, SubstanceDocument> ingredients) =>
        new(
            substance.Id,
            substance.Name,
            substance.SubstanceTypeId,
            substance.Role,
            substance.RarityId,
            substance.Description,
            substance.Effect,
            substance.Cost,
            substance.ExpiresOn,
            substance.UseMode,
            substance.Efficacy,
            substance.RecipeLevel,
            substance.ImageId,
            [
                .. substance.Ingredients
                    .Select(ingredient => ingredients.TryGetValue(ingredient.SubstanceId, out var known)
                        ? new SubstanceIngredientSummary(ingredient.SubstanceId, known.Name, ingredient.Quantity, known.IsArchived)
                        : new SubstanceIngredientSummary(ingredient.SubstanceId, string.Empty, ingredient.Quantity, IsArchived: false))
                    .OrderBy(ingredient => ingredient.Name, StringComparer.CurrentCultureIgnoreCase)
            ],
            substance.IsArchived,
            substance.Version);
}
