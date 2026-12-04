using SciFiLarpNetwork.Backend.Application.EventPrints;
using SciFiLarpNetwork.Backend.Domain.Copies;
using SciFiLarpNetwork.Backend.Domain.EventPrints;
using SciFiLarpNetwork.Backend.Domain.Substances;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;

namespace SciFiLarpNetwork.Backend.Tests.Integration.EventPrints;

[Collection("Backend database integration")]
public sealed class EventPrintListServiceTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private readonly EventPrintTestData data = new(factory);

    private static CancellationToken Token => EventPrintTestData.Token;

    private IEventPrintListService PrintLists => data.PrintLists;

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task NewEventHasFourEmptyGroups()
    {
        var larpEvent = await data.EventAsync();

        var list = await data.PrintListAsync(larpEvent);

        Assert.Equal(
            [
                new EventPrintGroupSummary(EventPrintGroup.Items, [], 0, 0, EventPrintRules.Fingerprint([])),
                new EventPrintGroupSummary(EventPrintGroup.Ingredients, [], 0, 0, EventPrintRules.Fingerprint([])),
                new EventPrintGroupSummary(EventPrintGroup.Substances, [], 0, 0, EventPrintRules.Fingerprint([])),
                new EventPrintGroupSummary(EventPrintGroup.Datapads, [], 0, 0, EventPrintRules.Fingerprint([]))
            ],
            list.Groups,
            GroupComparer.Instance);
    }

    [Fact]
    public async Task UnknownEventHasNoPrintList() =>
        Assert.Null(await PrintLists.GetPrintListAsync(Guid.NewGuid(), Token));

    [Fact]
    public async Task AddedItemIsListedWithItsTypeAndCopies()
    {
        var larpEvent = await data.EventAsync();
        var itemId = await data.ItemAsync("Medkit");

        var list = await data.SetAsync(larpEvent, CopySubjectKind.Item, itemId, 3);

        Assert.Equal([new EventPrintEntrySummary(CopySubjectKind.Item, itemId, "Medkit", "Type of Medkit", 3, false)],
            EventPrintTestData.GroupOf(list, EventPrintGroup.Items).Entries);
    }

    [Fact]
    public async Task IngredientAndMedicinePrintInTheirOwnGroups()
    {
        var larpEvent = await data.EventAsync();
        var ingredient = await data.Substances.IngredientAsync("Root");
        var medicine = await data.Substances.SubstanceAsync("Antidote", SubstanceRole.Medicine);
        await data.SetAsync(larpEvent, CopySubjectKind.Substance, ingredient.SubstanceId, 1);

        var list = await data.SetAsync(larpEvent, CopySubjectKind.Substance, medicine.SubstanceId, 1);

        Assert.Equal((ingredient.SubstanceId, medicine.SubstanceId),
            (EventPrintTestData.GroupOf(list, EventPrintGroup.Ingredients).Entries.Single().SubjectId,
                EventPrintTestData.GroupOf(list, EventPrintGroup.Substances).Entries.Single().SubjectId));
    }

    [Fact]
    public async Task DatapadEntryShowsItsAccessCode()
    {
        var larpEvent = await data.EventAsync();
        var datapad = await data.Datapads.DatapadAsync("Log", "AAA111");

        var list = await data.SetAsync(larpEvent, CopySubjectKind.Datapad, datapad.DatapadId, 2);

        Assert.Equal("AAA111", EventPrintTestData.GroupOf(list, EventPrintGroup.Datapads).Entries.Single().Detail);
    }

    [Fact]
    public async Task SettingASubjectAgainReplacesItsCopies()
    {
        var larpEvent = await data.EventAsync();
        var itemId = await data.ItemAsync();
        await data.SetAsync(larpEvent, CopySubjectKind.Item, itemId, 3);

        var list = await data.SetAsync(larpEvent, CopySubjectKind.Item, itemId, 7);

        Assert.Equal([7], EventPrintTestData.GroupOf(list, EventPrintGroup.Items).Entries.Select(entry => entry.Copies));
    }

    [Fact]
    public async Task EntriesAreInNameOrder()
    {
        var larpEvent = await data.EventAsync();
        foreach (var name in new[] { "Scanner", "medkit", "Antenna" })
        {
            await data.SetAsync(larpEvent, CopySubjectKind.Item, await data.ItemAsync(name), 1);
        }

        var list = await data.PrintListAsync(larpEvent);

        Assert.Equal(["Antenna", "medkit", "Scanner"], EventPrintTestData.GroupOf(list, EventPrintGroup.Items).Entries.Select(entry => entry.Name));
    }

    [Fact]
    public async Task GroupCountsItsCardsAndParts()
    {
        var larpEvent = await data.EventAsync();
        foreach (var name in new[] { "A", "B", "C", "D", "E" })
        {
            await data.SetAsync(larpEvent, CopySubjectKind.Item, await data.ItemAsync(name), 50);
        }

        var group = EventPrintTestData.GroupOf(await data.PrintListAsync(larpEvent), EventPrintGroup.Items);

        Assert.Equal((250, 2), (group.CardCount, group.PartCount));
    }

    [Fact]
    public async Task RemovedEntryLeavesTheList()
    {
        var larpEvent = await data.EventAsync();
        var itemId = await data.ItemAsync();
        await data.SetAsync(larpEvent, CopySubjectKind.Item, itemId, 3);

        var result = await PrintLists.RemoveEntryAsync(larpEvent.EventId, CopySubjectKind.Item, itemId, Token);

        Assert.Empty(EventPrintTestData.GroupOf(result.Value!, EventPrintGroup.Items).Entries);
    }

    [Fact]
    public async Task RemovingASubjectNotOnTheListIsRefused()
    {
        var larpEvent = await data.EventAsync();

        var result = await PrintLists.RemoveEntryAsync(larpEvent.EventId, CopySubjectKind.Item, await data.ItemAsync(), Token);

        Assert.Equal(EventPrintOutcome.NotOnPrintList, result.Outcome);
    }

    [Fact]
    public async Task RemovingTheSameSubjectOfAnotherKindIsRefused()
    {
        var larpEvent = await data.EventAsync();
        var itemId = await data.ItemAsync();
        await data.SetAsync(larpEvent, CopySubjectKind.Item, itemId, 3);

        var result = await PrintLists.RemoveEntryAsync(larpEvent.EventId, CopySubjectKind.Datapad, itemId, Token);

        Assert.Equal(EventPrintOutcome.NotOnPrintList, result.Outcome);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(EventPrintRules.MaxCopies + 1)]
    public async Task CopyCountOutsideOneToFiftyIsRefused(int copies)
    {
        var larpEvent = await data.EventAsync();

        var result = await PrintLists.SetEntryAsync(larpEvent.EventId, CopySubjectKind.Item, await data.ItemAsync(), copies, Token);

        Assert.Equal(EventPrintOutcome.InvalidCopyCount, result.Outcome);
    }

    [Fact]
    public async Task SubjectOfAnotherKindIsUnknown()
    {
        var larpEvent = await data.EventAsync();

        var result = await PrintLists.SetEntryAsync(larpEvent.EventId, CopySubjectKind.Substance, await data.ItemAsync(), 1, Token);

        Assert.Equal(EventPrintOutcome.UnknownSubject, result.Outcome);
    }

    [Fact]
    public async Task ArchivedSubjectCannotBeAdded()
    {
        var larpEvent = await data.EventAsync();
        var archived = await data.Items.ArchivedItemAsync("Broken scanner");

        var result = await PrintLists.SetEntryAsync(larpEvent.EventId, CopySubjectKind.Item, archived.ItemId, 1, Token);

        Assert.Equal(EventPrintOutcome.SubjectArchived, result.Outcome);
    }

    [Fact]
    public async Task SubjectArchivedLaterStaysMarkedAndPrintsNothing()
    {
        var larpEvent = await data.EventAsync();
        var itemId = await data.ItemAsync();
        await data.SetAsync(larpEvent, CopySubjectKind.Item, itemId, 3);
        await data.Items.Items.ArchiveItemAsync(itemId, Token);

        var group = EventPrintTestData.GroupOf(await data.PrintListAsync(larpEvent), EventPrintGroup.Items);

        Assert.Equal((true, 0, 0), (group.Entries.Single().IsArchived, group.CardCount, group.PartCount));
    }

    [Fact]
    public async Task ClosedEventListCannotGainEntries()
    {
        var larpEvent = await data.Events.CloseAsync(await data.EventAsync());

        var result = await PrintLists.SetEntryAsync(larpEvent.EventId, CopySubjectKind.Item, await data.ItemAsync(), 1, Token);

        Assert.Equal(EventPrintOutcome.EventClosed, result.Outcome);
    }

    [Fact]
    public async Task ClosedEventListCannotLoseEntries()
    {
        var larpEvent = await data.EventAsync();
        var itemId = await data.ItemAsync();
        await data.SetAsync(larpEvent, CopySubjectKind.Item, itemId, 1);
        await data.Events.CloseAsync(larpEvent);

        var result = await PrintLists.RemoveEntryAsync(larpEvent.EventId, CopySubjectKind.Item, itemId, Token);

        Assert.Equal(EventPrintOutcome.EventClosed, result.Outcome);
    }

    [Fact]
    public async Task ClosedEventStillShowsItsList()
    {
        var larpEvent = await data.EventAsync();
        var itemId = await data.ItemAsync();
        await data.SetAsync(larpEvent, CopySubjectKind.Item, itemId, 1);
        await data.Events.CloseAsync(larpEvent);

        var list = await data.PrintListAsync(larpEvent);

        Assert.Equal(itemId, EventPrintTestData.GroupOf(list, EventPrintGroup.Items).Entries.Single().SubjectId);
    }

    [Fact]
    public async Task UnknownEventListCannotChange()
    {
        var result = await PrintLists.SetEntryAsync(Guid.NewGuid(), CopySubjectKind.Item, await data.ItemAsync(), 1, Token);

        Assert.Equal(EventPrintOutcome.NotFound, result.Outcome);
    }

    [Fact]
    public async Task ListsOfTwoEventsDoNotMix()
    {
        var first = await data.EventAsync("First");
        var second = await data.EventAsync("Second");
        await data.SetAsync(first, CopySubjectKind.Item, await data.ItemAsync("Medkit"), 1);

        var list = await data.SetAsync(second, CopySubjectKind.Item, await data.ItemAsync("Scanner"), 1);

        Assert.Equal(["Scanner"], EventPrintTestData.GroupOf(list, EventPrintGroup.Items).Entries.Select(entry => entry.Name));
    }

    [Fact]
    public async Task ChangingTheListLeavesTheEventAndTheSubjectUnchanged()
    {
        var larpEvent = await data.EventAsync();
        var item = await data.Items.ItemAsync("Medkit");

        await data.SetAsync(larpEvent, CopySubjectKind.Item, item.ItemId, 2);

        Assert.Equal((larpEvent.Version, item.Version),
            ((await data.Events.Events.GetEventAsync(larpEvent.EventId, Token))!.Version,
                (await data.Items.Items.GetItemAsync(item.ItemId, Token))!.Version));
    }

    [Fact]
    public async Task ConcurrentChangesToOneListAllLand()
    {
        var larpEvent = await data.EventAsync();
        Guid[] itemIds = [await data.ItemAsync("A"), await data.ItemAsync("B"), await data.ItemAsync("C"), await data.ItemAsync("D")];

        var results = await Task.WhenAll(itemIds.Select(itemId =>
            PrintLists.SetEntryAsync(larpEvent.EventId, CopySubjectKind.Item, itemId, 1, Token)));

        Assert.Equal(
            (string.Join(",", Enumerable.Repeat(EventPrintOutcome.Succeeded, 4)), string.Join(",", itemIds.Order())),
            (string.Join(",", results.Select(result => result.Outcome)),
                string.Join(",", EventPrintTestData.GroupOf(await data.PrintListAsync(larpEvent), EventPrintGroup.Items).Entries
                    .Select(entry => entry.SubjectId).Order())));
    }

    /// <summary>Records holding lists compare their lists by reference, so groups compare their entries by value.</summary>
    private sealed class GroupComparer : IEqualityComparer<EventPrintGroupSummary>
    {
        public static readonly GroupComparer Instance = new();

        public bool Equals(EventPrintGroupSummary? x, EventPrintGroupSummary? y) =>
            x is not null && y is not null && (x.Group, x.CardCount, x.PartCount, x.Fingerprint) == (y.Group, y.CardCount, y.PartCount, y.Fingerprint) &&
            x.Entries.SequenceEqual(y.Entries);

        public int GetHashCode(EventPrintGroupSummary obj) => obj.Group.GetHashCode();
    }
}
