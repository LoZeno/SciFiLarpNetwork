namespace SciFiLarpNetwork.Backend.Application.Breaches;

/// <summary>The inboxes and Storages that a hacker can reach in a breach (SPEC-68).</summary>
public interface IBreachNodeService
{
    /// <param name="search">A part of the label, in any case; empty or <see langword="null"/> for every node.</param>
    /// <param name="pageNumber">From 1. A page past the end gives the last page.</param>
    Task<BreachNodePage> GetPageAsync(OpenBreach breach, string? search = null, int pageNumber = 1,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Finds a node that the hacker has opened in this breach. Whatever shows what a node holds must ask this on every
    /// request.
    /// </summary>
    Task<BreachNodeResult> FindOpenAsync(OpenBreach breach, Guid nodeId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Opens a node without protection for the rest of the breach. A protected one opens by a hacking challenge only.
    /// </summary>
    /// <remarks>Opening an open node again changes nothing.</remarks>
    Task<BreachNodeResult> OpenAsync(OpenBreach breach, Guid nodeId, CancellationToken cancellationToken = default);
}
