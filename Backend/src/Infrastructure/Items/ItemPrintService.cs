using Marten;
using SciFiLarpNetwork.Backend.Application.Items;
using SciFiLarpNetwork.Backend.Domain.Copies;
using SciFiLarpNetwork.Backend.Infrastructure.Copies;
using SciFiLarpNetwork.Backend.Infrastructure.Items.ItemDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

namespace SciFiLarpNetwork.Backend.Infrastructure.Items;

/// <summary>Prints item cards through the shared print steps; an archived item cannot be printed.</summary>
internal sealed class ItemPrintService(AttributedSessionFactory sessions, TimeProvider timeProvider)
    : PrintServiceBase<ItemDocument, ItemResult<ItemCardSet>>(sessions, timeProvider), IItemPrintService
{
    protected override CopySubjectKind Kind => CopySubjectKind.Item;

    protected override int MaxCards => IItemPrintService.MaxCards;

    protected override int MaxCopiesPerSubject => IItemPrintService.MaxCopiesPerItem;

    protected override string SampleQrCode => IItemPrintService.SampleQrCode;

    protected override Guid IdOf(ItemDocument subject) => subject.Id;

    protected override ItemResult<ItemCardSet>? Refuse(IReadOnlyCollection<ItemDocument> subjects) =>
        subjects.Any(item => item.IsArchived) ? ItemResult<ItemCardSet>.Failure(ItemOutcome.ItemArchived) : null;

    protected override async Task<ItemResult<ItemCardSet>> CardsAsync(IQuerySession session,
        IReadOnlyDictionary<Guid, ItemDocument> subjects, IReadOnlyList<(Guid SubjectId, string QrCode)> cards,
        CancellationToken cancellationToken)
    {
        var types = await TypeNamesAsync(session, subjects.Values, cancellationToken);
        return ItemResult<ItemCardSet>.Success(
            new ItemCardSet([.. cards.Select(card => ToCard(subjects[card.SubjectId], types, card.QrCode))]));
    }

    protected override ItemResult<ItemCardSet> Failure(CopyOutcome outcome) => ItemResult<ItemCardSet>.Failure(outcome.ToItemOutcome());

    protected override ItemResult<ItemCardSet> Unknown(CopyOutcome outcome, IReadOnlyList<Guid> unknownIds) =>
        ItemResult<ItemCardSet>.Unknown(outcome.ToItemOutcome(), unknownIds);

    private static async Task<IReadOnlyDictionary<Guid, string>> TypeNamesAsync(IQuerySession session,
        IEnumerable<ItemDocument> items, CancellationToken cancellationToken)
    {
        Guid[] typeIds = [.. items.Select(item => item.ItemTypeId).Distinct()];
        return typeIds.Length == 0
            ? new Dictionary<Guid, string>()
            : (await session.LoadManyAsync<ItemTypeDocument>(cancellationToken, typeIds)).ToDictionary(type => type.Id, type => type.Name);
    }

    private static ItemCard ToCard(ItemDocument item, IReadOnlyDictionary<Guid, string> types, string qrCode) =>
        new(
            types.GetValueOrDefault(item.ItemTypeId, string.Empty),
            item.Name,
            qrCode,
            item.Description,
            item.Effect,
            item.Charges,
            item.ExpiresOn,
            item.IsArchived);
}
