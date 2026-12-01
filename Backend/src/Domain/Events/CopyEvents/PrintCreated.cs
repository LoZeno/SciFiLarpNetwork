using SciFiLarpNetwork.Backend.Domain.Copies;

namespace SciFiLarpNetwork.Backend.Domain.Events.CopyEvents;

/// <summary>
/// Starts a print's stream, whose identifier the client chose, so a repeated print request collides with it. A print
/// covers subjects of one kind only.
/// </summary>
/// <param name="SubjectIds">The printed subjects, in print order.</param>
/// <param name="CopyIds">The new copies, subject by subject in print order.</param>
public sealed record PrintCreated(
    Guid PrintId,
    CopySubjectKind Kind,
    Guid[] SubjectIds,
    int CopiesPerSubject,
    Guid[] CopyIds,
    DateTimeOffset OccurredAtUtc);
