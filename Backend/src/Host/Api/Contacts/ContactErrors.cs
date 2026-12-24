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
    public const string ContactCanBeLinked = "errors.contactCanBeLinked";

    /// <summary>The error detail keys naming the contact that <b>Add to contacts</b> can link instead.</summary>
    public const string ContactIdsErrorKey = "contactIds";
    public const string VersionsErrorKey = "versions";

    public static ApiException ToApiException(ContactResult<SavedContact> result) =>
        result is { Outcome: ContactOutcome.LinkableContactExists, Value: { } linkable }
            ? new ApiException(StatusCodes.Status409Conflict, ContactCanBeLinked, ContactCanBeLinked,
                new Dictionary<string, IReadOnlyList<string>>
                {
                    [ContactIdsErrorKey] = [linkable.ContactId.ToString("D")],
                    [VersionsErrorKey] = [linkable.Version.ToString(System.Globalization.CultureInfo.InvariantCulture)]
                })
            : ToApiException(result.Outcome);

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
            ContactOutcome.LinkableContactExists => Create(StatusCodes.Status409Conflict, ContactCanBeLinked),
            _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A successful outcome is not an error.")
        };

    private static ApiException Create(int statusCode, string code) => new(statusCode, code, code);
}
