using SciFiLarpNetwork.Backend.Api.CharacterCards;
using SciFiLarpNetwork.Backend.Api.Contacts;
using SciFiLarpNetwork.Backend.Api.Encryption;
using SciFiLarpNetwork.Backend.Api.News;
using SciFiLarpNetwork.Backend.Api.Skills;
using SciFiLarpNetwork.Backend.Application.Messages;

namespace SciFiLarpNetwork.Backend.Api.Messages;

/// <summary>Maps message outcomes to stable Siren error codes. Each code is also its localization key.</summary>
public static class MessageErrors
{
    public const string InvalidMessageId = "errors.invalidMessageId";
    public const string InvalidMessageTitle = "errors.invalidMessageTitle";
    public const string InvalidMessageBody = "errors.invalidMessageBody";
    public const string NoRecipients = "errors.noRecipients";
    public const string TooManyRecipients = "errors.tooManyRecipients";
    public const string UnknownInboxes = "errors.unknownInboxes";
    public const string ClosedSenderInbox = "errors.closedSenderInbox";
    public const string NoSenderInbox = "errors.noSenderInbox";
    public const string ArchivedCharacters = "errors.archivedCharacters";
    public const string InvalidAddresses = "errors.invalidAddresses";
    public const string UnknownReplySource = "errors.unknownReplySource";
    public const string MessageIdInUse = "errors.messageIdInUse";
    public const string ContactNotFound = "errors.contactNotFound";

    public const string AttachmentNotFound = "errors.attachmentNotFound";

    /// <summary>The error detail key listing the attached files an error is about.</summary>
    public const string FileIdsErrorKey = "fileIds";

    /// <summary>The error detail key listing the inboxes an error is about.</summary>
    public const string InboxIdsErrorKey = "inboxIds";

    /// <summary>The error detail key listing the addresses an error is about.</summary>
    public const string AddressesErrorKey = "addresses";

    public static ApiException ToApiException<T>(MessageResult<T> result)
        where T : class =>
        result.Outcome switch
        {
            MessageOutcome.NotFound => Create(StatusCodes.Status404NotFound, ApiErrorCodes.NotFound),
            MessageOutcome.InvalidMessageId => Create(StatusCodes.Status400BadRequest, InvalidMessageId),
            MessageOutcome.InvalidTitle => Create(StatusCodes.Status400BadRequest, InvalidMessageTitle),
            MessageOutcome.InvalidBody => Create(StatusCodes.Status400BadRequest, InvalidMessageBody),
            MessageOutcome.NoRecipients => Create(StatusCodes.Status400BadRequest, NoRecipients),
            MessageOutcome.TooManyRecipients => Create(StatusCodes.Status400BadRequest, TooManyRecipients),
            MessageOutcome.UnknownInboxes =>
                WithSubjects(StatusCodes.Status400BadRequest, UnknownInboxes, InboxIdsErrorKey, result.Subjects),
            MessageOutcome.ClosedSenderInbox => Create(StatusCodes.Status409Conflict, ClosedSenderInbox),
            MessageOutcome.NoSenderInbox => Create(StatusCodes.Status409Conflict, NoSenderInbox),
            MessageOutcome.ArchivedCharacters => WithSubjects(StatusCodes.Status409Conflict, ArchivedCharacters,
                CharacterCardErrors.CharacterIdsErrorKey, result.Subjects),
            MessageOutcome.InvalidAddresses =>
                WithSubjects(StatusCodes.Status400BadRequest, InvalidAddresses, AddressesErrorKey, result.Subjects),
            MessageOutcome.UnknownReplySource => Create(StatusCodes.Status400BadRequest, UnknownReplySource),
            MessageOutcome.ExternalImage => Create(StatusCodes.Status400BadRequest, NewsErrors.ExternalImage),
            MessageOutcome.MissingMediaText => Create(StatusCodes.Status400BadRequest, NewsErrors.MissingMediaText),
            MessageOutcome.InvalidMediaReference => Create(StatusCodes.Status400BadRequest, NewsErrors.InvalidMediaReference),
            MessageOutcome.TooManyMedia => Create(StatusCodes.Status400BadRequest, NewsErrors.TooManyMedia),
            MessageOutcome.UnknownMedia => Create(StatusCodes.Status400BadRequest, NewsErrors.UnknownMedia),
            MessageOutcome.OptionsOnPicture => Create(StatusCodes.Status400BadRequest, NewsErrors.OptionsOnPicture),
            MessageOutcome.MessageIdInUse => Create(StatusCodes.Status409Conflict, MessageIdInUse),
            MessageOutcome.InvalidRequestId => Create(StatusCodes.Status400BadRequest, ApiErrorCodes.Validation),
            MessageOutcome.RequestIdInUse => Create(StatusCodes.Status409Conflict, ContactErrors.RequestIdInUse),
            MessageOutcome.RequestCancelled => Create(StatusCodes.Status409Conflict, ContactErrors.RequestCancelled),
            MessageOutcome.ContactNotFound => WithSubjects(StatusCodes.Status409Conflict, ContactNotFound,
                ContactErrors.ContactIdsErrorKey, result.Subjects),
            MessageOutcome.InvalidAttachments => Create(StatusCodes.Status400BadRequest, ApiErrorCodes.Validation),
            MessageOutcome.AttachmentNotFound => WithSubjects(StatusCodes.Status409Conflict, AttachmentNotFound,
                FileIdsErrorKey, result.Subjects),
            MessageOutcome.EncryptionProofInvalid =>
                Create(StatusCodes.Status409Conflict, EncryptionErrors.ProofInvalid),
            MessageOutcome.AttachmentLevelsChanged => WithSubjects(StatusCodes.Status409Conflict,
                EncryptionErrors.AttachmentLevelsChanged, FileIdsErrorKey, result.Subjects),
            MessageOutcome.EncryptionLevelsChanged =>
                Create(StatusCodes.Status409Conflict, EncryptionErrors.LevelsChanged),
            MessageOutcome.ConcurrentChange => Create(StatusCodes.Status409Conflict, CatalogErrors.ConcurrentChange),
            MessageOutcome.PlayerMediaNotAllowed =>
                Create(StatusCodes.Status400BadRequest, ContactErrors.PlayerMediaNotAllowed),
            _ => throw new ArgumentOutOfRangeException(nameof(result), result.Outcome, "A successful outcome is not an error.")
        };

    public static T Unwrap<T>(MessageResult<T> result)
        where T : class =>
        result.Outcome == MessageOutcome.Succeeded && result.Value is { } value
            ? value
            : throw ToApiException(result);

    private static ApiException Create(int statusCode, string code) => new(statusCode, code, code);

    private static ApiException WithSubjects(int statusCode, string code, string key, IReadOnlyList<string> subjects) =>
        new(statusCode, code, code, new Dictionary<string, IReadOnlyList<string>> { [key] = subjects });
}
