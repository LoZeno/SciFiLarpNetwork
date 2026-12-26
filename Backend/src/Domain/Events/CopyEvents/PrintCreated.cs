using SciFiLarpNetwork.Backend.Domain.Copies;

namespace SciFiLarpNetwork.Backend.Domain.Events.CopyEvents;

/// <summary>
/// Starts a print's stream, whose identifier the client chose, so a repeated print request collides with it. A print
/// covers subjects of one kind only.
/// </summary>
/// <param name="SubjectIds">The printed subjects, in print order.</param>
/// <param name="CopiesPerSubject">The copies of every subject; 0 when <paramref name="SubjectCopies"/> holds them.</param>
/// <param name="CopyIds">The new copies, subject by subject in print order.</param>
/// <param name="SubjectCopies">The copies of each subject, in the order of <paramref name="SubjectIds"/>, when they
/// differ, as in an event print; <see langword="null"/> otherwise. Added later as optional, so earlier prints load
/// unchanged.</param>
/// <param name="LarpEventId">The event whose print list made the print; <see langword="null"/> for a catalog print.</param>
/// <param name="ProductIds">The workbench products the copies are for, one for each copy and in the same order;
/// <see langword="null"/> for any other print.</param>
public sealed record PrintCreated(
    Guid PrintId,
    CopySubjectKind Kind,
    Guid[] SubjectIds,
    int CopiesPerSubject,
    Guid[] CopyIds,
    DateTimeOffset OccurredAtUtc,
    int[]? SubjectCopies = null,
    Guid? LarpEventId = null,
    Guid[]? ProductIds = null);
