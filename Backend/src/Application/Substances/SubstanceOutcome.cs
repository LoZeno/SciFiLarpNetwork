namespace SciFiLarpNetwork.Backend.Application.Substances;

public enum SubstanceOutcome
{
    Succeeded,
    NotFound,
    StaleVersion,
    InvalidName,
    NameAlreadyUsed,
    InvalidRole,
    InvalidDescription,
    InvalidEffect,
    InvalidCost,
    InvalidUseMode,
    InvalidEfficacy,
    InvalidRecipeLevel,
    UnknownSubstanceType,
    SubstanceTypeArchived,

    /// <summary>The new type has another role than the substance; an edit can only change to a type of the same role.</summary>
    DifferentRole,
    UnknownRarity,
    RarityArchived,
    InvalidImage,
    ImageTooLarge,
    ImageDimensionsTooLarge,
    IngredientHasNoRecipe,
    InvalidQuantity,
    TooManyIngredients,
    IngredientAlreadyAdded,
    NotInRecipe,
    UnknownIngredient,

    /// <summary>The substance to add to a recipe is not an ingredient.</summary>
    NotAnIngredient,
    IngredientArchived,
    DuplicateRecipe,
    UnknownCloneSource,
    NoSubstancesSelected,
    InvalidCopyCount,
    TooManyCards,
    UnknownSubstances,
    SubstanceArchived,

    /// <summary>The selection mixes substances printed on ingredient cards with substances printed on substance cards.</summary>
    MixedCardKinds,
    InvalidPrintId,
    PrintIdInUse,
    NoCopiesSelected,
    UnknownCopies,

    /// <summary>A workbench product to print does not exist, or is not a substance.</summary>
    UnknownProducts,
    ProductAlreadyPrinted,
    ProductCancelled,

    /// <summary>
    /// Another command changed shared data first (an ingredient, a type or a rarity), but not the edited substance
    /// itself; nothing was saved, and saving again re-checks every rule.
    /// </summary>
    ConcurrentChange
}
