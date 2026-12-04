using SciFiLarpNetwork.Backend.Application.Copies;
using SciFiLarpNetwork.Backend.Application.Datapads;
using SciFiLarpNetwork.Backend.Application.Items;
using SciFiLarpNetwork.Backend.Application.Substances;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;

namespace SciFiLarpNetwork.Backend.Tests.Integration.EventPrints;

/// <summary>The catalogs print event parts with a number of copies for each subject.</summary>
[Collection("Backend database integration")]
public sealed class LinePrintTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private static readonly Guid EventId = Guid.NewGuid();

    private readonly EventPrintTestData data = new(factory);

    private static CancellationToken Token => EventPrintTestData.Token;

    private IItemPrintService Items => data.Items.Prints;

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task EachItemGetsItsOwnNumberOfCopies()
    {
        var medkit = await data.ItemAsync("Medkit");
        var scanner = await data.ItemAsync("Scanner");

        var result = await Items.PrintLinesAsync(Guid.NewGuid(), [new PrintLine(medkit, 2), new PrintLine(scanner, 1)], EventId, Token);

        Assert.Equal(["Medkit", "Medkit", "Scanner"], result.Value!.Cards.Select(card => card.Name));
    }

    [Fact]
    public async Task EveryCardIsANewActiveCopy()
    {
        var medkit = await data.ItemAsync();
        var result = await Items.PrintLinesAsync(Guid.NewGuid(), [new PrintLine(medkit, 3)], EventId, Token);

        var copies = await data.Items.Copies.GetCopiesAsync(medkit, Token);

        Assert.Equivalent(result.Value!.Cards.Select(card => (card.QrCode, true)), copies!.Select(copy => (copy.QrCode, copy.IsActive)));
    }

    [Fact]
    public async Task RepeatedLinePrintReturnsTheSameCopies()
    {
        var medkit = await data.ItemAsync();
        var printId = Guid.NewGuid();
        var first = await Items.PrintLinesAsync(printId, [new PrintLine(medkit, 2)], EventId, Token);

        var repeated = await Items.PrintLinesAsync(printId, [new PrintLine(medkit, 2)], EventId, Token);

        Assert.Equal(first.Value!.Cards.Select(card => card.QrCode), repeated.Value!.Cards.Select(card => card.QrCode));
    }

    [Fact]
    public async Task RepeatedLinePrintWithOtherCopiesIsRefused()
    {
        var medkit = await data.ItemAsync();
        var printId = Guid.NewGuid();
        await Items.PrintLinesAsync(printId, [new PrintLine(medkit, 2)], EventId, Token);

        var result = await Items.PrintLinesAsync(printId, [new PrintLine(medkit, 3)], EventId, Token);

        Assert.Equal(ItemOutcome.PrintIdInUse, result.Outcome);
    }

    [Fact]
    public async Task RepeatedLinePrintForAnotherEventIsRefused()
    {
        var medkit = await data.ItemAsync();
        var printId = Guid.NewGuid();
        await Items.PrintLinesAsync(printId, [new PrintLine(medkit, 2)], EventId, Token);

        var result = await Items.PrintLinesAsync(printId, [new PrintLine(medkit, 2)], Guid.NewGuid(), Token);

        Assert.Equal(ItemOutcome.PrintIdInUse, result.Outcome);
    }

    [Fact]
    public async Task CatalogPrintIdCannotBeUsedForAnEventPrint()
    {
        var medkit = await data.ItemAsync();
        var printId = Guid.NewGuid();
        await Items.PrintAsync(printId, [medkit], 2, Token);

        var result = await Items.PrintLinesAsync(printId, [new PrintLine(medkit, 2)], EventId, Token);

        Assert.Equal(ItemOutcome.PrintIdInUse, result.Outcome);
    }

    [Fact]
    public async Task EventPrintCanBeReprintedAsAWhole()
    {
        var medkit = await data.ItemAsync("Medkit");
        var scanner = await data.ItemAsync("Scanner");
        var printId = Guid.NewGuid();
        var printed = await Items.PrintLinesAsync(printId, [new PrintLine(medkit, 2), new PrintLine(scanner, 1)], EventId, Token);

        var reprinted = await Items.ReprintPrintAsync(printId, Token);

        Assert.Equal(printed.Value!.Cards.Select(card => card.QrCode), reprinted.Value!.Cards.Select(card => card.QrCode));
    }

    [Fact]
    public async Task ArchivedItemIsRefused()
    {
        var archived = await data.Items.ArchivedItemAsync("Broken scanner");

        var result = await Items.PrintLinesAsync(Guid.NewGuid(), [new PrintLine(archived.ItemId, 1)], EventId, Token);

        Assert.Equal(ItemOutcome.ItemArchived, result.Outcome);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(IItemPrintService.MaxCopiesPerItem + 1)]
    public async Task LineCopiesOutsideTheRangeAreRefused(int copies)
    {
        var medkit = await data.ItemAsync();

        var result = await Items.PrintLinesAsync(Guid.NewGuid(), [new PrintLine(medkit, 1), new PrintLine(medkit, copies)], EventId, Token);

        Assert.Equal(ItemOutcome.InvalidCopyCount, result.Outcome);
    }

    [Fact]
    public async Task MoreThanTwoHundredCardsAreRefused()
    {
        var medkit = await data.ItemAsync();

        var result = await Items.PreviewLinesAsync([.. Enumerable.Repeat(new PrintLine(medkit, 50), 4), new PrintLine(medkit, 1)], Token);

        Assert.Equal(ItemOutcome.TooManyCards, result.Outcome);
    }

    [Fact]
    public async Task NoLinesAreRefused()
    {
        var result = await Items.PreviewLinesAsync([], Token);

        Assert.Equal(ItemOutcome.NoItemsSelected, result.Outcome);
    }

    [Fact]
    public async Task PreviewUsesTheSampleCodeAndMakesNoCopies()
    {
        var medkit = await data.ItemAsync();
        var preview = await Items.PreviewLinesAsync([new PrintLine(medkit, 2)], Token);

        var copies = await data.Items.Copies.GetCopiesAsync(medkit, Token);

        Assert.Equal((2, IItemPrintService.SampleQrCode, 0),
            (preview.Value!.Cards.Count, preview.Value.Cards.Select(card => card.QrCode).Distinct().Single(), copies!.Count));
    }

    [Fact]
    public async Task SubstancesPrintTheirLines()
    {
        var root = await data.Substances.IngredientAsync("Root");
        var bark = await data.Substances.IngredientAsync("Bark");

        var result = await data.Substances.Prints.PrintLinesAsync(Guid.NewGuid(),
            [new PrintLine(bark.SubstanceId, 1), new PrintLine(root.SubstanceId, 2)], EventId, Token);

        Assert.Equal((SubstanceCardKind.Ingredient, "Bark,Root,Root"),
            (result.Value!.Kind, string.Join(",", result.Value.Cards.Select(card => card.Name))));
    }

    [Fact]
    public async Task SubstancesPreviewTheirLines()
    {
        var antidote = await data.Substances.SubstanceAsync("Antidote");

        var result = await data.Substances.Prints.PreviewLinesAsync([new PrintLine(antidote.SubstanceId, 3)], Token);

        Assert.Equal(3, result.Value!.Cards.Count);
    }

    [Fact]
    public async Task DatapadsPrintTheirLines()
    {
        var log = await data.Datapads.DatapadAsync("Log", "AAA111");

        var result = await data.Datapads.Prints.PrintLinesAsync(Guid.NewGuid(), [new PrintLine(log.DatapadId, 2)], EventId, Token);

        Assert.Equal(["Log", "Log"], result.Value!.Select(card => card.Name));
    }

    [Fact]
    public async Task DatapadsPreviewTheirLines()
    {
        var log = await data.Datapads.DatapadAsync("Log", "AAA111");

        var result = await data.Datapads.Prints.PreviewLinesAsync([new PrintLine(log.DatapadId, 2)], Token);

        Assert.Equal([IDatapadPrintService.SampleQrCode, IDatapadPrintService.SampleQrCode], result.Value!.Select(card => card.QrCode));
    }
}
