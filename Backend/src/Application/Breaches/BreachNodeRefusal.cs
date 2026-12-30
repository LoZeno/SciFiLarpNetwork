namespace SciFiLarpNetwork.Backend.Application.Breaches;

/// <summary>Why a node did not open.</summary>
public enum BreachNodeRefusal
{
    /// <summary>The node is not listed, whether or not it exists.</summary>
    NotFound,

    /// <summary>The node opens only with a won challenge.</summary>
    Protected,

    /// <summary>The hacker has not opened the node in this breach, or its level was raised since.</summary>
    NotOpen,

    BreachEnded
}
