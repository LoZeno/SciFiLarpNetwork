namespace SciFiLarpNetwork.Backend.Domain.Breaches;

/// <summary>Why a hacking session ended, and with it the breach made in it.</summary>
public enum HackingSessionEndReason
{
    /// <summary>
    /// The hacker pressed <b>Leave</b>, or a sign-in screen was opened on the device. A remote breach also ends as this when
    /// the hacker signs out or opens another network.
    /// </summary>
    Left,

    /// <summary>Somebody signed in, or opened a new hacking access, on the device.</summary>
    DeviceTakenOver,

    /// <summary>The game day ended.</summary>
    Expired,

    /// <summary>The server heard nothing from the page for <see cref="BreachRules.MaximumSilence"/>.</summary>
    Silent,

    /// <summary>A sign-in rule stopped holding.</summary>
    Refused,

    CardPrintedAgain,

    CredentialsChanged,

    /// <summary>The device may no longer open the network, or the network was disabled.</summary>
    NetworkClosed,

    DeviceUnregistered,

    /// <summary>The same character breached the same network again.</summary>
    BreachedAgain
}
