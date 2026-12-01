using SciFiLarpNetwork.Backend.Domain.Copies;

namespace SciFiLarpNetwork.Backend.Infrastructure.Copies;

/// <summary>What a catalog tells <see cref="CopyPrinter{TSubject,TRefusal}"/> about printing its subjects.</summary>
/// <param name="SubjectId">Reads a subject's identifier.</param>
/// <param name="RefuseNew">The catalog's refusal of existing subjects for new copies or a preview, such as an archived
/// one; <see langword="null"/> when they print.</param>
/// <param name="RefuseExisting">The catalog's refusal of the subjects of existing copies, which may be archived;
/// <see langword="null"/> when they reprint.</param>
internal sealed record PrintRules<TSubject, TRefusal>(
    CopySubjectKind Kind,
    int MaxCards,
    int MaxCopiesPerSubject,
    string SampleQrCode,
    Func<TSubject, Guid> SubjectId,
    Func<IReadOnlyCollection<TSubject>, TRefusal?> RefuseNew,
    Func<IReadOnlyCollection<TSubject>, TRefusal?> RefuseExisting)
    where TSubject : class
    where TRefusal : struct;
