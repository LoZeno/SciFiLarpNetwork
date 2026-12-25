using SciFiLarpNetwork.Backend.Domain.Copies;
using SciFiLarpNetwork.Backend.Domain.Workbenches;

namespace SciFiLarpNetwork.Backend.Domain.Events.WorkbenchEvents;

/// <summary>
/// A character started an attempt. The match, the wait and the failure switch are fixed here, so a change to a recipe, a
/// skill or a setting never reaches a running attempt.
/// </summary>
/// <param name="CardIds">The scanned copies, one for each unit of the mix.</param>
/// <param name="ProductKind">The kind of what the mix matched; <see langword="null"/> for <see cref="WorkbenchMatch.Nothing"/>.</param>
/// <param name="ProductSubjectId">What the mix matched, also when it is beyond the character's skill.</param>
/// <param name="RecipeLevel">The level of the matched recipe; 0 when the mix matched none.</param>
public sealed record WorkbenchAttemptStarted(
    Guid AttemptId,
    Guid CharacterId,
    Workbench Workbench,
    Guid[] CardIds,
    WorkbenchMatch Match,
    CopySubjectKind? ProductKind,
    Guid? ProductSubjectId,
    int RecipeLevel,
    int CharacterLevel,
    int WaitSeconds,
    bool FailureUsesUpInputs,
    DateTimeOffset OccurredAtUtc);
