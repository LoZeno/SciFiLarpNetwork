namespace SciFiLarpNetwork.Backend.Application.HackingPlugs;

/// <summary>Who used a plug, when, and on what.</summary>
public interface IHackingPlugHistory
{
    /// <returns><see langword="null"/> for an unknown plug.</returns>
    Task<PlugUsePage?> GetUsesAsync(Guid plugId, int pageNumber, CancellationToken cancellationToken = default);
}
