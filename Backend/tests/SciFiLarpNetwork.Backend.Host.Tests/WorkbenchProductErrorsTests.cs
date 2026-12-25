using SciFiLarpNetwork.Backend.Api.WorkbenchProducts;
using SciFiLarpNetwork.Backend.Application.Workbenches;

namespace SciFiLarpNetwork.Backend.Tests.Host;

public sealed class WorkbenchProductErrorsTests
{
    [Theory]
    [InlineData(WorkbenchProductOutcome.InvalidRequestId, 400, "errors.validation")]
    [InlineData(WorkbenchProductOutcome.RequestIdInUse, 409, "errors.requestIdInUse")]
    [InlineData(WorkbenchProductOutcome.RequestCancelled, 409, "errors.requestCancelled")]
    [InlineData(WorkbenchProductOutcome.NotFound, 404, "errors.notFound")]
    [InlineData(WorkbenchProductOutcome.AlreadyPrinted, 409, "errors.productAlreadyPrinted")]
    [InlineData(WorkbenchProductOutcome.NotPrinted, 409, "errors.productNotPrinted")]
    [InlineData(WorkbenchProductOutcome.AlreadyHandedOver, 409, "errors.productAlreadyHandedOver")]
    [InlineData(WorkbenchProductOutcome.Cancelled, 409, "errors.productCancelled")]
    [InlineData(WorkbenchProductOutcome.WrongPickupCode, 400, "errors.wrongPickupCode")]
    [InlineData(WorkbenchProductOutcome.ConcurrentChange, 409, "errors.concurrentChange")]
    public void OutcomeHasItsStableCode(WorkbenchProductOutcome outcome, int statusCode, string code)
    {
        var exception = WorkbenchProductErrors.ToApiException(outcome);

        Assert.Equal(new { StatusCode = statusCode, Code = code }, new { exception.StatusCode, exception.Code });
    }

    [Fact]
    public void SuccessIsNotAnError() =>
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            WorkbenchProductErrors.ToApiException(WorkbenchProductOutcome.Succeeded));

    [Fact]
    public void EveryOutcomeButSuccessHasACode()
    {
        var outcomes = Enum.GetValues<WorkbenchProductOutcome>().Where(outcome => outcome != WorkbenchProductOutcome.Succeeded);

        Assert.All(outcomes, outcome => WorkbenchProductErrors.ToApiException(outcome));
    }
}
