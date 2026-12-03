using SciFiLarpNetwork.Backend.Application.Datapads;
using SciFiLarpNetwork.Backend.Domain.Copies;
using SciFiLarpNetwork.Backend.Infrastructure.Administration;
using SciFiLarpNetwork.Backend.Infrastructure.Copies;
using SciFiLarpNetwork.Backend.Infrastructure.Datapads.DatapadDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

namespace SciFiLarpNetwork.Backend.Infrastructure.Datapads;

/// <summary>Datapad copies, kept by the shared <see cref="CopyStore{TSubject,TSummary}"/>.</summary>
internal sealed class DatapadCopyService(AttributedSessionFactory sessions, TimeProvider timeProvider) : IDatapadCopyService
{
    private readonly CopyStore<DatapadDocument, DatapadCopySummary> copies =
        new(sessions, timeProvider, CopySubjectKind.Datapad, ToSummary);

    public Task<IReadOnlyList<DatapadCopySummary>?> GetCopiesAsync(Guid datapadId, CancellationToken cancellationToken = default) =>
        copies.GetCopiesAsync(datapadId, cancellationToken);

    public Task<DatapadCopySummary?> GetCopyAsync(Guid copyId, CancellationToken cancellationToken = default) =>
        copies.GetCopyAsync(copyId, cancellationToken);

    public async Task<DatapadResult<DatapadCopySummary>> DeactivateCopyAsync(Guid copyId,
        CancellationToken cancellationToken = default) =>
        ToResult(await copies.SetActiveAsync(copyId, active: false, cancellationToken));

    public async Task<DatapadResult<DatapadCopySummary>> ReactivateCopyAsync(Guid copyId,
        CancellationToken cancellationToken = default) =>
        ToResult(await copies.SetActiveAsync(copyId, active: true, cancellationToken));

    private static DatapadResult<DatapadCopySummary> ToResult(CopyChange<DatapadCopySummary> change) =>
        change.Copy is { } copy
            ? DatapadResult<DatapadCopySummary>.Success(copy)
            : DatapadResult<DatapadCopySummary>.Failure(change.Failure!.Value.ToDatapadOutcome());

    private static DatapadCopySummary ToSummary(CopyDocument copy, AdministratorNames administrators) =>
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
