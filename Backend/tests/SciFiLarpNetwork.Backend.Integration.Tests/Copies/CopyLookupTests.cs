using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.Copies;
using SciFiLarpNetwork.Backend.Domain.Copies;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Items;
using SciFiLarpNetwork.Backend.Tests.Integration.Substances;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Copies;

[Collection("Copies database")]
public sealed class CopyLookupTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private readonly ItemTestData items = new(factory);
    private readonly SubstanceTestData substances = new(factory);

    private static CancellationToken Token => ItemTestData.Token;

    private ICopyLookup Lookup => factory.Services.GetRequiredService<ICopyLookup>();

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task ItemCopyIsFoundByItsQrCode()
    {
        var medkit = await items.ItemAsync("Medkit");
        var card = (await items.Prints.PrintAsync(Guid.NewGuid(), [medkit.ItemId], 1, Token)).Value!.Cards.Single();

        var found = await Lookup.FindAsync(card.QrCode, Token);

        Assert.Equal((CopySubjectKind.Item, medkit.ItemId, true), (found!.Kind, found.SubjectId, found.IsActive));
    }

    [Fact]
    public async Task SubstanceCopyIsFoundByItsQrCode()
    {
        var antidote = await substances.SubstanceAsync("Antidote");
        var card = (await substances.Prints.PrintAsync(Guid.NewGuid(), [antidote.SubstanceId], 1, Token)).Value!.Cards.Single();

        var found = await Lookup.FindAsync(card.QrCode, Token);

        Assert.Equal((CopySubjectKind.Substance, antidote.SubstanceId, true), (found!.Kind, found.SubjectId, found.IsActive));
    }

    [Fact]
    public async Task DeactivatedCopyIsFoundAsInactive()
    {
        var medkit = await items.ItemAsync("Medkit");
        await items.Prints.PrintAsync(Guid.NewGuid(), [medkit.ItemId], 1, Token);
        var copy = (await items.Copies.GetCopiesAsync(medkit.ItemId, Token))!.Single();
        await items.Copies.DeactivateCopyAsync(copy.CopyId, Token);

        var found = await Lookup.FindAsync(copy.QrCode, Token);

        Assert.False(found!.IsActive);
    }

    [Fact]
    public async Task UnusedQrCodeIsNotFound()
    {
        var found = await Lookup.FindAsync(Guid.NewGuid().ToString("N"), Token);

        Assert.Null(found);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not a code")]
    [InlineData("0123456789abcdef0123456789abcde")]
    public async Task TextThatIsNotAQrCodeIsNotFound(string text)
    {
        var found = await Lookup.FindAsync(text, Token);

        Assert.Null(found);
    }

    [Fact]
    public async Task QrCodeInCapitalsIsNotFound()
    {
        var medkit = await items.ItemAsync("Medkit");
        var card = (await items.Prints.PrintAsync(Guid.NewGuid(), [medkit.ItemId], 1, Token)).Value!.Cards.Single();

        var found = await Lookup.FindAsync(card.QrCode.ToUpperInvariant(), Token);

        Assert.Null(found);
    }

    [Trait("Category", "Typst")]
    [Theory]
    [InlineData("00000000000000000000000000000000", "2222-2222-2222")]
    [InlineData("3f2a9c4e7b1d4e8a9c6b2d5e8f1a3c7b", "7MJR-UKTX-YC5E")]
    [InlineData("ffffffffffff4fffbfffffffffffffff", "RQBX-AC35-4KQH")]
    public async Task PrintedCodeOfAQrCodeNeverChanges(string qrCode, string printedCode)
    {
        Assert.Equal(printedCode, await PrintedCodes.OfAsync(factory, qrCode));
    }

    [Trait("Category", "Typst")]
    [Fact]
    public async Task EveryCopyIsFoundByItsPrintedCode()
    {
        var medkit = await items.ItemAsync("Medkit");
        var cards = (await items.Prints.PrintAsync(Guid.NewGuid(), [medkit.ItemId], 5, Token)).Value!.Cards;

        List<string> found = [];
        foreach (var card in cards)
        {
            var copy = await Lookup.FindByCodeAsync(await PrintedCodes.OfAsync(factory, card.QrCode), Token);
            found.Add(copy!.CopyId.ToString("N"));
        }

        Assert.Equal(cards.Select(card => card.QrCode), found);
    }

    [Trait("Category", "Typst")]
    [Fact]
    public async Task PrintedCodeIsFoundInAnyCaseAndSpacing()
    {
        var medkit = await items.ItemAsync("Medkit");
        var card = (await items.Prints.PrintAsync(Guid.NewGuid(), [medkit.ItemId], 1, Token)).Value!.Cards.Single();
        var code = await PrintedCodes.OfAsync(factory, card.QrCode);

        var found = await Lookup.FindByCodeAsync($" {code.ToLowerInvariant().Replace('-', ' ')} ", Token);

        Assert.Equal(medkit.ItemId, found!.SubjectId);
    }

    [Theory]
    [InlineData("")]
    [InlineData("7KQM-3XFA")]
    [InlineData("7KQM-3XFA-V9TR")]
    [InlineData("ZZZZ-ZZZZ-ZZZZ")]
    [InlineData("0123456789abcdef0123456789abcdef")]
    public async Task TextThatIsNoPrintedCodeOfACopyIsNotFound(string text)
    {
        var found = await Lookup.FindByCodeAsync(text, Token);

        Assert.Null(found);
    }
}
