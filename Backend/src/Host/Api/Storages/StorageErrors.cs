using SciFiLarpNetwork.Backend.Api.Contacts;
using SciFiLarpNetwork.Backend.Api.DatapadReaders;
using SciFiLarpNetwork.Backend.Api.Datapads;
using SciFiLarpNetwork.Backend.Api.Encryption;
using SciFiLarpNetwork.Backend.Api.Messages;
using SciFiLarpNetwork.Backend.Api.News;
using SciFiLarpNetwork.Backend.Api.Skills;
using SciFiLarpNetwork.Backend.Application.Storages;

namespace SciFiLarpNetwork.Backend.Api.Storages;

/// <summary>
/// Maps Storage outcomes to stable Siren error codes. Each code is also its localization key. The request id and
/// other-device codes are shared with contacts.
/// </summary>
public static class StorageErrors
{
    public const string InvalidName = "errors.invalidStorageName";
    public const string InvalidBody = "errors.invalidStorageBody";
    public const string NameUsedInFolder = "errors.storageNameUsedInFolder";
    public const string UnknownFolder = "errors.unknownStorageFolder";
    public const string MoveIntoItself = "errors.storageMoveIntoItself";
    public const string FolderNotEmpty = "errors.storageFolderNotEmpty";
    public const string StorageFull = "errors.storageFull";
    public const string CopyLessProtected = "errors.copyLessProtected";

    public static ApiException ToApiException(StorageOutcome outcome) =>
        outcome switch
        {
            StorageOutcome.Closed => Create(StatusCodes.Status403Forbidden, ApiErrorCodes.Forbidden),
            StorageOutcome.NotFound => Create(StatusCodes.Status404NotFound, ApiErrorCodes.NotFound),
            StorageOutcome.InvalidRequestId => Create(StatusCodes.Status400BadRequest, ApiErrorCodes.Validation),
            StorageOutcome.InvalidName => Create(StatusCodes.Status400BadRequest, InvalidName),
            StorageOutcome.InvalidBody => Create(StatusCodes.Status400BadRequest, InvalidBody),
            StorageOutcome.MediaNotAllowed => Create(StatusCodes.Status400BadRequest, ContactErrors.PlayerMediaNotAllowed),
            StorageOutcome.MissingMediaText => Create(StatusCodes.Status400BadRequest, NewsErrors.MissingMediaText),
            StorageOutcome.InvalidMediaReference =>
                Create(StatusCodes.Status400BadRequest, NewsErrors.InvalidMediaReference),
            StorageOutcome.TooManyMedia => Create(StatusCodes.Status400BadRequest, DatapadErrors.TooManyMedia),
            StorageOutcome.UnknownMedia => Create(StatusCodes.Status400BadRequest, NewsErrors.UnknownMedia),
            StorageOutcome.OptionsOnPicture => Create(StatusCodes.Status400BadRequest, NewsErrors.OptionsOnPicture),
            StorageOutcome.NameUsedInFolder => Create(StatusCodes.Status409Conflict, NameUsedInFolder),
            StorageOutcome.UnknownFolder => Create(StatusCodes.Status409Conflict, UnknownFolder),
            StorageOutcome.MoveIntoItself => Create(StatusCodes.Status400BadRequest, MoveIntoItself),
            StorageOutcome.FolderNotEmpty => Create(StatusCodes.Status409Conflict, FolderNotEmpty),
            StorageOutcome.StorageFull => Create(StatusCodes.Status409Conflict, StorageFull),
            StorageOutcome.ChangedSinceRead => Create(StatusCodes.Status409Conflict, ContactErrors.ChangedOnAnotherDevice),
            StorageOutcome.RequestIdInUse => Create(StatusCodes.Status409Conflict, ContactErrors.RequestIdInUse),
            StorageOutcome.RequestCancelled => Create(StatusCodes.Status409Conflict, ContactErrors.RequestCancelled),
            StorageOutcome.ConcurrentChange => Create(StatusCodes.Status409Conflict, CatalogErrors.ConcurrentChange),
            StorageOutcome.NoSenderInbox => Create(StatusCodes.Status409Conflict, MessageErrors.NoSenderInbox),
            StorageOutcome.DatapadNoLongerWorks => DatapadReaderErrors.NoLongerWorks(),
            StorageOutcome.EncryptionProofInvalid =>
                Create(StatusCodes.Status409Conflict, EncryptionErrors.ProofInvalid),
            StorageOutcome.EncryptionLevelsChanged =>
                Create(StatusCodes.Status409Conflict, EncryptionErrors.LevelsChanged),
            StorageOutcome.EncryptionContentGrew => Create(StatusCodes.Status409Conflict, EncryptionErrors.ContentGrew),
            StorageOutcome.EncryptionNeeded => Create(StatusCodes.Status409Conflict, EncryptionErrors.Needed),
            StorageOutcome.CopyLessProtected => Create(StatusCodes.Status409Conflict, CopyLessProtected),
            _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A successful outcome is not an error.")
        };

    private static ApiException Create(int statusCode, string code) => new(statusCode, code, code);
}
