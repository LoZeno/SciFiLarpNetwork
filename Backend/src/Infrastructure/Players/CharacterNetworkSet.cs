namespace SciFiLarpNetwork.Backend.Infrastructure.Players;

/// <param name="NetworkIds">The stored non-default networks; one of them may since have become the default.</param>
/// <param name="HasDefaultNetwork">Whether the character has the default network.</param>
internal sealed record CharacterNetworkSet(IReadOnlyList<Guid> NetworkIds, bool HasDefaultNetwork)
{
    /// <summary>Every network the character has, given the current default network.</summary>
    public IReadOnlySet<Guid> Held(Guid? defaultNetworkId) =>
        HasDefaultNetwork && defaultNetworkId is { } defaultId
            ? new HashSet<Guid>(NetworkIds) { defaultId }
            : new HashSet<Guid>(NetworkIds);
}
