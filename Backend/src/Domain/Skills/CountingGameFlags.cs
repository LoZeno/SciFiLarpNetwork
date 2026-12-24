namespace SciFiLarpNetwork.Backend.Domain.Skills;

/// <summary>Which of a character's game flags have an effect (MANAGER-02, SPEC-55).</summary>
public static class CountingGameFlags
{
    /// <param name="owned">The flags on the character's skills.</param>
    /// <param name="waivedAccessFlags">The access flags of the features open to everyone, counted as owned.</param>
    /// <returns>The owned and waived flags, without the improvement flags whose access flag is neither.</returns>
    public static IReadOnlySet<GameFlag> Of(IEnumerable<GameFlag> owned, IReadOnlySet<GameFlag> waivedAccessFlags)
    {
        var flags = owned.Concat(waivedAccessFlags).ToHashSet();
        return flags.Where(flag => flag.AccessFlag is not { } accessFlag || flags.Contains(accessFlag)).ToHashSet();
    }
}
