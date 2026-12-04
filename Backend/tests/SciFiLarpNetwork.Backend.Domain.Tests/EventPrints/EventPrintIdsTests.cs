using SciFiLarpNetwork.Backend.Domain.EventPrints;

namespace SciFiLarpNetwork.Backend.Tests.Domain.EventPrints;

/// <summary>The expected identifiers were computed with Python's <c>uuid.uuid5</c>, an independent RFC 9562 implementation.</summary>
public sealed class EventPrintIdsTests
{
    private static readonly Guid EventId = new("11111111-2222-3333-4444-555555555555");

    [Fact]
    public void PrintListIdIsTheVersion5IdentifierOfTheEvent() =>
        Assert.Equal(new Guid("80ad414f-1227-5b4a-a42b-9e2fbff6829d"), EventPrintIds.PrintList(EventId));

    [Fact]
    public void PrintIdIsTheVersion5IdentifierOfTheGroupAndPartInTheRun() =>
        Assert.Equal(
            (new Guid("56295f12-b4e3-57be-aee2-c78d8951d72f"), new Guid("51c23adf-c4aa-5615-8703-b1f72b1591dc")),
            (EventPrintIds.Print(EventId, EventPrintGroup.Items, 1), EventPrintIds.Print(EventId, EventPrintGroup.Datapads, 2)));

    [Fact]
    public void PrintListIdIsNotTheEventId() =>
        Assert.NotEqual(EventId, EventPrintIds.PrintList(EventId));

    [Fact]
    public void EveryPartOfARunHasItsOwnPrintId() =>
        Assert.Equal(8, Enum.GetValues<EventPrintGroup>()
            .SelectMany(group => Enumerable.Range(1, 2).Select(part => EventPrintIds.Print(EventId, group, part)))
            .Distinct()
            .Count());
}
