using SciFiLarpNetwork.Backend.Api;
using SciFiLarpNetwork.Backend.Api.Datapads;
using SciFiLarpNetwork.Backend.Application.Datapads;

namespace SciFiLarpNetwork.Backend.Tests.Host;

public sealed class DatapadErrorsTests
{
    [Theory]
    [InlineData(DatapadOutcome.NotFound, 404, "errors.notFound")]
    [InlineData(DatapadOutcome.NameAlreadyUsed, 409, "errors.nameAlreadyUsed")]
    [InlineData(DatapadOutcome.AccessCodeAlreadyUsed, 409, "errors.datapadAccessCodeAlreadyUsed")]
    [InlineData(DatapadOutcome.IdInUse, 409, "errors.datapadIdInUse")]
    [InlineData(DatapadOutcome.NameUsedInFolder, 409, "errors.datapadNameUsedInFolder")]
    [InlineData(DatapadOutcome.FolderNotEmpty, 409, "errors.datapadFolderNotEmpty")]
    [InlineData(DatapadOutcome.RestoreLowersLevel, 409, "errors.datapadRestoreLowersLevel")]
    [InlineData(DatapadOutcome.PrintIdInUse, 409, "errors.datapadPrintIdInUse")]
    [InlineData(DatapadOutcome.ConcurrentChange, 409, "errors.concurrentChange")]
    [InlineData(DatapadOutcome.InvalidId, 400, "errors.invalidDatapadId")]
    [InlineData(DatapadOutcome.InvalidName, 400, "errors.invalidName")]
    [InlineData(DatapadOutcome.InvalidDescription, 400, "errors.invalidLongDescription")]
    [InlineData(DatapadOutcome.InvalidAccessCode, 400, "errors.invalidDatapadAccessCode")]
    [InlineData(DatapadOutcome.InvalidHackingDifficulty, 400, "errors.invalidDatapadHackingDifficulty")]
    [InlineData(DatapadOutcome.InvalidFolderName, 400, "errors.invalidDatapadFolderName")]
    [InlineData(DatapadOutcome.InvalidFileTitle, 400, "errors.invalidDatapadFileTitle")]
    [InlineData(DatapadOutcome.InvalidBody, 400, "errors.invalidDatapadFileBody")]
    [InlineData(DatapadOutcome.InvalidEncryptionLevel, 400, "errors.invalidEncryptionLevel")]
    [InlineData(DatapadOutcome.UnknownFolder, 400, "errors.unknownDatapadFolder")]
    [InlineData(DatapadOutcome.MoveIntoItself, 400, "errors.datapadMoveIntoItself")]
    [InlineData(DatapadOutcome.TooManyItems, 400, "errors.tooManyDatapadItems")]
    [InlineData(DatapadOutcome.ExternalImage, 400, "errors.externalImage")]
    [InlineData(DatapadOutcome.MissingMediaText, 400, "errors.missingMediaText")]
    [InlineData(DatapadOutcome.InvalidMediaReference, 400, "errors.invalidMediaReference")]
    [InlineData(DatapadOutcome.TooManyMedia, 400, "errors.tooManyDatapadFileMedia")]
    [InlineData(DatapadOutcome.UnknownMedia, 400, "errors.unknownMedia")]
    [InlineData(DatapadOutcome.OptionsOnPicture, 400, "errors.optionsOnPicture")]
    [InlineData(DatapadOutcome.NoDatapadsSelected, 400, "errors.noDatapadsSelected")]
    [InlineData(DatapadOutcome.InvalidCopyCount, 400, "errors.invalidDatapadCopyCount")]
    [InlineData(DatapadOutcome.TooManyCards, 400, "errors.tooManyDatapadCards")]
    [InlineData(DatapadOutcome.UnknownDatapads, 400, "errors.unknownDatapads")]
    [InlineData(DatapadOutcome.DatapadArchived, 400, "errors.datapadArchived")]
    [InlineData(DatapadOutcome.InvalidPrintId, 400, "errors.invalidPrintId")]
    [InlineData(DatapadOutcome.NoCopiesSelected, 400, "errors.noCopiesSelected")]
    [InlineData(DatapadOutcome.UnknownCopies, 400, "errors.unknownCopies")]
    [InlineData(DatapadOutcome.UnknownProducts, 400, "errors.unknownProducts")]
    [InlineData(DatapadOutcome.ProductAlreadyPrinted, 409, "errors.productAlreadyPrinted")]
    [InlineData(DatapadOutcome.ProductCancelled, 409, "errors.productCancelled")]
    public void OutcomeHasItsStableCode(DatapadOutcome outcome, int statusCode, string code)
    {
        var exception = DatapadErrors.ToApiException(outcome);

        Assert.Equal(new { StatusCode = statusCode, Code = code }, new { exception.StatusCode, exception.Code });
    }

    [Fact]
    public void SuccessIsNotAnError() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => DatapadErrors.ToApiException(DatapadOutcome.Succeeded));

    [Fact]
    public void UnwrapReturnsTheValueOfASuccess() =>
        Assert.Equal("saved", DatapadErrors.Unwrap(new DatapadResult<string>(DatapadOutcome.Succeeded, "saved", [])));

    [Fact]
    public void UnwrapListsTheUnknownDatapads()
    {
        var datapadId = Guid.NewGuid();

        var exception = Assert.Throws<ApiException>(() =>
            DatapadErrors.Unwrap(new DatapadResult<string>(DatapadOutcome.UnknownDatapads, null, [datapadId])));

        Assert.Equal([datapadId.ToString("D")], exception.Errors![DatapadErrors.DatapadIdsErrorKey]);
    }

    [Fact]
    public void UnwrapListsTheUnknownCopies()
    {
        var copyId = Guid.NewGuid();

        var exception = Assert.Throws<ApiException>(() =>
            DatapadErrors.Unwrap(new DatapadResult<string>(DatapadOutcome.UnknownCopies, null, [copyId])));

        Assert.Equal([copyId.ToString("D")], exception.Errors!["copyIds"]);
    }

    [Fact]
    public void UnwrapThrowsTheCodeOfAFailure()
    {
        var exception = Assert.Throws<ApiException>(() =>
            DatapadErrors.Unwrap(new DatapadResult<string>(DatapadOutcome.FolderNotEmpty, null, [])));

        Assert.Equal("errors.datapadFolderNotEmpty", exception.Code);
    }

    [Fact]
    public void RenderingFailureIsAServerError() =>
        Assert.Equal(500, DatapadErrors.RenderingFailed().StatusCode);

    [Fact]
    public void EveryOutcomeButSuccessHasACode()
    {
        var outcomes = Enum.GetValues<DatapadOutcome>().Where(outcome => outcome != DatapadOutcome.Succeeded);

        Assert.All(outcomes, outcome => DatapadErrors.ToApiException(outcome));
    }
}
