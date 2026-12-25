using JasperFx.Events;
using Marten;
using Marten.Pagination;
using SciFiLarpNetwork.Backend.Application.Substances;
using SciFiLarpNetwork.Backend.Domain.Events.SubstanceEvents;
using SciFiLarpNetwork.Backend.Domain.Items;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Domain.Substances;
using SciFiLarpNetwork.Backend.Infrastructure.Items;
using SciFiLarpNetwork.Backend.Infrastructure.Items.ItemDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;
using SciFiLarpNetwork.Backend.Infrastructure.Substances.SubstanceDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Substances;

/// <summary>
/// Substance commands follow Marten's command handler workflow: one session, <c>FetchForWriting</c> on every stream the
/// decision depends on, and one <c>SaveChangesAsync</c>. Streams that are read but not appended to (the type, the
/// rarity, the ingredients) are marked <c>AlwaysEnforceConsistency</c>, so a change committed to them first rejects the
/// commit. Ingredients have no recipe and keep their role, so a recipe can never make a substance contain itself and
/// needs no composition lock. Unique indexes on the normalized name and on the recipe key reject a concurrent command
/// that claimed the same name or recipe.
/// </summary>
internal sealed class SubstanceService(AttributedSessionFactory sessions, TimeProvider timeProvider) : ISubstanceService
{
    public async Task<SubstancePage> GetSubstancesAsync(SubstanceQuery query, CancellationToken cancellationToken = default)
    {
        await using var session = sessions.QuerySession();
        IQueryable<SubstanceDocument> substances = session.Query<SubstanceDocument>();
        if (!query.IncludeArchived)
        {
            substances = substances.Where(substance => !substance.IsArchived);
        }

        if (query.SubstanceTypeId is { } substanceTypeId)
        {
            substances = substances.Where(substance => substance.SubstanceTypeId == substanceTypeId);
        }

        if (query.Role is { } role)
        {
            substances = substances.Where(substance => substance.Role == role);
        }

        if (ItemSearch.Normalize(query.Search) is { } search)
        {
            substances = substances.Where(substance => substance.SearchText.Contains(search));
        }

        var page = await substances
            .OrderBy(substance => substance.NormalizedName)
            .ThenBy(substance => substance.Id)
            .ToPagedListAsync(query.PageNumber, SubstanceQuery.PageSize, cancellationToken);
        return new SubstancePage(
            await session.SummarizeAsync([.. page], cancellationToken),
            (int)page.PageNumber,
            Math.Max(1, (int)page.PageCount),
            page.TotalItemCount);
    }

    public async Task<SubstanceSummary?> GetSubstanceAsync(Guid substanceId, CancellationToken cancellationToken = default)
    {
        await using var session = sessions.QuerySession();
        return await session.LoadAsync<SubstanceDocument>(substanceId, cancellationToken) is { } substance
            ? await session.SummarizeAsync(substance, cancellationToken)
            : null;
    }

    public async Task<SubstanceResult<SubstanceSummary>> CreateSubstanceAsync(SubstanceCreation creation,
        CancellationToken cancellationToken = default)
    {
        var definition = creation.Definition;
        var substanceId = Guid.NewGuid();
        if (SubstanceDefinitionValidator.Validate(definition) is var invalid and not SubstanceOutcome.Succeeded)
        {
            return Failure(invalid);
        }

        await using var session = sessions.OpenSession();
        var normalizedName = CatalogNames.Normalize(definition.Name);
        if (await IsNameUsedAsync(session, normalizedName, substanceId, cancellationToken))
        {
            return Failure(SubstanceOutcome.NameAlreadyUsed);
        }

        var (typeOutcome, role) = await LockCatalogEntriesAsync(session, definition, current: null, cancellationToken);
        if (typeOutcome != SubstanceOutcome.Succeeded)
        {
            return Failure(typeOutcome);
        }

        SubstanceIngredient[] ingredients = [.. creation.Ingredients];
        if (ToOutcome(SubstanceRecipes.FindStructuralProblem(role, ingredients)) is var recipeProblem
            and not SubstanceOutcome.Succeeded)
        {
            return Failure(recipeProblem);
        }

        SubstanceDocument? source = null;
        if (creation.ClonedFromSubstanceId is { } sourceId &&
            (source = await session.LoadAsync<SubstanceDocument>(sourceId, cancellationToken)) is null)
        {
            return Failure(SubstanceOutcome.UnknownCloneSource);
        }

        if (await LockAddableIngredientsAsync(session, [.. ingredients.Select(ingredient => ingredient.SubstanceId)],
                cancellationToken) is var ingredientOutcome and not SubstanceOutcome.Succeeded)
        {
            return Failure(ingredientOutcome);
        }

        var recipeKey = SubstanceRecipes.Key(substanceId, ingredients);
        if (await IsRecipeUsedAsync(session, recipeKey, substanceId, cancellationToken))
        {
            return Failure(SubstanceOutcome.DuplicateRecipe);
        }

        var now = timeProvider.GetUtcNow();
        List<object> events =
        [
            new SubstanceCreated(
                substanceId,
                definition.Name.Trim(),
                normalizedName,
                definition.SubstanceTypeId,
                role,
                definition.RarityId,
                ItemTexts.Normalize(definition.Description),
                ItemTexts.Normalize(definition.Effect),
                definition.Cost,
                definition.ExpiresOn,
                definition.UseMode,
                definition.Efficacy,
                ingredients,
                recipeKey,
                RecipeLevels.ForRecipe(definition.RecipeLevel, ingredients.Length > 0),
                source?.Id,
                now)
        ];
        if (source?.ImageId is { } imageId &&
            await session.LoadAsync<SubstanceImageFileDocument>(imageId, cancellationToken) is { } image)
        {
            events.Add(new SubstanceImageSet(substanceId, image.Id, image.MediaType, image.ByteCount, now));
        }

        session.Events.StartStream<SubstanceDocument>(substanceId, [.. events]);
        return await session.SaveSubstanceAsync(sessions, substanceId, editedVersion: null, normalizedName, cancellationToken);
    }

    public async Task<SubstanceResult<SubstanceSummary>> UpdateSubstanceAsync(Guid substanceId, long expectedVersion,
        SubstanceDefinition definition, CancellationToken cancellationToken = default)
    {
        if (SubstanceDefinitionValidator.Validate(definition) is var invalid and not SubstanceOutcome.Succeeded)
        {
            return Failure(invalid);
        }

        await using var session = sessions.OpenSession();
        var (outcome, stream) =
            await session.FetchExpectedSubstanceAsync<SubstanceDocument>(substanceId, expectedVersion, cancellationToken);
        if (stream?.Aggregate is not { } current)
        {
            return Failure(outcome);
        }

        var normalizedName = CatalogNames.Normalize(definition.Name);
        if (await IsNameUsedAsync(session, normalizedName, substanceId, cancellationToken))
        {
            return Failure(SubstanceOutcome.NameAlreadyUsed);
        }

        if ((await LockCatalogEntriesAsync(session, definition, current, cancellationToken)).Outcome is var catalogOutcome
            and not SubstanceOutcome.Succeeded)
        {
            return Failure(catalogOutcome);
        }

        var changed = new SubstanceDetailsChanged(
            substanceId,
            definition.Name.Trim(),
            normalizedName,
            definition.SubstanceTypeId,
            definition.RarityId,
            ItemTexts.Normalize(definition.Description),
            ItemTexts.Normalize(definition.Effect),
            definition.Cost,
            definition.ExpiresOn,
            definition.UseMode,
            definition.Efficacy,
            RecipeLevels.ForRecipe(definition.RecipeLevel, current.Ingredients.Length > 0),
            timeProvider.GetUtcNow());
        if (SameDetails(current, changed))
        {
            return SubstanceResult<SubstanceSummary>.Success(await session.SummarizeAsync(current, cancellationToken));
        }

        stream.AppendOne(changed);
        return await session.SaveSubstanceAsync(sessions, substanceId, expectedVersion, normalizedName, cancellationToken);
    }

    public Task<SubstanceResult<SubstanceSummary>> ArchiveSubstanceAsync(Guid substanceId,
        CancellationToken cancellationToken = default) =>
        SetArchivedAsync(substanceId, archived: true, cancellationToken);

    public Task<SubstanceResult<SubstanceSummary>> UnarchiveSubstanceAsync(Guid substanceId,
        CancellationToken cancellationToken = default) =>
        SetArchivedAsync(substanceId, archived: false, cancellationToken);

    public async Task<SubstanceResult<SubstanceSummary>> AddIngredientAsync(Guid substanceId, long expectedVersion,
        Guid ingredientId, int quantity, CancellationToken cancellationToken = default)
    {
        await using var session = sessions.OpenSession();
        var (outcome, stream) =
            await session.FetchExpectedSubstanceAsync<SubstanceDocument>(substanceId, expectedVersion, cancellationToken);
        if (stream?.Aggregate is not { } current)
        {
            return Failure(outcome);
        }

        if (!SubstanceRecipes.HasRecipe(current.Role))
        {
            return Failure(SubstanceOutcome.IngredientHasNoRecipe);
        }

        if (current.Ingredients.Any(ingredient => ingredient.SubstanceId == ingredientId))
        {
            return Failure(SubstanceOutcome.IngredientAlreadyAdded);
        }

        SubstanceIngredient[] ingredients = [.. current.Ingredients, new SubstanceIngredient(ingredientId, quantity)];
        if (ToOutcome(SubstanceRecipes.FindStructuralProblem(current.Role, ingredients)) is var recipeProblem
            and not SubstanceOutcome.Succeeded)
        {
            return Failure(recipeProblem);
        }

        if (await LockAddableIngredientsAsync(session, [ingredientId], cancellationToken) is var ingredientOutcome
            and not SubstanceOutcome.Succeeded)
        {
            return Failure(ingredientOutcome);
        }

        return await ChangeRecipeAsync(session, stream, current, ingredients, expectedVersion, cancellationToken);
    }

    public async Task<SubstanceResult<SubstanceSummary>> ChangeIngredientQuantityAsync(Guid substanceId, long expectedVersion,
        Guid ingredientId, int quantity, CancellationToken cancellationToken = default)
    {
        await using var session = sessions.OpenSession();
        var (outcome, stream) =
            await session.FetchExpectedSubstanceAsync<SubstanceDocument>(substanceId, expectedVersion, cancellationToken);
        if (stream?.Aggregate is not { } current)
        {
            return Failure(outcome);
        }

        if (current.Ingredients.All(ingredient => ingredient.SubstanceId != ingredientId))
        {
            return Failure(SubstanceOutcome.NotInRecipe);
        }

        SubstanceIngredient[] ingredients =
        [
            .. current.Ingredients.Select(ingredient =>
                ingredient.SubstanceId == ingredientId ? ingredient with { Quantity = quantity } : ingredient)
        ];
        if (ToOutcome(SubstanceRecipes.FindStructuralProblem(current.Role, ingredients)) is var recipeProblem
            and not SubstanceOutcome.Succeeded)
        {
            return Failure(recipeProblem);
        }

        return await ChangeRecipeAsync(session, stream, current, ingredients, expectedVersion, cancellationToken);
    }

    public async Task<SubstanceResult<SubstanceSummary>> RemoveIngredientAsync(Guid substanceId, long expectedVersion,
        Guid ingredientId, CancellationToken cancellationToken = default)
    {
        await using var session = sessions.OpenSession();
        var (outcome, stream) =
            await session.FetchExpectedSubstanceAsync<SubstanceDocument>(substanceId, expectedVersion, cancellationToken);
        if (stream?.Aggregate is not { } current)
        {
            return Failure(outcome);
        }

        if (current.Ingredients.All(ingredient => ingredient.SubstanceId != ingredientId))
        {
            return Failure(SubstanceOutcome.NotInRecipe);
        }

        SubstanceIngredient[] ingredients = [.. current.Ingredients.Where(ingredient => ingredient.SubstanceId != ingredientId)];
        return await ChangeRecipeAsync(session, stream, current, ingredients, expectedVersion, cancellationToken);
    }

    private async Task<SubstanceResult<SubstanceSummary>> ChangeRecipeAsync(
        IDocumentSession session,
        IEventStream<SubstanceDocument> stream,
        SubstanceDocument current,
        SubstanceIngredient[] ingredients,
        long expectedVersion,
        CancellationToken cancellationToken)
    {
        var recipeKey = SubstanceRecipes.Key(current.Id, ingredients);
        if (recipeKey == current.RecipeKey)
        {
            return SubstanceResult<SubstanceSummary>.Success(await session.SummarizeAsync(current, cancellationToken));
        }

        if (await IsRecipeUsedAsync(session, recipeKey, current.Id, cancellationToken))
        {
            return Failure(SubstanceOutcome.DuplicateRecipe);
        }

        stream.AppendOne(new SubstanceRecipeChanged(current.Id, ingredients, recipeKey, timeProvider.GetUtcNow()));
        return await session.SaveSubstanceAsync(sessions, current.Id, expectedVersion, current.NormalizedName, cancellationToken);
    }

    private async Task<SubstanceResult<SubstanceSummary>> SetArchivedAsync(Guid substanceId, bool archived,
        CancellationToken cancellationToken)
    {
        await using var session = sessions.OpenSession();
        var stream = await session.Events.FetchForWriting<SubstanceDocument>(substanceId, cancellationToken);
        if (stream.Aggregate is not { } current)
        {
            return Failure(SubstanceOutcome.NotFound);
        }

        if (current.IsArchived == archived)
        {
            return SubstanceResult<SubstanceSummary>.Success(await session.SummarizeAsync(current, cancellationToken));
        }

        var now = timeProvider.GetUtcNow();
        stream.AppendOne(archived ? new SubstanceArchived(substanceId, now) : new SubstanceUnarchived(substanceId, now));
        return await session.SaveSubstanceAsync(sessions, substanceId, current.Version, current.NormalizedName, cancellationToken);
    }

    private static SubstanceResult<SubstanceSummary> Failure(SubstanceOutcome outcome) =>
        SubstanceResult<SubstanceSummary>.Failure(outcome);

    private static SubstanceOutcome ToOutcome(SubstanceRecipeProblem problem) =>
        problem switch
        {
            SubstanceRecipeProblem.IngredientHasNoRecipe => SubstanceOutcome.IngredientHasNoRecipe,
            SubstanceRecipeProblem.InvalidQuantity => SubstanceOutcome.InvalidQuantity,
            SubstanceRecipeProblem.TooManyIngredients => SubstanceOutcome.TooManyIngredients,
            SubstanceRecipeProblem.DuplicateIngredient => SubstanceOutcome.IngredientAlreadyAdded,
            _ => SubstanceOutcome.Succeeded
        };

    private static bool SameDetails(SubstanceDocument current, SubstanceDetailsChanged changed) =>
        current.Name == changed.Name &&
        current.SubstanceTypeId == changed.SubstanceTypeId &&
        current.RarityId == changed.RarityId &&
        current.Description == changed.Description &&
        current.Effect == changed.Effect &&
        current.Cost == changed.Cost &&
        current.ExpiresOn == changed.ExpiresOn &&
        current.UseMode == changed.UseMode &&
        current.Efficacy == changed.Efficacy &&
        current.RecipeLevel == changed.RecipeLevel;

    private static Task<bool> IsNameUsedAsync(IQuerySession session, string normalizedName, Guid substanceId,
        CancellationToken cancellationToken) =>
        session.Query<SubstanceDocument>()
            .AnyAsync(substance => substance.NormalizedName == normalizedName && substance.Id != substanceId, cancellationToken);

    private static Task<bool> IsRecipeUsedAsync(IQuerySession session, string recipeKey, Guid substanceId,
        CancellationToken cancellationToken) =>
        session.Query<SubstanceDocument>()
            .AnyAsync(substance => substance.RecipeKey == recipeKey && substance.Id != substanceId, cancellationToken);

    /// <summary>
    /// Checks a new or changed type and rarity: each must exist and not be archived, and an edit may change the type only
    /// to one of the substance's role. An edit may keep a type or rarity that was archived since.
    /// </summary>
    /// <returns>The outcome, and the role of the substance: its type's role when created, otherwise its stored role.</returns>
    private static async Task<(SubstanceOutcome Outcome, SubstanceRole Role)> LockCatalogEntriesAsync(
        IDocumentSession session,
        SubstanceDefinition definition,
        SubstanceDocument? current,
        CancellationToken cancellationToken)
    {
        var role = current?.Role ?? default;
        if (current?.SubstanceTypeId != definition.SubstanceTypeId)
        {
            var type = await session.Events.FetchForWriting<SubstanceTypeDocument>(definition.SubstanceTypeId, cancellationToken);
            switch (type.Aggregate)
            {
                case null:
                    return (SubstanceOutcome.UnknownSubstanceType, role);
                case { IsArchived: true }:
                    return (SubstanceOutcome.SubstanceTypeArchived, role);
                case { } found when current is not null && found.Role != current.Role:
                    return (SubstanceOutcome.DifferentRole, role);
                case { } found:
                    type.AlwaysEnforceConsistency = true;
                    role = found.Role;
                    break;
            }
        }

        if (current?.RarityId != definition.RarityId)
        {
            var rarity = await session.Events.FetchForWriting<RarityDocument>(definition.RarityId, cancellationToken);
            switch (rarity.Aggregate)
            {
                case null:
                    return (SubstanceOutcome.UnknownRarity, role);
                case { IsArchived: true }:
                    return (SubstanceOutcome.RarityArchived, role);
                default:
                    rarity.AlwaysEnforceConsistency = true;
                    break;
            }
        }

        return (SubstanceOutcome.Succeeded, role);
    }

    /// <summary>Checks that every ingredient exists, is an ingredient and is not archived, and locks each one's stream.</summary>
    private static async Task<SubstanceOutcome> LockAddableIngredientsAsync(
        IDocumentSession session,
        Guid[] ingredientIds,
        CancellationToken cancellationToken)
    {
        if (ingredientIds.Length == 0)
        {
            return SubstanceOutcome.Succeeded;
        }

        foreach (var ingredient in await session.Events.FetchManyForWriting<SubstanceDocument>(ingredientIds, cancellationToken))
        {
            switch (ingredient.Aggregate)
            {
                case null:
                    return SubstanceOutcome.UnknownIngredient;
                case { Role: not SubstanceRole.Ingredient }:
                    return SubstanceOutcome.NotAnIngredient;
                case { IsArchived: true }:
                    return SubstanceOutcome.IngredientArchived;
                default:
                    ingredient.AlwaysEnforceConsistency = true;
                    break;
            }
        }

        return SubstanceOutcome.Succeeded;
    }
}
