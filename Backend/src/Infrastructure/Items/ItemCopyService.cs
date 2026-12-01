using SciFiLarpNetwork.Backend.Application.Items;
using SciFiLarpNetwork.Backend.Domain.Copies;
using SciFiLarpNetwork.Backend.Infrastructure.Administration;
using SciFiLarpNetwork.Backend.Infrastructure.Copies;
using SciFiLarpNetwork.Backend.Infrastructure.Items.ItemDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

namespace SciFiLarpNetwork.Backend.Infrastructure.Items;

internal sealed class ItemCopyService(AttributedSessionFactory sessions, TimeProvider timeProvider)
    : CopyServiceBase<ItemDocument, ItemCopySummary, ItemResult<ItemCopySummary>>(sessions, timeProvider), IItemCopyService
{
    protected override CopySubjectKind Kind => CopySubjectKind.Item;

    protected override ItemCopySummary ToSummary(CopyDocument copy, AdministratorNames administrators) =>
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

    protected override ItemResult<ItemCopySummary> Success(ItemCopySummary summary) => ItemResult<ItemCopySummary>.Success(summary);

    protected override ItemResult<ItemCopySummary> Failure(CopyOutcome outcome) =>
        ItemResult<ItemCopySummary>.Failure(outcome.ToItemOutcome());
}
