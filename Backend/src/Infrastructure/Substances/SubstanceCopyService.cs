using SciFiLarpNetwork.Backend.Application.Substances;
using SciFiLarpNetwork.Backend.Domain.Copies;
using SciFiLarpNetwork.Backend.Infrastructure.Administration;
using SciFiLarpNetwork.Backend.Infrastructure.Copies;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;
using SciFiLarpNetwork.Backend.Infrastructure.Substances.SubstanceDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Substances;

/// <summary>Substance copies, kept by the shared <see cref="CopyStore{TSubject,TSummary}"/>.</summary>
internal sealed class SubstanceCopyService(AttributedSessionFactory sessions, TimeProvider timeProvider) : ISubstanceCopyService
{
    private readonly CopyStore<SubstanceDocument, SubstanceCopySummary> copies =
        new(sessions, timeProvider, CopySubjectKind.Substance, ToSummary);

    public Task<IReadOnlyList<SubstanceCopySummary>?> GetCopiesAsync(Guid substanceId,
        CancellationToken cancellationToken = default) =>
        copies.GetCopiesAsync(substanceId, cancellationToken);

    public Task<SubstanceCopySummary?> GetCopyAsync(Guid copyId, CancellationToken cancellationToken = default) =>
        copies.GetCopyAsync(copyId, cancellationToken);

    public async Task<SubstanceResult<SubstanceCopySummary>> DeactivateCopyAsync(Guid copyId,
        CancellationToken cancellationToken = default) =>
        ToResult(await copies.SetActiveAsync(copyId, active: false, cancellationToken));

    public async Task<SubstanceResult<SubstanceCopySummary>> ReactivateCopyAsync(Guid copyId,
        CancellationToken cancellationToken = default) =>
        ToResult(await copies.SetActiveAsync(copyId, active: true, cancellationToken));

    private static SubstanceResult<SubstanceCopySummary> ToResult(CopyChange<SubstanceCopySummary> change) =>
        change.Copy is { } copy
            ? SubstanceResult<SubstanceCopySummary>.Success(copy)
            : SubstanceResult<SubstanceCopySummary>.Failure(change.Failure!.Value.ToSubstanceOutcome());

    private static SubstanceCopySummary ToSummary(CopyDocument copy, AdministratorNames administrators) =>
        new(
            copy.Id,
            CopyCodes.Format(copy.Id),
            copy.SubjectId,
            copy.PrintId,
            copy.PrintedAtUtc,
            administrators.Describe(copy.PrintedBy),
            copy.IsActive,
            copy.ChangedAtUtc,
            administrators.Describe(copy.ChangedBy));
}
