using SciFiLarpNetwork.Backend.Domain.Copies;

namespace SciFiLarpNetwork.Backend.Infrastructure.Copies;

/// <param name="SubjectIds">The printed subjects, in print order.</param>
/// <param name="CopyIds">The copies made, subject by subject in print order.</param>
public sealed record PrintDocument(Guid Id, CopySubjectKind Kind, Guid[] SubjectIds, int CopiesPerSubject, Guid[] CopyIds)
{
    /// <summary>The print stream version, set by Marten for aggregate projection documents.</summary>
    public long Version { get; set; }
}
