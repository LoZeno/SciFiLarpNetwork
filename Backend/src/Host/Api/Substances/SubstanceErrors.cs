using SciFiLarpNetwork.Backend.Api.CharacterCards;
using SciFiLarpNetwork.Backend.Api.Items;
using SciFiLarpNetwork.Backend.Api.Networks;
using SciFiLarpNetwork.Backend.Api.Skills;
using SciFiLarpNetwork.Backend.Api.WorkbenchProducts;
using SciFiLarpNetwork.Backend.Application.Substances;

namespace SciFiLarpNetwork.Backend.Api.Substances;

/// <summary>
/// Maps substance command outcomes to stable Siren error codes. Each code is also its localization key. Codes whose text
/// is neutral are shared with items and other catalogs.
/// </summary>
public static class SubstanceErrors
{
    public const string InvalidSubstanceRole = "errors.invalidSubstanceRole";
    public const string InvalidSubstanceCost = "errors.invalidSubstanceCost";
    public const string InvalidUseMode = "errors.invalidUseMode";
    public const string InvalidEfficacy = "errors.invalidEfficacy";
    public const string UnknownSubstanceType = "errors.unknownSubstanceType";
    public const string SubstanceTypeArchived = "errors.substanceTypeArchived";
    public const string DifferentRole = "errors.differentRole";
    public const string IngredientHasNoRecipe = "errors.ingredientHasNoRecipe";
    public const string TooManyIngredients = "errors.tooManyIngredients";
    public const string IngredientAlreadyAdded = "errors.ingredientAlreadyAdded";
    public const string NotInRecipe = "errors.notInRecipe";
    public const string UnknownIngredient = "errors.unknownIngredient";
    public const string NotAnIngredient = "errors.notAnIngredient";
    public const string IngredientArchived = "errors.ingredientArchived";
    public const string DuplicateSubstanceRecipe = "errors.duplicateSubstanceRecipe";
    public const string UnknownSubstanceCloneSource = "errors.unknownSubstanceCloneSource";
    public const string NoSubstancesSelected = "errors.noSubstancesSelected";
    public const string InvalidSubstanceCopyCount = "errors.invalidSubstanceCopyCount";
    public const string TooManySubstanceCards = "errors.tooManySubstanceCards";
    public const string UnknownSubstances = "errors.unknownSubstances";
    public const string SubstanceArchived = "errors.substanceArchived";
    public const string MixedCardKinds = "errors.mixedCardKinds";
    public const string SubstancePrintIdInUse = "errors.substancePrintIdInUse";

    /// <summary>The error detail listing the requested substances that do not exist.</summary>
    public const string SubstanceIdsErrorKey = "substanceIds";

    public static ApiException ToApiException(SubstanceOutcome outcome) =>
        outcome switch
        {
            SubstanceOutcome.NotFound => Create(StatusCodes.Status404NotFound, ApiErrorCodes.NotFound),
            SubstanceOutcome.StaleVersion => Create(StatusCodes.Status409Conflict, CatalogErrors.StaleVersion),
            SubstanceOutcome.NameAlreadyUsed => Create(StatusCodes.Status409Conflict, CatalogErrors.NameAlreadyUsed),
            SubstanceOutcome.ConcurrentChange => Create(StatusCodes.Status409Conflict, CatalogErrors.ConcurrentChange),
            SubstanceOutcome.DuplicateRecipe => Create(StatusCodes.Status409Conflict, DuplicateSubstanceRecipe),
            SubstanceOutcome.PrintIdInUse => Create(StatusCodes.Status409Conflict, SubstancePrintIdInUse),
            SubstanceOutcome.InvalidName => BadRequest(CatalogErrors.InvalidName),
            SubstanceOutcome.InvalidRole => BadRequest(InvalidSubstanceRole),
            SubstanceOutcome.InvalidDescription => BadRequest(ItemErrors.InvalidLongDescription),
            SubstanceOutcome.InvalidEffect => BadRequest(ItemErrors.InvalidEffect),
            SubstanceOutcome.InvalidCost => BadRequest(InvalidSubstanceCost),
            SubstanceOutcome.InvalidUseMode => BadRequest(InvalidUseMode),
            SubstanceOutcome.InvalidEfficacy => BadRequest(InvalidEfficacy),
            SubstanceOutcome.InvalidRecipeLevel => BadRequest(ItemErrors.InvalidRecipeLevel),
            SubstanceOutcome.UnknownSubstanceType => BadRequest(UnknownSubstanceType),
            SubstanceOutcome.SubstanceTypeArchived => BadRequest(SubstanceTypeArchived),
            SubstanceOutcome.DifferentRole => BadRequest(DifferentRole),
            SubstanceOutcome.UnknownRarity => BadRequest(ItemErrors.UnknownRarity),
            SubstanceOutcome.RarityArchived => BadRequest(ItemErrors.RarityArchived),
            SubstanceOutcome.InvalidImage => BadRequest(NetworkErrors.InvalidImage),
            SubstanceOutcome.ImageTooLarge => BadRequest(NetworkErrors.ImageTooLarge),
            SubstanceOutcome.ImageDimensionsTooLarge => BadRequest(NetworkErrors.ImageDimensionsTooLarge),
            SubstanceOutcome.IngredientHasNoRecipe => BadRequest(IngredientHasNoRecipe),
            SubstanceOutcome.InvalidQuantity => BadRequest(ItemErrors.InvalidQuantity),
            SubstanceOutcome.TooManyIngredients => BadRequest(TooManyIngredients),
            SubstanceOutcome.IngredientAlreadyAdded => BadRequest(IngredientAlreadyAdded),
            SubstanceOutcome.NotInRecipe => BadRequest(NotInRecipe),
            SubstanceOutcome.UnknownIngredient => BadRequest(UnknownIngredient),
            SubstanceOutcome.NotAnIngredient => BadRequest(NotAnIngredient),
            SubstanceOutcome.IngredientArchived => BadRequest(IngredientArchived),
            SubstanceOutcome.UnknownCloneSource => BadRequest(UnknownSubstanceCloneSource),
            SubstanceOutcome.NoSubstancesSelected => BadRequest(NoSubstancesSelected),
            SubstanceOutcome.InvalidCopyCount => BadRequest(InvalidSubstanceCopyCount),
            SubstanceOutcome.TooManyCards => BadRequest(TooManySubstanceCards),
            SubstanceOutcome.UnknownSubstances => BadRequest(UnknownSubstances),
            SubstanceOutcome.SubstanceArchived => BadRequest(SubstanceArchived),
            SubstanceOutcome.MixedCardKinds => BadRequest(MixedCardKinds),
            SubstanceOutcome.InvalidPrintId => BadRequest(ItemErrors.InvalidPrintId),
            SubstanceOutcome.NoCopiesSelected => BadRequest(ItemErrors.NoCopiesSelected),
            SubstanceOutcome.UnknownCopies => BadRequest(ItemErrors.UnknownCopies),
            SubstanceOutcome.UnknownProducts => BadRequest(WorkbenchProductErrors.UnknownProducts),
            SubstanceOutcome.ProductAlreadyPrinted =>
                Create(StatusCodes.Status409Conflict, WorkbenchProductErrors.ProductAlreadyPrinted),
            SubstanceOutcome.ProductCancelled =>
                Create(StatusCodes.Status409Conflict, WorkbenchProductErrors.ProductCancelled),
            _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A successful outcome is not an error.")
        };

    public static T Unwrap<T>(SubstanceResult<T> result)
        where T : class =>
        result switch
        {
            { Outcome: SubstanceOutcome.Succeeded, Value: { } value } => value,
            { Outcome: SubstanceOutcome.UnknownSubstances } =>
                throw WithIds(UnknownSubstances, SubstanceIdsErrorKey, result.UnknownIds),
            { Outcome: SubstanceOutcome.UnknownCopies } =>
                throw WithIds(ItemErrors.UnknownCopies, ItemErrors.CopyIdsErrorKey, result.UnknownIds),
            { Outcome: SubstanceOutcome.UnknownProducts } =>
                throw WithIds(WorkbenchProductErrors.UnknownProducts, WorkbenchProductErrors.ProductIdsErrorKey, result.UnknownIds),
            _ => throw ToApiException(result.Outcome)
        };

    public static ApiException RenderingFailed() => CharacterCardErrors.RenderingFailed();

    private static ApiException WithIds(string code, string key, IReadOnlyList<Guid> ids) =>
        new(StatusCodes.Status400BadRequest, code, code,
            new Dictionary<string, IReadOnlyList<string>> { [key] = [.. ids.Select(id => id.ToString("D"))] });

    private static ApiException BadRequest(string code) => Create(StatusCodes.Status400BadRequest, code);

    private static ApiException Create(int statusCode, string code) => new(statusCode, code, code);
}
