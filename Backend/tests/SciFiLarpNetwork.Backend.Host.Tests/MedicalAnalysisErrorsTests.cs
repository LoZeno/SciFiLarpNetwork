using SciFiLarpNetwork.Backend.Api.MedicalAnalyses;
using SciFiLarpNetwork.Backend.Application.MedicalAnalyses;

namespace SciFiLarpNetwork.Backend.Tests.Host;

public sealed class MedicalAnalysisErrorsTests
{
    [Theory]
    [InlineData(MedicalAnalysisOutcome.InvalidRequestId, 400, "errors.validation")]
    [InlineData(MedicalAnalysisOutcome.RequestIdInUse, 409, "errors.requestIdInUse")]
    [InlineData(MedicalAnalysisOutcome.InvalidSampleCode, 400, "errors.invalidSampleCode")]
    [InlineData(MedicalAnalysisOutcome.TooManyStarts, 429, "errors.tooManyAnalysisAttempts")]
    [InlineData(MedicalAnalysisOutcome.Stopped, 410, "errors.analysisStopped")]
    [InlineData(MedicalAnalysisOutcome.ConcurrentChange, 409, "errors.concurrentChange")]
    public void OutcomeHasItsStableCode(MedicalAnalysisOutcome outcome, int statusCode, string code)
    {
        var exception = MedicalAnalysisErrors.ToApiException(outcome);

        Assert.Equal(new { StatusCode = statusCode, Code = code }, new { exception.StatusCode, exception.Code });
    }

    [Fact]
    public void SuccessIsNotAnError() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => MedicalAnalysisErrors.ToApiException(MedicalAnalysisOutcome.Succeeded));
}
