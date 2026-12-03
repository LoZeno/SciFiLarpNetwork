using SciFiLarpNetwork.Backend.Application.Datapads;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Datapads;

[Collection("Backend database integration")]
public sealed class DatapadPrintServiceTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private readonly DatapadTestData data = new(factory);

    private static CancellationToken Token => DatapadTestData.Token;

    private IDatapadPrintService Prints => data.Prints;

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task PrintMakesTheRequestedCopiesOfEveryDatapad()
    {
        var log = await data.DatapadAsync("Log", "AAA111");
        var map = await data.DatapadAsync("Map", "BBB222");

        var result = await Prints.PrintAsync(Guid.NewGuid(), [log.DatapadId, map.DatapadId], 2, Token);

        Assert.Equal(["Log", "Log", "Map", "Map"], result.Value!.Select(card => card.Name));
    }

    [Fact]
    public async Task CardCarriesTheAccessCodeAndDescription()
    {
        var log = await data.DatapadAsync("Log", "AAA111");

        var result = await Prints.PreviewAsync([log.DatapadId], 1, Token);

        Assert.Equal(new DatapadCard("Log", "AAA111", "A battered datapad.", IDatapadPrintService.SampleQrCode, false),
            result.Value!.Single());
    }

    [Fact]
    public async Task EachPrintedCopyHasItsOwnActiveCopy()
    {
        var log = await data.DatapadAsync();
        var result = await Prints.PrintAsync(Guid.NewGuid(), [log.DatapadId], 3, Token);

        var copies = await data.Copies.GetCopiesAsync(log.DatapadId, Token);

        Assert.Equivalent(result.Value!.Select(card => (card.QrCode, true)),
            copies!.Select(copy => (copy.QrCode, copy.IsActive)));
    }

    [Fact]
    public async Task ArchivedDatapadCannotBePrinted()
    {
        var log = await data.ArchivedAsync(await data.DatapadAsync());

        var result = await Prints.PrintAsync(Guid.NewGuid(), [log.DatapadId], 1, Token);

        Assert.Equal(DatapadOutcome.DatapadArchived, result.Outcome);
    }

    [Fact]
    public async Task CopiesOfAnArchivedDatapadCanBeReprinted()
    {
        var log = await data.DatapadAsync();
        await Prints.PrintAsync(Guid.NewGuid(), [log.DatapadId], 1, Token);
        await data.ArchivedAsync(log);
        var copy = (await data.Copies.GetCopiesAsync(log.DatapadId, Token))!.Single();

        var result = await Prints.ReprintAsync([copy.CopyId], Token);

        Assert.Equal((copy.QrCode, true), (result.Value!.Single().QrCode, result.Value!.Single().IsArchived));
    }

    [Fact]
    public async Task RepeatedPrintReturnsTheSameCopies()
    {
        var log = await data.DatapadAsync();
        var printId = Guid.NewGuid();
        var first = await Prints.PrintAsync(printId, [log.DatapadId], 2, Token);

        var repeated = await Prints.PrintAsync(printId, [log.DatapadId], 2, Token);

        Assert.Equal(first.Value!.Select(card => card.QrCode), repeated.Value!.Select(card => card.QrCode));
    }

    [Fact]
    public async Task PrintIdentifierReusedForOtherDatapadsIsRefused()
    {
        var log = await data.DatapadAsync("Log", "AAA111");
        var map = await data.DatapadAsync("Map", "BBB222");
        var printId = Guid.NewGuid();
        await Prints.PrintAsync(printId, [log.DatapadId], 1, Token);

        var result = await Prints.PrintAsync(printId, [map.DatapadId], 1, Token);

        Assert.Equal(DatapadOutcome.PrintIdInUse, result.Outcome);
    }

    [Fact]
    public async Task UnknownDatapadsAreListed()
    {
        var unknown = Guid.NewGuid();

        var result = await Prints.PreviewAsync([unknown], 1, Token);

        Assert.Equal((DatapadOutcome.UnknownDatapads, unknown), (result.Outcome, result.UnknownIds.Single()));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(IDatapadPrintService.MaxCopiesPerDatapad + 1)]
    public async Task CopyCountOutsideTheRangeIsRefused(int copies)
    {
        var log = await data.DatapadAsync();

        var result = await Prints.PreviewAsync([log.DatapadId], copies, Token);

        Assert.Equal(DatapadOutcome.InvalidCopyCount, result.Outcome);
    }

    [Fact]
    public async Task DeactivatedCopyCanBeReactivated()
    {
        var log = await data.DatapadAsync();
        await Prints.PrintAsync(Guid.NewGuid(), [log.DatapadId], 1, Token);
        var copy = (await data.Copies.GetCopiesAsync(log.DatapadId, Token))!.Single();
        await data.Copies.DeactivateCopyAsync(copy.CopyId, Token);

        var result = await data.Copies.ReactivateCopyAsync(copy.CopyId, Token);

        Assert.True(result.Value!.IsActive);
    }

    [Fact]
    public async Task CopiesOfAnUnknownDatapadAreNull()
    {
        Assert.Null(await data.Copies.GetCopiesAsync(Guid.NewGuid(), Token));
    }
}
