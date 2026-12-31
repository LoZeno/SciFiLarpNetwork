namespace SciFiLarpNetwork.Backend.Application.Breaches;

public enum BreachStoryOutcome
{
    Succeeded,
    BreachEnded,

    /// <summary>The story is not active now on the breached network, whether or not it exists.</summary>
    NotFound,

    /// <summary>The hacker has not won the story's challenge in this breach, or its difficulty was raised since.</summary>
    Locked,

    /// <summary>The hacker's level is below the minimum planting level (SPEC-56).</summary>
    PlantingNotAllowed,

    /// <summary>The hacker has no won challenge left to plant a story with in this breach.</summary>
    PlantingLocked,

    /// <summary>The hacker's last planted story is still online on the network.</summary>
    PlantedStoryLive,

    InvalidRequestId,
    InvalidTitle,
    InvalidByline,
    InvalidBody,

    /// <summary>The body places a picture or video that the story does not already have.</summary>
    MediaNotAllowed,

    MissingMediaText,
    InvalidMediaReference,
    TooManyMedia,
    UnknownMedia,
    OptionsOnPicture,

    /// <summary>Someone else changed the story since the hacker read it.</summary>
    ChangedSinceRead,

    RequestIdInUse,
    RequestCancelled,

    /// <summary>Other changes kept winning the commit; nothing was saved.</summary>
    ConcurrentChange
}
