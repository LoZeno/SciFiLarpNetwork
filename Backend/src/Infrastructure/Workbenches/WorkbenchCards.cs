using Marten;
using SciFiLarpNetwork.Backend.Application.Workbenches;
using SciFiLarpNetwork.Backend.Domain.Copies;
using SciFiLarpNetwork.Backend.Domain.Substances;
using SciFiLarpNetwork.Backend.Domain.Workbenches;
using SciFiLarpNetwork.Backend.Infrastructure.Copies;
using SciFiLarpNetwork.Backend.Infrastructure.Substances.SubstanceDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Workbenches;

/// <summary>
/// The input cards of a mix, always resolved from the copies the server printed, so a client cannot make up an input.
/// </summary>
internal static class WorkbenchCards
{
    extension(IQuerySession session)
    {
        /// <summary>
        /// Reads the cards of a mix. Archived inputs and cards past their expiry date still work.
        /// </summary>
        /// <returns>The mixed inputs, one for each card; or why the mix is refused, with the used-up cards.</returns>
        public async Task<(IReadOnlyList<Guid> SubjectIds, WorkbenchAttemptAnswer? Refusal)> ReadMixAsync(
            IReadOnlyList<Guid> cardIds,
            CancellationToken cancellationToken)
        {
            if (cardIds.Count is 0 or > WorkbenchRules.MaximumCards)
            {
                return Refused(WorkbenchAnswerOutcome.InvalidCardCount);
            }

            if (cardIds.Distinct().Count() != cardIds.Count)
            {
                return Refused(WorkbenchAnswerOutcome.CardAlreadyOnBench);
            }

            var copies = (await session.LoadManyAsync<CopyDocument>(cancellationToken, [.. cardIds]))
                .ToDictionary(copy => copy.Id);
            if (copies.Count != cardIds.Count)
            {
                return Refused(WorkbenchAnswerOutcome.CodeNotRecognized);
            }

            Guid[] subjectIds = [.. cardIds.Select(id => copies[id].SubjectId)];
            if (copies.Values.Any(copy => copy.Kind != CopySubjectKind.Substance)
                || !await session.AreIngredientsAsync([.. subjectIds.Distinct()], cancellationToken))
            {
                return Refused(WorkbenchAnswerOutcome.WrongCardKind);
            }

            Guid[] usedUp = [.. cardIds.Where(id => !copies[id].IsActive)];
            return usedUp.Length > 0 ? ([], WorkbenchAttemptAnswer.UsedUp(usedUp)) : (subjectIds, null);
        }

        /// <summary>Matches the mix against the recipes in force now. Archived products match nothing.</summary>
        /// <param name="subjectIds">The mixed inputs, one for each card.</param>
        public async Task<WorkbenchMix> MatchAsync(
            WorkbenchDefinition workbench,
            IReadOnlyList<Guid> subjectIds,
            int characterLevel,
            CancellationToken cancellationToken)
        {
            SubstanceIngredient[] mix =
                [.. subjectIds.CountBy(id => id).Select(input => new SubstanceIngredient(input.Key, input.Value))];
            var recipeKey = SubstanceRecipes.Key(Guid.Empty, mix);
            var product = await session.Query<SubstanceDocument>()
                .FirstOrDefaultAsync(substance => substance.RecipeKey == recipeKey, cancellationToken);
            return product is null || product.IsArchived || !workbench.MadeRoles.Contains(product.Role)
                ? WorkbenchMix.Nothing
                : new WorkbenchMix(
                    product.RecipeLevel > characterLevel ? WorkbenchMatch.BeyondSkill : WorkbenchMatch.Product,
                    CopySubjectKind.Substance,
                    product.Id,
                    product.RecipeLevel);
        }

        private async Task<bool> AreIngredientsAsync(Guid[] substanceIds, CancellationToken cancellationToken) =>
            (await session.LoadManyAsync<SubstanceDocument>(cancellationToken, substanceIds))
            .All(substance => substance.Role == SubstanceRole.Ingredient);
    }

    private static (IReadOnlyList<Guid>, WorkbenchAttemptAnswer?) Refused(WorkbenchAnswerOutcome outcome) =>
        ([], WorkbenchAttemptAnswer.Refused(outcome));
}
