namespace SciFiLarpNetwork.Backend.Domain.BreachAlerts;

/// <summary>What a hacker did to something in a breached network.</summary>
public enum HackedAction
{
    Opened,
    Copied,

    /// <summary>An attachment of the message was copied.</summary>
    AttachmentCopied,

    Changed,

    /// <summary>The hacker put the story there (SPEC-56).</summary>
    Planted
}
