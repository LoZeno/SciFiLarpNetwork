using SciFiLarpNetwork.Backend.Api;
using SciFiLarpNetwork.Backend.Api.Conditions;
using SciFiLarpNetwork.Backend.Application.Conditions;

namespace SciFiLarpNetwork.Backend.Tests.Host;

public sealed class ConditionErrorsTests
{
    [Theory]
    [InlineData(ConditionOutcome.NotFound, 404, "errors.notFound")]
    [InlineData(ConditionOutcome.StaleVersion, 409, "errors.staleVersion")]
    [InlineData(ConditionOutcome.NameAlreadyUsed, 409, "errors.nameAlreadyUsed")]
    [InlineData(ConditionOutcome.InvalidName, 400, "errors.invalidName")]
    [InlineData(ConditionOutcome.InvalidDescription, 400, "errors.invalidConditionDescription")]
    [InlineData(ConditionOutcome.InvalidSampleCode, 400, "errors.invalidSampleCode")]
    [InlineData(ConditionOutcome.SampleCodeAlreadyUsed, 409, "errors.sampleCodeAlreadyUsed")]
    [InlineData(ConditionOutcome.UnknownCondition, 400, "errors.unknownCondition")]
    [InlineData(ConditionOutcome.ConditionArchived, 400, "errors.conditionArchived")]
    [InlineData(ConditionOutcome.ConditionAlreadyAssigned, 409, "errors.conditionAlreadyAssigned")]
    [InlineData(ConditionOutcome.ConditionNotAssigned, 409, "errors.conditionNotAssigned")]
    public void OutcomeHasItsStableCode(ConditionOutcome outcome, int statusCode, string code)
    {
        var exception = ConditionErrors.ToApiException(outcome);

        Assert.Equal(new { StatusCode = statusCode, Code = code }, new { exception.StatusCode, exception.Code });
    }

    [Fact]
    public void SuccessIsNotAnError() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => ConditionErrors.ToApiException(ConditionOutcome.Succeeded));

    [Fact]
    public void UnwrapReturnsTheValueOfASuccess() =>
        Assert.Equal("saved", ConditionErrors.Unwrap(new ConditionResult<string>(ConditionOutcome.Succeeded, "saved")));

    [Fact]
    public void UnwrapThrowsTheErrorOfAFailure() =>
        Assert.Equal("errors.conditionArchived",
            Assert.Throws<ApiException>(() =>
                ConditionErrors.Unwrap(new ConditionResult<string>(ConditionOutcome.ConditionArchived, null))).Code);
}
