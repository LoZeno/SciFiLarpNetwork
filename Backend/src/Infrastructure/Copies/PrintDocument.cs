using SciFiLarpNetwork.Backend.Application.Copies;
using SciFiLarpNetwork.Backend.Domain.Copies;

namespace SciFiLarpNetwork.Backend.Infrastructure.Copies;

/// <param name="SubjectIds">The printed subjects, in print order.</param>
/// <param name="CopiesPerSubject">The copies of every subject; 0 when <paramref name="SubjectCopies"/> holds them.</param>
/// <param name="CopyIds">The copies made, subject by subject in print order.</param>
/// <param name="SubjectCopies">The copies of each subject when they differ; <see langword="null"/> otherwise.</param>
/// <param name="LarpEventId">The event whose print list made the print, if any.</param>
/// <param name="ProductIds">The workbench products the copies are for, in the order of <paramref name="CopyIds"/>, if any.</param>
public sealed record PrintDocument(
    Guid Id,
    CopySubjectKind Kind,
    Guid[] SubjectIds,
    int CopiesPerSubject,
    Guid[] CopyIds,
    int[]? SubjectCopies = null,
    Guid? LarpEventId = null,
    Guid[]? ProductIds = null)
{
    /// <summary>The print stream version, set by Marten for aggregate projection documents.</summary>
    public long Version { get; set; }

    /// <summary>The printed subjects with their copies, in print order.</summary>
    public IReadOnlyList<PrintLine> Lines =>
        [.. SubjectIds.Select((subjectId, index) => new PrintLine(subjectId, SubjectCopies?[index] ?? CopiesPerSubject))];
}
