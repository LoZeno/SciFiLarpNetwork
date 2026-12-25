using SciFiLarpNetwork.Backend.Api.Workbenches;
using SciFiLarpNetwork.Backend.Application.Workbenches;

namespace SciFiLarpNetwork.Backend.Tests.Host;

public sealed class WorkbenchErrorsTests
{
    [Theory]
    [InlineData(WorkbenchAnswerOutcome.InvalidRequestId, 400, "errors.validation")]
    [InlineData(WorkbenchAnswerOutcome.InvalidCardCount, 400, "errors.validation")]
    [InlineData(WorkbenchAnswerOutcome.RequestIdInUse, 409, "errors.requestIdInUse")]
    [InlineData(WorkbenchAnswerOutcome.RequestCancelled, 409, "errors.requestCancelled")]
    [InlineData(WorkbenchAnswerOutcome.CodeNotRecognized, 404, "errors.codeNotRecognized")]
    [InlineData(WorkbenchAnswerOutcome.WrongCardKind, 409, "errors.wrongCardKind")]
    [InlineData(WorkbenchAnswerOutcome.CardUsedUp, 409, "errors.cardUsedUp")]
    [InlineData(WorkbenchAnswerOutcome.CardAlreadyOnBench, 409, "errors.cardAlreadyOnBench")]
    [InlineData(WorkbenchAnswerOutcome.BenchCardsUsedUp, 409, "errors.benchCardUsedUp")]
    [InlineData(WorkbenchAnswerOutcome.FailureNowUsesUpCards, 409, "errors.failureNowUsesUpCards")]
    [InlineData(WorkbenchAnswerOutcome.TooManyStarts, 429, "errors.tooManyWorkbenchAttempts")]
    [InlineData(WorkbenchAnswerOutcome.Stopped, 410, "errors.workbenchAttemptStopped")]
    [InlineData(WorkbenchAnswerOutcome.ConcurrentChange, 409, "errors.concurrentChange")]
    public void OutcomeHasItsStableCode(WorkbenchAnswerOutcome outcome, int statusCode, string code)
    {
        var exception = WorkbenchErrors.ToApiException(outcome);

        Assert.Equal(new { StatusCode = statusCode, Code = code }, new { exception.StatusCode, exception.Code });
    }

    [Fact]
    public void SuccessIsNotAnError() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => WorkbenchErrors.ToApiException(WorkbenchAnswerOutcome.Succeeded));

    [Fact]
    public void EveryOutcomeButSuccessHasACode()
    {
        var outcomes = Enum.GetValues<WorkbenchAnswerOutcome>().Where(outcome => outcome != WorkbenchAnswerOutcome.Succeeded);

        Assert.All(outcomes, outcome => WorkbenchErrors.ToApiException(outcome));
    }
}
