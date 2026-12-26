using SciFiLarpNetwork.Backend.Api.Contacts;
using SciFiLarpNetwork.Backend.Api.ScannedCards;
using SciFiLarpNetwork.Backend.Api.Skills;
using SciFiLarpNetwork.Backend.Application.Workbenches;

namespace SciFiLarpNetwork.Backend.Api.Workbenches;

/// <summary>Maps the refusals of a workbench to stable Siren error codes, which are also localization keys.</summary>
public static class WorkbenchErrors
{
    public const string CardAlreadyOnBench = "errors.cardAlreadyOnBench";
    public const string CardUsedUp = "errors.cardUsedUp";
    public const string WrongCardKind = "errors.wrongCardKind";
    public const string BenchCardUsedUp = "errors.benchCardUsedUp";
    public const string FailureNowUsesUpCards = "errors.failureNowUsesUpCards";
    public const string TooManyWorkbenchAttempts = "errors.tooManyWorkbenchAttempts";
    public const string WorkbenchAttemptStopped = "errors.workbenchAttemptStopped";

    /// <summary>The error detail listing the used-up cards of the player's own bench.</summary>
    public const string CardIdsErrorKey = "cardIds";

    public static ApiException ToApiException(WorkbenchAttemptAnswer answer) =>
        answer.Outcome == WorkbenchAnswerOutcome.BenchCardsUsedUp
            ? new ApiException(StatusCodes.Status409Conflict, BenchCardUsedUp, BenchCardUsedUp,
                new Dictionary<string, IReadOnlyList<string>>
                {
                    [CardIdsErrorKey] = [.. answer.UsedUpCardIds.Select(id => id.ToString("D"))]
                })
            : ToApiException(answer.Outcome);

    public static ApiException ToApiException(WorkbenchAnswerOutcome outcome) =>
        outcome switch
        {
            WorkbenchAnswerOutcome.InvalidRequestId or WorkbenchAnswerOutcome.InvalidCardCount =>
                Create(StatusCodes.Status400BadRequest, ApiErrorCodes.Validation),
            WorkbenchAnswerOutcome.RequestIdInUse => Create(StatusCodes.Status409Conflict, ContactErrors.RequestIdInUse),
            WorkbenchAnswerOutcome.RequestCancelled => Create(StatusCodes.Status409Conflict, ContactErrors.RequestCancelled),
            WorkbenchAnswerOutcome.CodeNotRecognized => ScannedCardErrors.NotRecognized(),
            WorkbenchAnswerOutcome.WrongCardKind => Create(StatusCodes.Status409Conflict, WrongCardKind),
            WorkbenchAnswerOutcome.CardUsedUp => Create(StatusCodes.Status409Conflict, CardUsedUp),
            WorkbenchAnswerOutcome.CardAlreadyOnBench => Create(StatusCodes.Status409Conflict, CardAlreadyOnBench),
            WorkbenchAnswerOutcome.BenchCardsUsedUp => Create(StatusCodes.Status409Conflict, BenchCardUsedUp),
            WorkbenchAnswerOutcome.FailureNowUsesUpCards => Create(StatusCodes.Status409Conflict, FailureNowUsesUpCards),
            WorkbenchAnswerOutcome.TooManyStarts =>
                Create(StatusCodes.Status429TooManyRequests, TooManyWorkbenchAttempts),
            WorkbenchAnswerOutcome.Stopped => Create(StatusCodes.Status410Gone, WorkbenchAttemptStopped),
            WorkbenchAnswerOutcome.ConcurrentChange =>
                Create(StatusCodes.Status409Conflict, CatalogErrors.ConcurrentChange),
            _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A successful outcome is not an error.")
        };

    private static ApiException Create(int statusCode, string code) => new(statusCode, code, code);
}
