using SciFiLarpNetwork.Backend.Api.Messages;
using SciFiLarpNetwork.Backend.Api.Skills;
using SciFiLarpNetwork.Backend.Application.Contacts;

namespace SciFiLarpNetwork.Backend.Api.Contacts;

/// <summary>Maps contact outcomes to stable Siren error codes. Each code is also its localization key.</summary>
public static class ContactErrors
{
    public const string InvalidName = "errors.invalidName";
    public const string InvalidAddress = "errors.invalidContactAddress";
    public const string InvalidNotes = "errors.invalidNotes";
    public const string PlayerMediaNotAllowed = "errors.playerMediaNotAllowed";
    public const string ContactAlreadyExists = "errors.contactAlreadyExists";
    public const string TooManyContacts = "errors.tooManyContacts";
    public const string ChangedOnAnotherDevice = "errors.changedOnAnotherDevice";
    public const string RequestIdInUse = "errors.requestIdInUse";
    public const string RequestCancelled = "errors.requestCancelled";

    public static ApiException ToApiException(ContactOutcome outcome) =>
        outcome switch
        {
            ContactOutcome.NoInbox => Create(StatusCodes.Status409Conflict, MessageErrors.NoSenderInbox),
            ContactOutcome.NotFound => Create(StatusCodes.Status404NotFound, ApiErrorCodes.NotFound),
            ContactOutcome.InvalidRequestId => Create(StatusCodes.Status400BadRequest, ApiErrorCodes.Validation),
            ContactOutcome.InvalidName => Create(StatusCodes.Status400BadRequest, InvalidName),
            ContactOutcome.InvalidAddress => Create(StatusCodes.Status400BadRequest, InvalidAddress),
            ContactOutcome.InvalidNotes => Create(StatusCodes.Status400BadRequest, InvalidNotes),
            ContactOutcome.MediaNotAllowed => Create(StatusCodes.Status400BadRequest, PlayerMediaNotAllowed),
            ContactOutcome.AddressAlreadyUsed => Create(StatusCodes.Status409Conflict, ContactAlreadyExists),
            ContactOutcome.TooManyContacts => Create(StatusCodes.Status409Conflict, TooManyContacts),
            ContactOutcome.ChangedSinceRead => Create(StatusCodes.Status409Conflict, ChangedOnAnotherDevice),
            ContactOutcome.RequestIdInUse => Create(StatusCodes.Status409Conflict, RequestIdInUse),
            ContactOutcome.RequestCancelled => Create(StatusCodes.Status409Conflict, RequestCancelled),
            ContactOutcome.ConcurrentChange => Create(StatusCodes.Status409Conflict, CatalogErrors.ConcurrentChange),
            _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A successful outcome is not an error.")
        };

    private static ApiException Create(int statusCode, string code) => new(statusCode, code, code);
}
