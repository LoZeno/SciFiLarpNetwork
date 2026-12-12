namespace SciFiLarpNetwork.Backend.Domain.Events.CharacterSessionEvents;

/// <summary>Why a character session ended.</summary>
public enum CharacterSessionEndReason
{
    /// <summary>The device opened a sign-in screen, which signs the previous character out.</summary>
    SignedOut,

    /// <summary>The device attempted a sign-in, which first ends its sessions.</summary>
    SignInAttempt,

    /// <summary>The session's game day ended.</summary>
    Expired,

    /// <summary>The sign-in rules no longer let the character in; the event names the refusal.</summary>
    Refused,

    /// <summary>The character's access card was printed again after the session started.</summary>
    CardPrintedAgain,

    /// <summary>The device check no longer opens the session's network.</summary>
    NetworkClosed,

    /// <summary>The session's device was unregistered.</summary>
    DeviceUnregistered
}
