using SciFiLarpNetwork.Common.ContentMarkdown.Blocks;

namespace SciFiLarpNetwork.Backend.Application.Breaches;

/// <summary>
/// The news of a breached network (WEBFORM-14). Anyone inside reads it; a story's own won challenge lets the hacker change
/// its title and body until the breach ends.
/// </summary>
public interface IBreachNewsService
{
    /// <returns><see langword="null"/> when the breach has ended.</returns>
    Task<BreachNews?> GetNewsAsync(OpenBreach breach, CancellationToken cancellationToken = default);

    /// <summary>Reading a story marks nothing as read.</summary>
    Task<BreachStoryResult<BreachStoryDetails>> GetStoryAsync(OpenBreach breach, Guid storyId,
        CancellationToken cancellationToken = default);

    /// <summary>Sending the same <paramref name="requestId"/> again with the same change returns the first result.</summary>
    Task<BreachStoryResult<SavedBreachStory>> ChangeStoryAsync(OpenBreach breach, Guid storyId, Guid requestId,
        BreachStoryChange change, CancellationToken cancellationToken = default);

    /// <summary>Settles a change whose answer never arrived.</summary>
    Task<BreachStoryResult<ClosedBreachStoryRequest>> CloseRequestAsync(OpenBreach breach, Guid requestId,
        CancellationToken cancellationToken = default);

    /// <summary>Shows the body being written. Saves nothing.</summary>
    Task<BreachStoryResult<IReadOnlyList<ContentBlock>>> PreviewBodyAsync(OpenBreach breach, Guid storyId, string? body,
        CancellationToken cancellationToken = default);
}
