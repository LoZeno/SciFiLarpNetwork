using SciFiLarpNetwork.Backend.Api;
using SciFiLarpNetwork.Backend.Api.EventPrints;
using SciFiLarpNetwork.Backend.Application.EventPrints;

namespace SciFiLarpNetwork.Backend.Tests.Host;

public sealed class EventPrintErrorsTests
{
    [Theory]
    [InlineData(EventPrintOutcome.NotFound, 404, "errors.notFound")]
    [InlineData(EventPrintOutcome.EventClosed, 409, "errors.printListEventClosed")]
    [InlineData(EventPrintOutcome.InvalidCopyCount, 400, "errors.invalidPrintListCopyCount")]
    [InlineData(EventPrintOutcome.UnknownSubject, 400, "errors.unknownPrintSubject")]
    [InlineData(EventPrintOutcome.SubjectArchived, 409, "errors.printSubjectArchived")]
    [InlineData(EventPrintOutcome.NotOnPrintList, 409, "errors.notOnPrintList")]
    [InlineData(EventPrintOutcome.ConcurrentChange, 409, "errors.concurrentChange")]
    [InlineData(EventPrintOutcome.InvalidRunId, 400, "errors.invalidPrintId")]
    [InlineData(EventPrintOutcome.NothingToPrint, 400, "errors.nothingToPrint")]
    [InlineData(EventPrintOutcome.UnknownPart, 400, "errors.unknownPrintPart")]
    public void OutcomeHasItsStableCode(EventPrintOutcome outcome, int statusCode, string code)
    {
        var exception = EventPrintErrors.ToApiException(outcome);

        Assert.Equal(new { StatusCode = statusCode, Code = code }, new { exception.StatusCode, exception.Code });
    }

    [Fact]
    public void SuccessIsNotAnError() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => EventPrintErrors.ToApiException(EventPrintOutcome.Succeeded));

    [Fact]
    public void UnwrapReturnsTheValueOfASuccess() =>
        Assert.Equal("saved", EventPrintErrors.Unwrap(new EventPrintResult<string>(EventPrintOutcome.Succeeded, "saved")));

    [Fact]
    public void UnwrapThrowsTheErrorOfAFailure() =>
        Assert.Equal("errors.notOnPrintList",
            Assert.Throws<ApiException>(() =>
                EventPrintErrors.Unwrap(new EventPrintResult<string>(EventPrintOutcome.NotOnPrintList, null))).Code);
}
