using SciFiLarpNetwork.Backend.Api.Items;
using SciFiLarpNetwork.Backend.Api.Skills;
using SciFiLarpNetwork.Backend.Application.EventPrints;

namespace SciFiLarpNetwork.Backend.Api.EventPrints;

/// <summary>Maps event print outcomes to stable Siren error codes. Each code is also its localization key.</summary>
public static class EventPrintErrors
{
    public const string PrintListEventClosed = "errors.printListEventClosed";
    public const string InvalidPrintListCopyCount = "errors.invalidPrintListCopyCount";
    public const string UnknownPrintSubject = "errors.unknownPrintSubject";
    public const string PrintSubjectArchived = "errors.printSubjectArchived";
    public const string NotOnPrintList = "errors.notOnPrintList";
    public const string NothingToPrint = "errors.nothingToPrint";
    public const string UnknownPrintPart = "errors.unknownPrintPart";

    public static ApiException ToApiException(EventPrintOutcome outcome) =>
        outcome switch
        {
            EventPrintOutcome.NotFound => Create(StatusCodes.Status404NotFound, ApiErrorCodes.NotFound),
            EventPrintOutcome.EventClosed => Create(StatusCodes.Status409Conflict, PrintListEventClosed),
            EventPrintOutcome.InvalidCopyCount => Create(StatusCodes.Status400BadRequest, InvalidPrintListCopyCount),
            EventPrintOutcome.UnknownSubject => Create(StatusCodes.Status400BadRequest, UnknownPrintSubject),
            EventPrintOutcome.SubjectArchived => Create(StatusCodes.Status409Conflict, PrintSubjectArchived),
            EventPrintOutcome.NotOnPrintList => Create(StatusCodes.Status409Conflict, NotOnPrintList),
            EventPrintOutcome.ConcurrentChange => Create(StatusCodes.Status409Conflict, CatalogErrors.ConcurrentChange),
            EventPrintOutcome.InvalidRunId => Create(StatusCodes.Status400BadRequest, ItemErrors.InvalidPrintId),
            EventPrintOutcome.NothingToPrint => Create(StatusCodes.Status400BadRequest, NothingToPrint),
            EventPrintOutcome.UnknownPart => Create(StatusCodes.Status400BadRequest, UnknownPrintPart),
            _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A successful outcome is not an error.")
        };

    public static T Unwrap<T>(EventPrintResult<T> result)
        where T : class =>
        result.Outcome == EventPrintOutcome.Succeeded && result.Value is { } value
            ? value
            : throw ToApiException(result.Outcome);

    private static ApiException Create(int statusCode, string code) => new(statusCode, code, code);
}
