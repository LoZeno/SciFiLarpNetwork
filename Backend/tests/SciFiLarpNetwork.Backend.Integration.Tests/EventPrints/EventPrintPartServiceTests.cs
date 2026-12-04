using SciFiLarpNetwork.Backend.Application.Copies;
using SciFiLarpNetwork.Backend.Application.EventPrints;
using SciFiLarpNetwork.Backend.Domain.Copies;
using SciFiLarpNetwork.Backend.Domain.EventPrints;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;

namespace SciFiLarpNetwork.Backend.Tests.Integration.EventPrints;

[Collection("Backend database integration")]
public sealed class EventPrintPartServiceTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private readonly EventPrintTestData data = new(factory);

    private static CancellationToken Token => EventPrintTestData.Token;

    private IEventPrintPartService Parts => data.Parts;

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task PartHoldsTheEntriesInNameOrderWithTheirCopies()
    {
        var larpEvent = await data.EventAsync();
        var scanner = await data.ItemAsync("Scanner");
        var medkit = await data.ItemAsync("Medkit");
        await data.SetAsync(larpEvent, CopySubjectKind.Item, scanner, 1);
        await data.SetAsync(larpEvent, CopySubjectKind.Item, medkit, 4);

        var result = await Parts.GetPartAsync(larpEvent.EventId, EventPrintGroup.Items, 1, await data.FingerprintAsync(larpEvent, EventPrintGroup.Items), null, Token);

        Assert.Equal([new PrintLine(medkit, 4), new PrintLine(scanner, 1)], result.Value!.Lines);
    }

    [Fact]
    public async Task GroupOfMoreThanTwoHundredCardsSplitsIntoParts()
    {
        var larpEvent = await data.EventAsync();
        foreach (var name in new[] { "A", "B", "C", "D", "E" })
        {
            await data.SetAsync(larpEvent, CopySubjectKind.Item, await data.ItemAsync(name), 50);
        }

        var second = await Parts.GetPartAsync(larpEvent.EventId, EventPrintGroup.Items, 2, await data.FingerprintAsync(larpEvent, EventPrintGroup.Items), null, Token);

        Assert.Equal((2, 2, "E"), (second.Value!.Part, second.Value.PartCount,
            (await data.Items.Items.GetItemAsync(second.Value.Lines.Single().SubjectId, Token))!.Name));
    }

    [Fact]
    public async Task ArchivedEntriesAreLeftOut()
    {
        var larpEvent = await data.EventAsync();
        var medkit = await data.ItemAsync("Medkit");
        var scanner = await data.ItemAsync("Scanner");
        await data.SetAsync(larpEvent, CopySubjectKind.Item, medkit, 1);
        await data.SetAsync(larpEvent, CopySubjectKind.Item, scanner, 1);
        await data.Items.Items.ArchiveItemAsync(medkit, Token);

        var result = await Parts.GetPartAsync(larpEvent.EventId, EventPrintGroup.Items, 1, await data.FingerprintAsync(larpEvent, EventPrintGroup.Items), null, Token);

        Assert.Equal([new PrintLine(scanner, 1)], result.Value!.Lines);
    }

    [Fact]
    public async Task GroupHoldsOnlyItsOwnSubjects()
    {
        var larpEvent = await data.EventAsync();
        var ingredient = await data.Substances.IngredientAsync("Root");
        await data.SetAsync(larpEvent, CopySubjectKind.Substance, ingredient.SubstanceId, 2);
        await data.SetAsync(larpEvent, CopySubjectKind.Substance, (await data.Substances.SubstanceAsync("Antidote")).SubstanceId, 1);

        var result = await Parts.GetPartAsync(larpEvent.EventId, EventPrintGroup.Ingredients, 1, await data.FingerprintAsync(larpEvent, EventPrintGroup.Ingredients), null, Token);

        Assert.Equal([new PrintLine(ingredient.SubstanceId, 2)], result.Value!.Lines);
    }

    [Fact]
    public async Task PartOfAListChangedSinceItWasReadIsRefused()
    {
        var larpEvent = await data.EventAsync();
        await data.SetAsync(larpEvent, CopySubjectKind.Item, await data.ItemAsync("Medkit"), 1);
        var fingerprint = await data.FingerprintAsync(larpEvent, EventPrintGroup.Items);
        await data.SetAsync(larpEvent, CopySubjectKind.Item, await data.ItemAsync("Scanner"), 1);

        var result = await Parts.GetPartAsync(larpEvent.EventId, EventPrintGroup.Items, 1, fingerprint, null, Token);

        Assert.Equal(EventPrintOutcome.UnknownPart, result.Outcome);
    }

    [Fact]
    public async Task PartOfAGroupWhoseSubjectWasArchivedSinceIsRefused()
    {
        var larpEvent = await data.EventAsync();
        var medkit = await data.ItemAsync("Medkit");
        await data.SetAsync(larpEvent, CopySubjectKind.Item, medkit, 1);
        await data.SetAsync(larpEvent, CopySubjectKind.Item, await data.ItemAsync("Scanner"), 1);
        var fingerprint = await data.FingerprintAsync(larpEvent, EventPrintGroup.Items);
        await data.Items.Items.ArchiveItemAsync(medkit, Token);

        var result = await Parts.GetPartAsync(larpEvent.EventId, EventPrintGroup.Items, 1, fingerprint, null, Token);

        Assert.Equal(EventPrintOutcome.UnknownPart, result.Outcome);
    }

    [Fact]
    public async Task ChangeInAnotherGroupKeepsTheFingerprint()
    {
        var larpEvent = await data.EventAsync();
        await data.SetAsync(larpEvent, CopySubjectKind.Item, await data.ItemAsync(), 1);
        var fingerprint = await data.FingerprintAsync(larpEvent, EventPrintGroup.Items);
        await data.SetAsync(larpEvent, CopySubjectKind.Datapad, (await data.Datapads.DatapadAsync()).DatapadId, 1);

        var result = await Parts.GetPartAsync(larpEvent.EventId, EventPrintGroup.Items, 1, fingerprint, null, Token);

        Assert.Equal(EventPrintOutcome.Succeeded, result.Outcome);
    }

    [Fact]
    public async Task EmptyGroupHasNothingToPrint()
    {
        var larpEvent = await data.EventAsync();

        var result = await Parts.GetPartAsync(larpEvent.EventId, EventPrintGroup.Datapads, 1, await data.FingerprintAsync(larpEvent, EventPrintGroup.Datapads), null, Token);

        Assert.Equal(EventPrintOutcome.NothingToPrint, result.Outcome);
    }

    [Fact]
    public async Task GroupOfOnlyArchivedEntriesHasNothingToPrint()
    {
        var larpEvent = await data.EventAsync();
        var medkit = await data.ItemAsync();
        await data.SetAsync(larpEvent, CopySubjectKind.Item, medkit, 1);
        await data.Items.Items.ArchiveItemAsync(medkit, Token);

        var result = await Parts.GetPartAsync(larpEvent.EventId, EventPrintGroup.Items, 1, await data.FingerprintAsync(larpEvent, EventPrintGroup.Items), null, Token);

        Assert.Equal(EventPrintOutcome.NothingToPrint, result.Outcome);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public async Task PartOutsideTheGroupIsUnknown(int part)
    {
        var larpEvent = await data.EventAsync();
        await data.SetAsync(larpEvent, CopySubjectKind.Item, await data.ItemAsync(), 1);

        var result = await Parts.GetPartAsync(larpEvent.EventId, EventPrintGroup.Items, part, await data.FingerprintAsync(larpEvent, EventPrintGroup.Items), null, Token);

        Assert.Equal(EventPrintOutcome.UnknownPart, result.Outcome);
    }

    [Fact]
    public async Task PrintIdIsMadeFromTheRunTheGroupAndThePart()
    {
        var larpEvent = await data.EventAsync();
        await data.SetAsync(larpEvent, CopySubjectKind.Item, await data.ItemAsync(), 1);
        var runId = Guid.NewGuid();

        var result = await Parts.GetPartAsync(larpEvent.EventId, EventPrintGroup.Items, 1, await data.FingerprintAsync(larpEvent, EventPrintGroup.Items), runId, Token);

        Assert.Equal(EventPrintIds.Print(runId, EventPrintGroup.Items, 1), result.Value!.PrintId);
    }

    [Fact]
    public async Task PreviewPartHasNoPrintId()
    {
        var larpEvent = await data.EventAsync();
        await data.SetAsync(larpEvent, CopySubjectKind.Item, await data.ItemAsync(), 1);

        var result = await Parts.GetPartAsync(larpEvent.EventId, EventPrintGroup.Items, 1, await data.FingerprintAsync(larpEvent, EventPrintGroup.Items), null, Token);

        Assert.Null(result.Value!.PrintId);
    }

    [Fact]
    public async Task EmptyRunIdIsRefused()
    {
        var larpEvent = await data.EventAsync();

        var result = await Parts.GetPartAsync(larpEvent.EventId, EventPrintGroup.Items, 1, await data.FingerprintAsync(larpEvent, EventPrintGroup.Items), Guid.Empty, Token);

        Assert.Equal(EventPrintOutcome.InvalidRunId, result.Outcome);
    }

    [Fact]
    public async Task UnknownEventHasNoParts()
    {
        var result = await Parts.GetPartAsync(Guid.NewGuid(), EventPrintGroup.Items, 1, "fingerprint", null, Token);

        Assert.Equal(EventPrintOutcome.NotFound, result.Outcome);
    }
}
