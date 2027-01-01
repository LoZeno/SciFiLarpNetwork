namespace SciFiLarpNetwork.Backend.Application.HackingChallenges;

public enum ChallengeRefusal
{
    InvalidRequestId,
    RequestIdInUse,

    /// <summary>The client closed the request before this copy of it arrived.</summary>
    RequestCancelled,

    /// <summary>The character has no Access Hacking.</summary>
    HackingNotAllowed,

    /// <summary>The character has no Access Cybersecurity, which tracking a hacker needs.</summary>
    TrackingNotAllowed,

    /// <summary>The character's skills do not let them hack through a bridge (SPEC-50).</summary>
    RemoteHackingNotAllowed,

    /// <summary>No registered device joins the network to hack with the one the character is signed in to.</summary>
    BridgeGone,

    /// <summary>The target is inside a breached network, and the remote breach of the signed-in character is over.</summary>
    BreachEnded,

    /// <summary>The target does not exist, or the character cannot reach it.</summary>
    TargetNotFound,

    /// <summary>The character is in another challenge.</summary>
    AlreadyRunning,

    /// <summary>The character failed on this target a short time ago.</summary>
    Cooldown,

    PlugRefused,

    /// <summary>The character started too many challenges within a minute.</summary>
    TooManyStarts,

    /// <summary>The challenge was won, but the target was gone or harder by then, so nothing opened.</summary>
    TargetChanged,

    /// <summary>Tracking has nothing left to find, at the start of a challenge or when it was won.</summary>
    NothingToTrack,

    /// <summary>The hacker's level is below the minimum planting level (SPEC-56).</summary>
    PlantingNotAllowed,

    /// <summary>The hacker's last planted story is still online on the network.</summary>
    PlantedStoryLive,

    /// <summary>The challenge is not the latest one of this character in this session.</summary>
    ChallengeNotFound,

    InvalidKeys,

    /// <summary>Keys before this group never arrived.</summary>
    KeysMissing,

    ConcurrentChange
}
