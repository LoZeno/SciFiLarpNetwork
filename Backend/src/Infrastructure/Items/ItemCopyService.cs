using SciFiLarpNetwork.Backend.Application.Items;
using SciFiLarpNetwork.Backend.Domain.Copies;
using SciFiLarpNetwork.Backend.Infrastructure.Administration;
using SciFiLarpNetwork.Backend.Infrastructure.Copies;
using SciFiLarpNetwork.Backend.Infrastructure.Items.ItemDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

namespace SciFiLarpNetwork.Backend.Infrastructure.Items;

/// <summary>Item copies, kept by the shared <see cref="CopyStore{TSubject,TSummary}"/>.</summary>
internal sealed class ItemCopyService(AttributedSessionFactory sessions, TimeProvider timeProvider) : IItemCopyService
{
    private readonly CopyStore<ItemDocument, ItemCopySummary> copies = new(sessions, timeProvider, CopySubjectKind.Item, ToSummary);

    public Task<IReadOnlyList<ItemCopySummary>?> GetCopiesAsync(Guid itemId, CancellationToken cancellationToken = default) =>
        copies.GetCopiesAsync(itemId, cancellationToken);

    public Task<ItemCopySummary?> GetCopyAsync(Guid copyId, CancellationToken cancellationToken = default) =>
        copies.GetCopyAsync(copyId, cancellationToken);

    public async Task<ItemResult<ItemCopySummary>> DeactivateCopyAsync(Guid copyId, CancellationToken cancellationToken = default) =>
        ToResult(await copies.SetActiveAsync(copyId, active: false, cancellationToken));

    public async Task<ItemResult<ItemCopySummary>> ReactivateCopyAsync(Guid copyId, CancellationToken cancellationToken = default) =>
        ToResult(await copies.SetActiveAsync(copyId, active: true, cancellationToken));

    private static ItemResult<ItemCopySummary> ToResult(CopyChange<ItemCopySummary> change) =>
        change.Copy is { } copy
            ? ItemResult<ItemCopySummary>.Success(copy)
            : ItemResult<ItemCopySummary>.Failure(change.Failure!.Value.ToItemOutcome());

    private static ItemCopySummary ToSummary(CopyDocument copy, AdministratorNames administrators) =>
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
