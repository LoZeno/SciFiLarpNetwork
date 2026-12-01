using SciFiLarpNetwork.Backend.Application.Items;
using SciFiLarpNetwork.Backend.Application.Substances;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Items;
using SciFiLarpNetwork.Backend.Tests.Integration.Substances;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Copies;

/// <summary>Items and substances share one store of copies and prints, and each catalog sees only its own.</summary>
[Collection("Backend database integration")]
public sealed class SharedCopiesTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private readonly ItemTestData items = new(factory);
    private readonly SubstanceTestData substances = new(factory);

    private static CancellationToken Token => ItemTestData.Token;

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task QrCodesAreUniqueAcrossItemsAndSubstances()
    {
        var medkit = await items.ItemAsync("Medkit");
        var antidote = await substances.SubstanceAsync("Antidote");
        var itemCards = (await items.Prints.PrintAsync(Guid.NewGuid(), [medkit.ItemId], 10, Token)).Value!.Cards;
        var substanceCards = (await substances.Prints.PrintAsync(Guid.NewGuid(), [antidote.SubstanceId], 10, Token)).Value!.Cards;

        var codes = itemCards.Select(card => card.QrCode).Concat(substanceCards.Select(card => card.QrCode)).ToArray();

        Assert.Equal(20, codes.Distinct().Count());
    }

    [Fact]
    public async Task ItemPrintIdCannotBeUsedForASubstancePrint()
    {
        var medkit = await items.ItemAsync("Medkit");
        var antidote = await substances.SubstanceAsync("Antidote");
        var printId = Guid.NewGuid();
        await items.Prints.PrintAsync(printId, [medkit.ItemId], 1, Token);

        var result = await substances.Prints.PrintAsync(printId, [antidote.SubstanceId], 1, Token);

        Assert.Equal(SubstanceOutcome.PrintIdInUse, result.Outcome);
    }

    [Fact]
    public async Task SubstancePrintRepeatedAsAnItemPrintIsRefused()
    {
        var antidote = await substances.SubstanceAsync("Antidote");
        var printId = Guid.NewGuid();
        await substances.Prints.PrintAsync(printId, [antidote.SubstanceId], 1, Token);

        var result = await items.Prints.PrintAsync(printId, [antidote.SubstanceId], 1, Token);

        Assert.Equal(ItemOutcome.PrintIdInUse, result.Outcome);
    }

    [Fact]
    public async Task ItemPrintRepeatedAsASubstancePrintIsRefused()
    {
        var medkit = await items.ItemAsync("Medkit");
        var printId = Guid.NewGuid();
        await items.Prints.PrintAsync(printId, [medkit.ItemId], 1, Token);

        var result = await substances.Prints.PrintAsync(printId, [medkit.ItemId], 1, Token);

        Assert.Equal(SubstanceOutcome.PrintIdInUse, result.Outcome);
    }

    [Fact]
    public async Task SubstanceIsAnUnknownItemToPrint()
    {
        var antidote = await substances.SubstanceAsync("Antidote");

        var result = await items.Prints.PrintAsync(Guid.NewGuid(), [antidote.SubstanceId], 1, Token);

        Assert.Equal((ItemOutcome.UnknownItems, antidote.SubstanceId), (result.Outcome, result.UnknownIds.Single()));
    }

    [Fact]
    public async Task ItemIsAnUnknownSubstanceToPreview()
    {
        var medkit = await items.ItemAsync("Medkit");

        var result = await substances.Prints.PreviewAsync([medkit.ItemId], 1, Token);

        Assert.Equal((SubstanceOutcome.UnknownSubstances, medkit.ItemId), (result.Outcome, result.UnknownIds.Single()));
    }

    [Fact]
    public async Task SubstancePrintIsNotFoundAmongItemPrints()
    {
        var antidote = await substances.SubstanceAsync("Antidote");
        var printId = Guid.NewGuid();
        await substances.Prints.PrintAsync(printId, [antidote.SubstanceId], 1, Token);

        var result = await items.Prints.ReprintPrintAsync(printId, Token);

        Assert.Equal(ItemOutcome.NotFound, result.Outcome);
    }

    [Fact]
    public async Task ItemCopyIsUnknownToASubstanceReprint()
    {
        var medkit = await items.ItemAsync("Medkit");
        await items.Prints.PrintAsync(Guid.NewGuid(), [medkit.ItemId], 1, Token);
        var copy = (await items.Copies.GetCopiesAsync(medkit.ItemId, Token))!.Single();

        var result = await substances.Prints.ReprintAsync([copy.CopyId], Token);

        Assert.Equal((SubstanceOutcome.UnknownCopies, copy.CopyId), (result.Outcome, result.UnknownIds.Single()));
    }

    [Fact]
    public async Task ItemCopyIsNotFoundAmongSubstanceCopies()
    {
        var medkit = await items.ItemAsync("Medkit");
        await items.Prints.PrintAsync(Guid.NewGuid(), [medkit.ItemId], 1, Token);
        var copy = (await items.Copies.GetCopiesAsync(medkit.ItemId, Token))!.Single();

        var found = await substances.Copies.GetCopyAsync(copy.CopyId, Token);

        Assert.Null(found);
    }

    [Fact]
    public async Task SubstanceCopyCannotBeDeactivatedAsAnItemCopy()
    {
        var antidote = await substances.SubstanceAsync("Antidote");
        await substances.Prints.PrintAsync(Guid.NewGuid(), [antidote.SubstanceId], 1, Token);
        var copy = (await substances.Copies.GetCopiesAsync(antidote.SubstanceId, Token))!.Single();

        var result = await items.Copies.DeactivateCopyAsync(copy.CopyId, Token);

        Assert.Equal(ItemOutcome.NotFound, result.Outcome);
    }
}
