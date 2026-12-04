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

    /// <summary>The sender or recipients listed in <see cref="MessageResult{T}.CharacterIds"/> do not exist.</summary>
    UnknownCharacters,

    /// <summary>The sender or recipients listed in <see cref="MessageResult{T}.CharacterIds"/> are archived.</summary>
    ArchivedCharacters,

    /// <summary>The message a reply answers does not exist.</summary>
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
    MessageIdInUse
}
