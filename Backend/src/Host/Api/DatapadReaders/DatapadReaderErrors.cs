using SciFiLarpNetwork.Backend.Api.Breaches;
using SciFiLarpNetwork.Backend.Api.Contacts;
using SciFiLarpNetwork.Backend.Api.Datapads;
using SciFiLarpNetwork.Backend.Api.Encryption;
using SciFiLarpNetwork.Backend.Api.ScannedCards;
using SciFiLarpNetwork.Backend.Api.Skills;
using SciFiLarpNetwork.Backend.Application.Datapads;

namespace SciFiLarpNetwork.Backend.Api.DatapadReaders;

/// <summary>Maps the outcomes of reading a datapad to stable Siren error codes, which are also localization keys.</summary>
public static class DatapadReaderErrors
{
    public const string NotADatapad = "errors.notADatapad";
    public const string TooManyAccessCodeAttempts = "errors.tooManyAccessCodeAttempts";
    public const string DatapadNoLongerWorks = "errors.datapadNoLongerWorks";

    public const string DatapadReadOnly = "errors.datapadReadOnly";

    public const string DatapadFull = "errors.datapadFull";
    public const string DatapadEncrypted = "errors.datapadEncrypted";

    public static ApiException NoLongerWorks() => Create(StatusCodes.Status410Gone, DatapadNoLongerWorks);

    public static ApiException ToApiException(DatapadReaderOutcome outcome) =>
        outcome switch
        {
            DatapadReaderOutcome.CodeNotRecognized => ScannedCardErrors.NotRecognized(),
            DatapadReaderOutcome.NotADatapad => Create(StatusCodes.Status409Conflict, NotADatapad),
            DatapadReaderOutcome.TooManyAttempts =>
                Create(StatusCodes.Status429TooManyRequests, TooManyAccessCodeAttempts),
            DatapadReaderOutcome.NoLongerWorks => NoLongerWorks(),
            DatapadReaderOutcome.FileNotFound => Create(StatusCodes.Status404NotFound, ApiErrorCodes.NotFound),
            DatapadReaderOutcome.ReadOnly => Create(StatusCodes.Status409Conflict, DatapadReadOnly),
            DatapadReaderOutcome.Encrypted => Create(StatusCodes.Status409Conflict, DatapadEncrypted),
            DatapadReaderOutcome.Full => Create(StatusCodes.Status409Conflict, DatapadFull),
            DatapadReaderOutcome.BreachEnded => BreachErrors.Ended(),
            DatapadReaderOutcome.ChangedSinceRead =>
                Create(StatusCodes.Status409Conflict, ContactErrors.ChangedOnAnotherDevice),
            DatapadReaderOutcome.LevelNotAllowed =>
                Create(StatusCodes.Status403Forbidden, EncryptionErrors.LevelNotAllowed),
            DatapadReaderOutcome.EncryptionTooEarly => Create(StatusCodes.Status409Conflict, EncryptionErrors.TooEarly),
            DatapadReaderOutcome.EncryptionContentGrew =>
                Create(StatusCodes.Status409Conflict, EncryptionErrors.ContentGrew),
            DatapadReaderOutcome.FolderNotEmpty => Create(StatusCodes.Status409Conflict, DatapadErrors.FolderNotEmpty),
            DatapadReaderOutcome.InvalidRequestId => Create(StatusCodes.Status400BadRequest, ApiErrorCodes.Validation),
            DatapadReaderOutcome.RequestIdInUse => Create(StatusCodes.Status409Conflict, ContactErrors.RequestIdInUse),
            DatapadReaderOutcome.RequestCancelled => Create(StatusCodes.Status409Conflict, ContactErrors.RequestCancelled),
            DatapadReaderOutcome.ConcurrentChange => Create(StatusCodes.Status409Conflict, CatalogErrors.ConcurrentChange),
            _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A successful outcome is not an error.")
        };

    private static ApiException Create(int statusCode, string code) => new(statusCode, code, code);
}
