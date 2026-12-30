using System.Globalization;
using SciFiLarpNetwork.Backend.Api.Contacts;
using SciFiLarpNetwork.Backend.Api.Messages;
using SciFiLarpNetwork.Backend.Api.Skills;
using SciFiLarpNetwork.Backend.Api.Storages;
using SciFiLarpNetwork.Backend.Application.Encryption;

namespace SciFiLarpNetwork.Backend.Api.Encryption;

/// <summary>Maps the outcomes of encryption requests to stable Siren error codes, which are also localization keys.</summary>
public static class EncryptionErrors
{
    public const string RequestNotFound = "errors.encryptionRequestNotFound";
    public const string RequestExpired = "errors.encryptionRequestExpired";

    public const string LevelNotAllowed = "errors.encryptionLevelNotAllowed";

    /// <summary>The folder to move something into needs a higher level than the helper's own.</summary>
    public const string LevelTooLow = "errors.encryptionLevelTooLow";

    /// <summary>Less time has passed than the encryption game takes at least.</summary>
    public const string TooEarly = "errors.encryptionTooEarly";

    /// <summary>The encryption now takes longer than what was played for, because of added files or changed levels.</summary>
    public const string ContentGrew = "errors.encryptionContentGrew";

    /// <summary>A file can enter an encrypted folder only by an encryption.</summary>
    public const string Needed = "errors.encryptionNeeded";

    /// <summary>The owner's confirmation or send names a request that is not approved now.</summary>
    public const string ProofInvalid = "errors.encryptionProofInvalid";

    /// <summary>The levels a move or a confirmation carried are not the levels now.</summary>
    public const string LevelsChanged = "errors.encryptionLevelsChanged";

    /// <summary>An attached file is now above both the message's level and the level the sender saw.</summary>
    public const string AttachmentLevelsChanged = "errors.attachmentLevelsChanged";

    public static ApiException ToApiException<T>(EncryptionResult<T> result)
        where T : class =>
        result is { Outcome: EncryptionOutcome.LevelTooLow, NeededLevel: { } level }
            ? TooLow(level.ToString(CultureInfo.InvariantCulture))
            : ToApiException(result.Outcome);

    private static ApiException TooLow(string neededLevel) =>
        new(StatusCodes.Status403Forbidden, LevelTooLow, LevelTooLow,
            new Dictionary<string, IReadOnlyList<string>> { ["neededLevels"] = [neededLevel] },
            messageArguments: [neededLevel]);

    private static ApiException ToApiException(EncryptionOutcome outcome) =>
        outcome switch
        {
            EncryptionOutcome.NotFound => Create(StatusCodes.Status404NotFound, ApiErrorCodes.NotFound),
            EncryptionOutcome.StorageClosed => Create(StatusCodes.Status403Forbidden, ApiErrorCodes.Forbidden),
            EncryptionOutcome.NoInbox => Create(StatusCodes.Status409Conflict, MessageErrors.NoSenderInbox),
            EncryptionOutcome.UnknownCode => Create(StatusCodes.Status404NotFound, RequestNotFound),
            EncryptionOutcome.NoLongerValid => Create(StatusCodes.Status410Gone, RequestExpired),
            EncryptionOutcome.LevelNotAllowed => Create(StatusCodes.Status403Forbidden, LevelNotAllowed),
            EncryptionOutcome.TooEarly => Create(StatusCodes.Status409Conflict, TooEarly),
            EncryptionOutcome.NameUsedInFolder => Create(StatusCodes.Status409Conflict, StorageErrors.NameUsedInFolder),
            EncryptionOutcome.NotNeeded => Create(StatusCodes.Status409Conflict, LevelsChanged),
            EncryptionOutcome.InvalidRequestId => Create(StatusCodes.Status400BadRequest, ApiErrorCodes.Validation),
            EncryptionOutcome.RequestIdInUse => Create(StatusCodes.Status409Conflict, ContactErrors.RequestIdInUse),
            EncryptionOutcome.RequestCancelled => Create(StatusCodes.Status409Conflict, ContactErrors.RequestCancelled),
            EncryptionOutcome.ConcurrentChange =>
                Create(StatusCodes.Status409Conflict, CatalogErrors.ConcurrentChange),
            _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A successful outcome is not an error.")
        };

    private static ApiException Create(int statusCode, string code) => new(statusCode, code, code);
}
