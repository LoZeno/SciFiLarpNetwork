using SciFiLarpNetwork.Backend.Api.DatapadReaders;
using SciFiLarpNetwork.Backend.Application.Datapads;

namespace SciFiLarpNetwork.Backend.Tests.Host;

public sealed class DatapadReaderErrorsTests
{
    [Theory]
    [InlineData(DatapadReaderOutcome.CodeNotRecognized, 404, "errors.codeNotRecognized")]
    [InlineData(DatapadReaderOutcome.NotADatapad, 409, "errors.notADatapad")]
    [InlineData(DatapadReaderOutcome.TooManyAttempts, 429, "errors.tooManyAccessCodeAttempts")]
    [InlineData(DatapadReaderOutcome.NoLongerWorks, 410, "errors.datapadNoLongerWorks")]
    [InlineData(DatapadReaderOutcome.FileNotFound, 404, "errors.notFound")]
    [InlineData(DatapadReaderOutcome.ReadOnly, 409, "errors.datapadReadOnly")]
    [InlineData(DatapadReaderOutcome.Encrypted, 409, "errors.datapadEncrypted")]
    [InlineData(DatapadReaderOutcome.Full, 409, "errors.datapadFull")]
    [InlineData(DatapadReaderOutcome.BreachEnded, 401, "errors.breachEnded")]
    [InlineData(DatapadReaderOutcome.ChangedSinceRead, 409, "errors.changedOnAnotherDevice")]
    [InlineData(DatapadReaderOutcome.LevelNotAllowed, 403, "errors.encryptionLevelNotAllowed")]
    [InlineData(DatapadReaderOutcome.FolderNotEmpty, 409, "errors.datapadFolderNotEmpty")]
    [InlineData(DatapadReaderOutcome.InvalidRequestId, 400, "errors.validation")]
    [InlineData(DatapadReaderOutcome.RequestIdInUse, 409, "errors.requestIdInUse")]
    [InlineData(DatapadReaderOutcome.RequestCancelled, 409, "errors.requestCancelled")]
    [InlineData(DatapadReaderOutcome.ConcurrentChange, 409, "errors.concurrentChange")]
    public void OutcomeHasItsStableCode(DatapadReaderOutcome outcome, int statusCode, string code)
    {
        var exception = DatapadReaderErrors.ToApiException(outcome);

        Assert.Equal((statusCode, code), (exception.StatusCode, exception.Code));
    }

    [Fact]
    public void SuccessIsNotAnError() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => DatapadReaderErrors.ToApiException(DatapadReaderOutcome.Succeeded));
}
