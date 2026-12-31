using SciFiLarpNetwork.Common.ContentMarkdown.Blocks;

namespace SciFiLarpNetwork.Backend.Application.Breaches;

/// <summary>
/// Planting a fake story in a breached network (SPEC-56). One won challenge lets the hacker plant one story in that breach.
/// </summary>
public interface IBreachPlantingService
{
    /// <summary>Whether the hacker reaches the minimum planting level, or has a won challenge left to use.</summary>
    Task<bool> IsOfferedAsync(OpenBreach breach, CancellationToken cancellationToken = default);

    /// <returns>What planting needs now; refused for a hacker it is not offered to.</returns>
    Task<BreachStoryResult<BreachPlanting>> GetAsync(OpenBreach breach, CancellationToken cancellationToken = default);

    /// <summary>
    /// Puts the story online at once. Sending the same <paramref name="requestId"/> again with the same draft returns the
    /// first result.
    /// </summary>
    Task<BreachStoryResult<SavedBreachStory>> PlantAsync(OpenBreach breach, Guid requestId, PlantedStoryDraft draft,
        CancellationToken cancellationToken = default);

    /// <summary>Settles a planting whose answer never arrived.</summary>
    Task<BreachStoryResult<ClosedBreachStoryRequest>> CloseRequestAsync(OpenBreach breach, Guid requestId,
        CancellationToken cancellationToken = default);

    /// <summary>Shows the body being written. Saves nothing.</summary>
    Task<BreachStoryResult<IReadOnlyList<ContentBlock>>> PreviewBodyAsync(OpenBreach breach, string? body,
        CancellationToken cancellationToken = default);
}
