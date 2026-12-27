using SciFiLarpNetwork.Backend.Api;
using SciFiLarpNetwork.Backend.Api.HackingPlugs;
using SciFiLarpNetwork.Backend.Application.HackingPlugs;
using SciFiLarpNetwork.Backend.Domain.HackingPlugs;

namespace SciFiLarpNetwork.Backend.Tests.Host;

public sealed class HackingPlugErrorsTests
{
    [Theory]
    [InlineData(PlugOutcome.NotFound, 404, "errors.notFound")]
    [InlineData(PlugOutcome.StaleVersion, 409, "errors.staleVersion")]
    [InlineData(PlugOutcome.InvalidPlugId, 400, "errors.invalidPlugId")]
    [InlineData(PlugOutcome.PlugIdInUse, 409, "errors.plugIdInUse")]
    [InlineData(PlugOutcome.InvalidName, 400, "errors.invalidName")]
    [InlineData(PlugOutcome.NameAlreadyUsed, 409, "errors.nameAlreadyUsed")]
    [InlineData(PlugOutcome.InvalidLevel, 400, "errors.invalidPlugLevel")]
    [InlineData(PlugOutcome.InvalidBoost, 400, "errors.invalidPlugBoost")]
    [InlineData(PlugOutcome.InvalidCeiling, 400, "errors.invalidPlugCeiling")]
    [InlineData(PlugOutcome.InvalidRemainingUses, 400, "errors.invalidPlugUses")]
    public void OutcomeHasItsStableCode(PlugOutcome outcome, int statusCode, string code)
    {
        var exception = HackingPlugErrors.ToApiException(outcome);

        Assert.Equal(new { StatusCode = statusCode, Code = code }, new { exception.StatusCode, exception.Code });
    }

    [Theory]
    [InlineData(PlugUseRefusal.HackingNotAllowed, 403, "errors.hackingNotAllowed")]
    [InlineData(PlugUseRefusal.TargetTakesNoPlug, 400, "errors.plugNotAccepted")]
    [InlineData(PlugUseRefusal.UnknownPlug, 400, "errors.plugUnknown")]
    [InlineData(PlugUseRefusal.PlugArchived, 409, "errors.plugArchived")]
    [InlineData(PlugUseRefusal.PlugExhausted, 409, "errors.plugExhausted")]
    [InlineData(PlugUseRefusal.PlugTooWeak, 409, "errors.plugNotApplicable")]
    public void RefusalHasItsStableCode(PlugUseRefusal refusal, int statusCode, string code)
    {
        var exception = HackingPlugErrors.ToApiException(refusal);

        Assert.Equal(new { StatusCode = statusCode, Code = code }, new { exception.StatusCode, exception.Code });
    }

    [Fact]
    public void SuccessIsNotAnError() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => HackingPlugErrors.ToApiException(PlugOutcome.Succeeded));

    [Fact]
    public void UnwrapReturnsTheValueOfASuccess() =>
        Assert.Equal("saved", HackingPlugErrors.Unwrap(new PlugResult<string>(PlugOutcome.Succeeded, "saved")));

    [Fact]
    public void UnwrapThrowsTheErrorOfAFailure() =>
        Assert.Equal("errors.plugIdInUse",
            Assert.Throws<ApiException>(() =>
                HackingPlugErrors.Unwrap(new PlugResult<string>(PlugOutcome.PlugIdInUse, null))).Code);
}
