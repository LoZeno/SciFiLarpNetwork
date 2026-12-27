namespace SciFiLarpNetwork.Backend.Domain.HackingPlugs;

public enum PlugKind
{
    /// <summary>Wins the challenge at once, up to its level.</summary>
    Guarantee,

    /// <summary>Adds to the hacking level, up to its ceiling difficulty.</summary>
    Boost
}
