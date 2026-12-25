using SciFiLarpNetwork.Backend.Api.Conditions;
using SciFiLarpNetwork.Backend.Api.Contacts;
using SciFiLarpNetwork.Backend.Api.Skills;
using SciFiLarpNetwork.Backend.Application.MedicalAnalyses;

namespace SciFiLarpNetwork.Backend.Api.MedicalAnalyses;

/// <summary>Maps the outcomes of a medical analysis to stable Siren error codes, which are also localization keys.</summary>
public static class MedicalAnalysisErrors
{
    public const string TooManyAnalysisAttempts = "errors.tooManyAnalysisAttempts";
    public const string AnalysisStopped = "errors.analysisStopped";

    public static ApiException ToApiException(MedicalAnalysisOutcome outcome) =>
        outcome switch
        {
            MedicalAnalysisOutcome.InvalidRequestId => Create(StatusCodes.Status400BadRequest, ApiErrorCodes.Validation),
            MedicalAnalysisOutcome.RequestIdInUse => Create(StatusCodes.Status409Conflict, ContactErrors.RequestIdInUse),
            MedicalAnalysisOutcome.InvalidSampleCode =>
                Create(StatusCodes.Status400BadRequest, ConditionErrors.InvalidSampleCode),
            MedicalAnalysisOutcome.TooManyStarts =>
                Create(StatusCodes.Status429TooManyRequests, TooManyAnalysisAttempts),
            MedicalAnalysisOutcome.Stopped => Create(StatusCodes.Status410Gone, AnalysisStopped),
            MedicalAnalysisOutcome.ConcurrentChange =>
                Create(StatusCodes.Status409Conflict, CatalogErrors.ConcurrentChange),
            _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A successful outcome is not an error.")
        };

    private static ApiException Create(int statusCode, string code) => new(statusCode, code, code);
}
