using SciFiLarpNetwork.Backend.Api;
using SciFiLarpNetwork.Backend.Api.Substances;
using SciFiLarpNetwork.Backend.Application.Substances;

namespace SciFiLarpNetwork.Backend.Tests.Host;

public sealed class SubstanceErrorsTests
{
    [Theory]
    [InlineData(SubstanceOutcome.NotFound, 404, "errors.notFound")]
    [InlineData(SubstanceOutcome.StaleVersion, 409, "errors.staleVersion")]
    [InlineData(SubstanceOutcome.NameAlreadyUsed, 409, "errors.nameAlreadyUsed")]
    [InlineData(SubstanceOutcome.ConcurrentChange, 409, "errors.concurrentChange")]
    [InlineData(SubstanceOutcome.DuplicateRecipe, 409, "errors.duplicateSubstanceRecipe")]
    [InlineData(SubstanceOutcome.PrintIdInUse, 409, "errors.substancePrintIdInUse")]
    [InlineData(SubstanceOutcome.InvalidName, 400, "errors.invalidName")]
    [InlineData(SubstanceOutcome.InvalidRole, 400, "errors.invalidSubstanceRole")]
    [InlineData(SubstanceOutcome.InvalidDescription, 400, "errors.invalidLongDescription")]
    [InlineData(SubstanceOutcome.InvalidEffect, 400, "errors.invalidEffect")]
    [InlineData(SubstanceOutcome.InvalidCost, 400, "errors.invalidSubstanceCost")]
    [InlineData(SubstanceOutcome.InvalidUseMode, 400, "errors.invalidUseMode")]
    [InlineData(SubstanceOutcome.InvalidEfficacy, 400, "errors.invalidEfficacy")]
    [InlineData(SubstanceOutcome.InvalidRecipeLevel, 400, "errors.invalidRecipeLevel")]
    [InlineData(SubstanceOutcome.UnknownSubstanceType, 400, "errors.unknownSubstanceType")]
    [InlineData(SubstanceOutcome.SubstanceTypeArchived, 400, "errors.substanceTypeArchived")]
    [InlineData(SubstanceOutcome.DifferentRole, 400, "errors.differentRole")]
    [InlineData(SubstanceOutcome.UnknownRarity, 400, "errors.unknownRarity")]
    [InlineData(SubstanceOutcome.RarityArchived, 400, "errors.rarityArchived")]
    [InlineData(SubstanceOutcome.InvalidImage, 400, "errors.invalidImage")]
    [InlineData(SubstanceOutcome.ImageTooLarge, 400, "errors.imageTooLarge")]
    [InlineData(SubstanceOutcome.ImageDimensionsTooLarge, 400, "errors.imageDimensionsTooLarge")]
    [InlineData(SubstanceOutcome.IngredientHasNoRecipe, 400, "errors.ingredientHasNoRecipe")]
    [InlineData(SubstanceOutcome.InvalidQuantity, 400, "errors.invalidQuantity")]
    [InlineData(SubstanceOutcome.TooManyIngredients, 400, "errors.tooManyIngredients")]
    [InlineData(SubstanceOutcome.IngredientAlreadyAdded, 400, "errors.ingredientAlreadyAdded")]
    [InlineData(SubstanceOutcome.NotInRecipe, 400, "errors.notInRecipe")]
    [InlineData(SubstanceOutcome.UnknownIngredient, 400, "errors.unknownIngredient")]
    [InlineData(SubstanceOutcome.NotAnIngredient, 400, "errors.notAnIngredient")]
    [InlineData(SubstanceOutcome.IngredientArchived, 400, "errors.ingredientArchived")]
    [InlineData(SubstanceOutcome.UnknownCloneSource, 400, "errors.unknownSubstanceCloneSource")]
    [InlineData(SubstanceOutcome.NoSubstancesSelected, 400, "errors.noSubstancesSelected")]
    [InlineData(SubstanceOutcome.InvalidCopyCount, 400, "errors.invalidSubstanceCopyCount")]
    [InlineData(SubstanceOutcome.TooManyCards, 400, "errors.tooManySubstanceCards")]
    [InlineData(SubstanceOutcome.UnknownSubstances, 400, "errors.unknownSubstances")]
    [InlineData(SubstanceOutcome.SubstanceArchived, 400, "errors.substanceArchived")]
    [InlineData(SubstanceOutcome.MixedCardKinds, 400, "errors.mixedCardKinds")]
    [InlineData(SubstanceOutcome.InvalidPrintId, 400, "errors.invalidPrintId")]
    [InlineData(SubstanceOutcome.NoCopiesSelected, 400, "errors.noCopiesSelected")]
    [InlineData(SubstanceOutcome.UnknownCopies, 400, "errors.unknownCopies")]
    [InlineData(SubstanceOutcome.UnknownProducts, 400, "errors.unknownProducts")]
    [InlineData(SubstanceOutcome.ProductAlreadyPrinted, 409, "errors.productAlreadyPrinted")]
    [InlineData(SubstanceOutcome.ProductCancelled, 409, "errors.productCancelled")]
    public void OutcomeHasItsStableCode(SubstanceOutcome outcome, int statusCode, string code)
    {
        var exception = SubstanceErrors.ToApiException(outcome);

        Assert.Equal(new { StatusCode = statusCode, Code = code }, new { exception.StatusCode, exception.Code });
    }

    [Fact]
    public void SuccessIsNotAnError() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => SubstanceErrors.ToApiException(SubstanceOutcome.Succeeded));

    [Fact]
    public void UnwrapReturnsTheValueOfASuccess() =>
        Assert.Equal("saved", SubstanceErrors.Unwrap(new SubstanceResult<string>(SubstanceOutcome.Succeeded, "saved", [])));

    [Fact]
    public void UnwrapListsTheUnknownSubstances()
    {
        var substanceId = Guid.NewGuid();

        var exception = Assert.Throws<ApiException>(() =>
            SubstanceErrors.Unwrap(new SubstanceResult<string>(SubstanceOutcome.UnknownSubstances, null, [substanceId])));

        Assert.Equal([substanceId.ToString("D")], exception.Errors![SubstanceErrors.SubstanceIdsErrorKey]);
    }

    [Fact]
    public void UnwrapListsTheUnknownCopies()
    {
        var copyId = Guid.NewGuid();

        var exception = Assert.Throws<ApiException>(() =>
            SubstanceErrors.Unwrap(new SubstanceResult<string>(SubstanceOutcome.UnknownCopies, null, [copyId])));

        Assert.Equal([copyId.ToString("D")], exception.Errors!["copyIds"]);
    }

    [Fact]
    public void RenderingFailureIsAServerError() =>
        Assert.Equal(500, SubstanceErrors.RenderingFailed().StatusCode);

    [Fact]
    public void EveryOutcomeButSuccessHasACode()
    {
        var outcomes = Enum.GetValues<SubstanceOutcome>().Where(outcome => outcome != SubstanceOutcome.Succeeded);

        Assert.All(outcomes, outcome => SubstanceErrors.ToApiException(outcome));
    }
}
