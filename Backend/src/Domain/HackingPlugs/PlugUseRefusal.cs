namespace SciFiLarpNetwork.Backend.Domain.HackingPlugs;

/// <summary>Why a plug can't be used for a challenge. A refused plug spends no use.</summary>
public enum PlugUseRefusal
{
    /// <summary>The character has no Access Hacking, which a plug doesn't replace.</summary>
    HackingNotAllowed,

    TargetTakesNoPlug,
    UnknownPlug,
    PlugArchived,
    PlugExhausted,

    /// <summary>The target is too difficult for the plug.</summary>
    PlugTooWeak
}
