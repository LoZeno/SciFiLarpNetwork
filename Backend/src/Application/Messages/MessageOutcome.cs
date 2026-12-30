namespace SciFiLarpNetwork.Backend.Application.Messages;

public enum MessageOutcome
{
    Succeeded,
    NotFound,

    /// <summary>The client must give the message an identifier that is not empty.</summary>
    InvalidMessageId,

    InvalidTitle,
    InvalidBody,
    NoRecipients,

    /// <summary>A message holds at most 200 recipients.</summary>
    TooManyRecipients,

    /// <summary>The inboxes listed in <see cref="MessageResult{T}.Subjects"/> do not exist.</summary>
    UnknownInboxes,

    /// <summary>The sender inbox is closed.</summary>
    ClosedSenderInbox,

    /// <summary>The signed-in character has no inbox on the network it is signed in to.</summary>
    NoSenderInbox,

    /// <summary>The sender inbox belongs to the archived character listed in <see cref="MessageResult{T}.Subjects"/>.</summary>
    ArchivedCharacters,

    /// <summary>The addresses listed in <see cref="MessageResult{T}.Subjects"/> are not well formed.</summary>
    InvalidAddresses,

    /// <summary>
    /// The message a reply answers does not exist or, for a player, never reached the sender's inbox; the two are not told
    /// apart.
    /// </summary>
    UnknownReplySource,

    /// <summary>An image of the body points outside the media library.</summary>
    ExternalImage,

    /// <summary>A picture or video of the body has no text for people who cannot see it.</summary>
    MissingMediaText,

    /// <summary>A <c>media:</c> address of the body is malformed, or has an unknown or repeated option.</summary>
    InvalidMediaReference,

    /// <summary>The body places more than 10 pictures and videos.</summary>
    TooManyMedia,

    /// <summary>The body names media that is not in the library.</summary>
    UnknownMedia,

    /// <summary>The body gives video options to a picture.</summary>
    OptionsOnPicture,

    /// <summary>The identifier already names a different message, or another stream.</summary>
    MessageIdInUse,

    /// <summary>A player's request must carry a client request id that is not empty.</summary>
    InvalidRequestId,

    /// <summary>The client request id was already used for a different send.</summary>
    RequestIdInUse,

    /// <summary>The client request id was closed before this copy of the send arrived, so it never sends.</summary>
    RequestCancelled,

    /// <summary>A player-written body places a picture or video.</summary>
    PlayerMediaNotAllowed,

    /// <summary>
    /// The picked contacts listed in <see cref="MessageResult{T}.Subjects"/> were removed, lost their inbox link, or were
    /// linked again, since the draft showed them.
    /// </summary>
    ContactNotFound,

    /// <summary>More than 5 files are attached, or an attached file identifier is empty.</summary>
    InvalidAttachments,

    /// <summary>
    /// The attached files listed in <see cref="MessageResult{T}.Subjects"/> are no longer in the sender's Storage, so
    /// nothing was sent.
    /// </summary>
    AttachmentNotFound,

    /// <summary>The encryption request is not approved now, or was made for something else.</summary>
    EncryptionProofInvalid,

    /// <summary>
    /// The attached files listed in <see cref="MessageResult{T}.Subjects"/> now have a level above both the message's and
    /// the one the sender saw. Nothing was sent, and an approved encryption request stays usable.
    /// </summary>
    AttachmentLevelsChanged,

    /// <summary>The level of the inbox changed since the owner saw it. Nothing was saved, and the approval stays usable.</summary>
    EncryptionLevelsChanged,

    /// <summary>Other changes were saved first every time; nothing was saved.</summary>
    ConcurrentChange
}
