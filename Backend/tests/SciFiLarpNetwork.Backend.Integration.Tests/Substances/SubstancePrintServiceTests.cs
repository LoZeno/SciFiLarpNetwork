using SciFiLarpNetwork.Backend.Application.Substances;
using SciFiLarpNetwork.Backend.Domain.Substances;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Substances;

[Collection("Backend database integration")]
public sealed class SubstancePrintServiceTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private readonly SubstanceTestData data = new(factory);

    private static CancellationToken Token => SubstanceTestData.Token;

    private ISubstancePrintService Prints => data.Prints;

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task PrintMakesTheRequestedCopiesOfEverySubstance()
    {
        var antidote = await data.SubstanceAsync("Antidote");
        var poison = await data.SubstanceAsync("Poison", SubstanceRole.Toxin);

        var result = await Prints.PrintAsync(Guid.NewGuid(), [antidote.SubstanceId, poison.SubstanceId], 2, Token);

        Assert.Equal(["Antidote", "Antidote", "Poison", "Poison"], result.Value!.Cards.Select(card => card.Name));
    }

    [Theory]
    [InlineData(SubstanceRole.Ingredient, SubstanceCardKind.Ingredient)]
    [InlineData(SubstanceRole.Medicine, SubstanceCardKind.Substance)]
    [InlineData(SubstanceRole.Toxin, SubstanceCardKind.Substance)]
    [InlineData(SubstanceRole.Drug, SubstanceCardKind.Substance)]
    public async Task RolePicksTheCard(SubstanceRole role, SubstanceCardKind expected)
    {
        var substance = await data.SubstanceAsync("Sample", role);

        var result = await Prints.PrintAsync(Guid.NewGuid(), [substance.SubstanceId], 1, Token);

        Assert.Equal(expected, result.Value!.Kind);
    }

    [Fact]
    public async Task PrintMixingIngredientAndSubstanceCardsIsRefused()
    {
        var salt = await data.IngredientAsync("Salt");
        var antidote = await data.SubstanceAsync("Antidote");

        var result = await Prints.PrintAsync(Guid.NewGuid(), [salt.SubstanceId, antidote.SubstanceId], 1, Token);

        Assert.Equal(SubstanceOutcome.MixedCardKinds, result.Outcome);
    }

    [Fact]
    public async Task RefusedMixedPrintMakesNoCopies()
    {
        var salt = await data.IngredientAsync("Salt");
        var antidote = await data.SubstanceAsync("Antidote");

        await Prints.PrintAsync(Guid.NewGuid(), [salt.SubstanceId, antidote.SubstanceId], 1, Token);

        Assert.Empty((await data.Copies.GetCopiesAsync(salt.SubstanceId, Token))!);
    }

    [Fact]
    public async Task PreviewMixingIngredientAndSubstanceCardsIsRefused()
    {
        var salt = await data.IngredientAsync("Salt");
        var poison = await data.SubstanceAsync("Poison", SubstanceRole.Toxin);

        var result = await Prints.PreviewAsync([salt.SubstanceId, poison.SubstanceId], 1, Token);

        Assert.Equal(SubstanceOutcome.MixedCardKinds, result.Outcome);
    }

    [Fact]
    public async Task ReprintMixingIngredientAndSubstanceCardsIsRefused()
    {
        var salt = await data.IngredientAsync("Salt");
        var antidote = await data.SubstanceAsync("Antidote");
        await Prints.PrintAsync(Guid.NewGuid(), [salt.SubstanceId], 1, Token);
        await Prints.PrintAsync(Guid.NewGuid(), [antidote.SubstanceId], 1, Token);
        var saltCopy = (await data.Copies.GetCopiesAsync(salt.SubstanceId, Token))!.Single();
        var antidoteCopy = (await data.Copies.GetCopiesAsync(antidote.SubstanceId, Token))!.Single();

        var result = await Prints.ReprintAsync([saltCopy.CopyId, antidoteCopy.CopyId], Token);

        Assert.Equal(SubstanceOutcome.MixedCardKinds, result.Outcome);
    }

    [Fact]
    public async Task MedicinesToxinsAndDrugsPrintTogether()
    {
        var antidote = await data.SubstanceAsync("Antidote");
        var poison = await data.SubstanceAsync("Poison", SubstanceRole.Toxin);
        var stim = await data.SubstanceAsync("Stim", SubstanceRole.Drug);

        var result = await Prints.PrintAsync(Guid.NewGuid(), [antidote.SubstanceId, poison.SubstanceId, stim.SubstanceId], 1, Token);

        Assert.Equal(SubstanceOutcome.Succeeded, result.Outcome);
    }

    [Fact]
    public async Task EveryPrintedCardHasItsOwnQrCode()
    {
        var antidote = await data.SubstanceAsync("Antidote");

        var result = await Prints.PrintAsync(Guid.NewGuid(), [antidote.SubstanceId], 5, Token);

        Assert.Equal(5, result.Value!.Cards.Select(card => card.QrCode).Distinct().Count());
    }

    [Fact]
    public async Task PrintedCopiesAreActiveAndListedWithTheirQrCodes()
    {
        var antidote = await data.SubstanceAsync("Antidote");
        var printed = (await Prints.PrintAsync(Guid.NewGuid(), [antidote.SubstanceId], 2, Token)).Value!;

        var copies = await data.Copies.GetCopiesAsync(antidote.SubstanceId, Token);

        Assert.Equal(
            printed.Cards.Select(card => (card.QrCode, true)).Order(),
            copies!.Select(copy => (copy.QrCode, copy.IsActive)).Order());
    }

    [Fact]
    public async Task PrintingDoesNotChangeTheSubstance()
    {
        var antidote = await data.SubstanceAsync("Antidote");

        await Prints.PrintAsync(Guid.NewGuid(), [antidote.SubstanceId], 3, Token);

        Assert.Equal(antidote.Version, (await data.Substances.GetSubstanceAsync(antidote.SubstanceId, Token))!.Version);
    }

    [Fact]
    public async Task RepeatedPrintRequestReturnsTheSameCards()
    {
        var antidote = await data.SubstanceAsync("Antidote");
        var printId = Guid.NewGuid();
        var first = (await Prints.PrintAsync(printId, [antidote.SubstanceId], 2, Token)).Value!;

        var second = await Prints.PrintAsync(printId, [antidote.SubstanceId], 2, Token);

        Assert.Equal(first.Cards.Select(card => card.QrCode), second.Value!.Cards.Select(card => card.QrCode));
    }

    [Fact]
    public async Task RepeatedPrintRequestMakesNoExtraCopies()
    {
        var antidote = await data.SubstanceAsync("Antidote");
        var printId = Guid.NewGuid();
        await Prints.PrintAsync(printId, [antidote.SubstanceId], 2, Token);

        await Prints.PrintAsync(printId, [antidote.SubstanceId], 2, Token);

        Assert.Equal(2, (await data.Copies.GetCopiesAsync(antidote.SubstanceId, Token))!.Count);
    }

    [Fact]
    public async Task PrintIdWithDifferentContentIsRefused()
    {
        var antidote = await data.SubstanceAsync("Antidote");
        var printId = Guid.NewGuid();
        await Prints.PrintAsync(printId, [antidote.SubstanceId], 2, Token);

        var result = await Prints.PrintAsync(printId, [antidote.SubstanceId], 3, Token);

        Assert.Equal(SubstanceOutcome.PrintIdInUse, result.Outcome);
    }

    [Fact]
    public async Task ConcurrentRepeatedPrintRequestsMakeOnePrint()
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            await factory.ResetAsync();
            var antidote = await data.SubstanceAsync("Antidote");
            var printId = Guid.NewGuid();
            factory.Clock.FirstReadBarrier = new Barrier(2);

            await Task.WhenAll(Prints.PrintAsync(printId, [antidote.SubstanceId], 2, Token),
                Prints.PrintAsync(printId, [antidote.SubstanceId], 2, Token));

            Assert.Equal(2, (await data.Copies.GetCopiesAsync(antidote.SubstanceId, Token))!.Count);
        }
    }

    [Fact]
    public async Task ArchivedSubstanceCannotBePrinted()
    {
        var antidote = await data.ArchivedAsync(await data.SubstanceAsync("Antidote"));

        var result = await Prints.PrintAsync(Guid.NewGuid(), [antidote.SubstanceId], 1, Token);

        Assert.Equal(SubstanceOutcome.SubstanceArchived, result.Outcome);
    }

    [Fact]
    public async Task UnknownSubstancesAreListed()
    {
        var unknown = Guid.NewGuid();

        var result = await Prints.PrintAsync(Guid.NewGuid(), [unknown], 1, Token);

        Assert.Equal((SubstanceOutcome.UnknownSubstances, unknown), (result.Outcome, result.UnknownIds.Single()));
    }

    [Theory]
    [InlineData(0, SubstanceOutcome.InvalidCopyCount)]
    [InlineData(51, SubstanceOutcome.InvalidCopyCount)]
    public async Task CopyCountOutsideTheRangeIsRefused(int copies, SubstanceOutcome expected)
    {
        var antidote = await data.SubstanceAsync("Antidote");

        var result = await Prints.PrintAsync(Guid.NewGuid(), [antidote.SubstanceId], copies, Token);

        Assert.Equal(expected, result.Outcome);
    }

    [Fact]
    public async Task MoreThanTwoHundredCardsAreRefused()
    {
        var result = await Prints.PrintAsync(Guid.NewGuid(), [.. Enumerable.Range(0, 5).Select(_ => Guid.NewGuid())], 41, Token);

        Assert.Equal(SubstanceOutcome.TooManyCards, result.Outcome);
    }

    [Fact]
    public async Task EmptySelectionIsRefused()
    {
        var result = await Prints.PrintAsync(Guid.NewGuid(), [], 1, Token);

        Assert.Equal(SubstanceOutcome.NoSubstancesSelected, result.Outcome);
    }

    [Fact]
    public async Task EmptyPrintIdIsRefused()
    {
        var antidote = await data.SubstanceAsync("Antidote");

        var result = await Prints.PrintAsync(Guid.Empty, [antidote.SubstanceId], 1, Token);

        Assert.Equal(SubstanceOutcome.InvalidPrintId, result.Outcome);
    }

    [Fact]
    public async Task ReprintUsesTheSameQrCodesAndMakesNoCopies()
    {
        var antidote = await data.SubstanceAsync("Antidote");
        var printed = (await Prints.PrintAsync(Guid.NewGuid(), [antidote.SubstanceId], 2, Token)).Value!;
        var copies = (await data.Copies.GetCopiesAsync(antidote.SubstanceId, Token))!;

        var reprinted = await Prints.ReprintAsync([.. copies.Select(copy => copy.CopyId)], Token);

        Assert.Equal(
            (string.Join(',', printed.Cards.Select(card => card.QrCode).Order()), 2),
            (string.Join(',', reprinted.Value!.Cards.Select(card => card.QrCode).Order()),
                (await data.Copies.GetCopiesAsync(antidote.SubstanceId, Token))!.Count));
    }

    [Fact]
    public async Task ReprintOfAnArchivedSubstanceAndADeactivatedCopyIsAllowed()
    {
        var antidote = await data.SubstanceAsync("Antidote");
        await Prints.PrintAsync(Guid.NewGuid(), [antidote.SubstanceId], 1, Token);
        var copy = (await data.Copies.GetCopiesAsync(antidote.SubstanceId, Token))!.Single();
        await data.Copies.DeactivateCopyAsync(copy.CopyId, Token);
        await data.ArchivedAsync(antidote);

        var result = await Prints.ReprintAsync([copy.CopyId], Token);

        Assert.Equal(SubstanceOutcome.Succeeded, result.Outcome);
    }

    [Fact]
    public async Task ReprintOfAWholePrintCoversEverySubstanceItPrinted()
    {
        var antidote = await data.SubstanceAsync("Antidote");
        var poison = await data.SubstanceAsync("Poison", SubstanceRole.Toxin);
        var printId = Guid.NewGuid();
        var printed = (await Prints.PrintAsync(printId, [antidote.SubstanceId, poison.SubstanceId], 2, Token)).Value!;

        var reprinted = await Prints.ReprintPrintAsync(printId, Token);

        Assert.Equal(printed.Cards.Select(card => (card.Name, card.QrCode)), reprinted.Value!.Cards.Select(card => (card.Name, card.QrCode)));
    }

    [Fact]
    public async Task ReprintOfAnUnknownPrintIsNotFound()
    {
        var result = await Prints.ReprintPrintAsync(Guid.NewGuid(), Token);

        Assert.Equal(SubstanceOutcome.NotFound, result.Outcome);
    }

    [Fact]
    public async Task ReprintOfUnknownCopiesListsThem()
    {
        var unknown = Guid.NewGuid();

        var result = await Prints.ReprintAsync([unknown], Token);

        Assert.Equal((SubstanceOutcome.UnknownCopies, unknown), (result.Outcome, result.UnknownIds.Single()));
    }

    [Fact]
    public async Task EmptyReprintIsRefused()
    {
        var result = await Prints.ReprintAsync([], Token);

        Assert.Equal(SubstanceOutcome.NoCopiesSelected, result.Outcome);
    }

    [Fact]
    public async Task PreviewUsesTheSampleQrCodeAndMakesNoCopies()
    {
        var antidote = await data.SubstanceAsync("Antidote");

        var result = await Prints.PreviewAsync([antidote.SubstanceId], 2, Token);

        Assert.Equal(
            ($"{ISubstancePrintService.SampleQrCode},{ISubstancePrintService.SampleQrCode}", 0),
            (string.Join(',', result.Value!.Cards.Select(card => card.QrCode)),
                (await data.Copies.GetCopiesAsync(antidote.SubstanceId, Token))!.Count));
    }

    [Fact]
    public async Task CardCarriesTheSubstanceDetailsAndTypeName()
    {
        var antidote = await data.SubstanceAsync("Antidote");

        var result = await Prints.PreviewAsync([antidote.SubstanceId], 1, Token);

        Assert.Equal(
            new SubstanceCard("Type of Antidote", "Antidote", ISubstancePrintService.SampleQrCode, SubstanceUseMode.Ingestion,
                "A clear liquid.", "Heals two wounds.", 3, new DateOnly(2027, 5, 1), false),
            result.Value!.Cards.Single());
    }

    [Fact]
    public async Task DeactivatedCopyIsInactiveAndRecordsWhoAndWhen()
    {
        var copy = await PrintOneCopyAsync();
        factory.Clock.Advance(TimeSpan.FromHours(1));

        var result = await data.Copies.DeactivateCopyAsync(copy.CopyId, Token);

        Assert.Equal((false, true), (result.Value!.IsActive, result.Value.ChangedAtUtc >= copy.PrintedAtUtc.AddHours(1)));
    }

    [Fact]
    public async Task ReactivatedCopyIsActiveAgain()
    {
        var copy = await PrintOneCopyAsync();
        await data.Copies.DeactivateCopyAsync(copy.CopyId, Token);

        var result = await data.Copies.ReactivateCopyAsync(copy.CopyId, Token);

        Assert.True(result.Value!.IsActive);
    }

    [Fact]
    public async Task DeactivatingAnUnknownCopyIsNotFound()
    {
        var result = await data.Copies.DeactivateCopyAsync(Guid.NewGuid(), Token);

        Assert.Equal(SubstanceOutcome.NotFound, result.Outcome);
    }

    [Fact]
    public async Task CopiesOfAnUnknownSubstanceAreNull()
    {
        Assert.Null(await data.Copies.GetCopiesAsync(Guid.NewGuid(), Token));
    }

    [Fact]
    public async Task CopiesAreListedNewestPrintFirst()
    {
        var antidote = await data.SubstanceAsync("Antidote");
        var firstPrint = Guid.NewGuid();
        var secondPrint = Guid.NewGuid();
        await Prints.PrintAsync(firstPrint, [antidote.SubstanceId], 1, Token);
        factory.Clock.Advance(TimeSpan.FromMinutes(1));
        await Prints.PrintAsync(secondPrint, [antidote.SubstanceId], 1, Token);

        var copies = await data.Copies.GetCopiesAsync(antidote.SubstanceId, Token);

        Assert.Equal([secondPrint, firstPrint], copies!.Select(copy => copy.PrintId));
    }

    private async Task<SubstanceCopySummary> PrintOneCopyAsync()
    {
        var antidote = await data.SubstanceAsync("Antidote");
        await Prints.PrintAsync(Guid.NewGuid(), [antidote.SubstanceId], 1, Token);
        return (await data.Copies.GetCopiesAsync(antidote.SubstanceId, Token))!.Single();
    }
}
