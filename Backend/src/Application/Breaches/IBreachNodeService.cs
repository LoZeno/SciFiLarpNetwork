using SciFiLarpNetwork.Backend.Domain.Breaches;

namespace SciFiLarpNetwork.Backend.Application.Breaches;

/// <summary>The inboxes and Storages that a hacker can reach in a breach (SPEC-68).</summary>
public interface IBreachNodeService
{
    /// <returns>The nodes by label, an inbox before the Storage of the same label.</returns>
    Task<IReadOnlyList<BreachNode>> ListAsync(OpenBreach breach, CancellationToken cancellationToken = default);

    /// <returns><see langword="null"/> for a node that is not listed, whether or not it exists.</returns>
    Task<BreachNode?> FindAsync(OpenBreach breach, BreachNodeKind kind, Guid nodeId,
        CancellationToken cancellationToken = default);
}
