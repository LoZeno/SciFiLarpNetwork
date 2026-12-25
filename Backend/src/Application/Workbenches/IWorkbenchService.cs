using SciFiLarpNetwork.Backend.Domain.Workbenches;

namespace SciFiLarpNetwork.Backend.Application.Workbenches;

/// <summary>
/// Makes products from scanned cards at every workbench (WEBFORM-23). An attempt belongs to the character, who has one
/// at a time across all workbenches. The caller takes the character from the session, never from the request, and checks
/// its access to the workbench.
/// </summary>
public interface IWorkbenchService
{
    /// <summary>Whether a mix that makes nothing would use up its cards now.</summary>
    Task<bool> FailureUsesUpCardsAsync(Workbench workbench, CancellationToken cancellationToken = default);

    /// <summary>Tells what card a scanned or typed code is, and whether it can go on the bench. Saves nothing.</summary>
    /// <param name="benchCardIds">The cards already on the bench.</param>
    Task<WorkbenchCardAnswer> ReadCardAsync(Workbench workbench, string? code, IReadOnlyList<Guid> benchCardIds,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Matches the mix and starts an attempt, which cancels the character's running one. The same
    /// <paramref name="requestId"/> again returns the first attempt and changes nothing.
    /// </summary>
    /// <param name="sawFailureWarning">Whether the player was told that a mix that makes nothing uses up its cards.</param>
    Task<WorkbenchAttemptAnswer> StartAsync(Guid characterId, Workbench workbench, Guid requestId,
        IReadOnlyList<Guid> cardIds, bool sawFailureWarning, CancellationToken cancellationToken = default);

    /// <summary>
    /// Completes the attempt once its wait is over, and returns the recorded outcome when asked again. Before that it
    /// returns the seconds left and changes nothing.
    /// </summary>
    Task<WorkbenchAttemptAnswer> FinishAsync(Guid characterId, Workbench workbench, Guid attemptId,
        CancellationToken cancellationToken = default);

    /// <summary>Cancels the attempt if it still runs; otherwise changes nothing.</summary>
    Task CancelAsync(Guid characterId, Workbench workbench, Guid attemptId, CancellationToken cancellationToken = default);

    /// <summary>Closes the id of a start whose answer was lost, so a late copy of it starts nothing.</summary>
    Task<WorkbenchStartClosure> CloseStartAsync(Guid characterId, Workbench workbench, Guid requestId,
        CancellationToken cancellationToken = default);
}
