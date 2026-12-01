using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.Copies;
using SciFiLarpNetwork.Backend.Domain.Copies;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Items;
using SciFiLarpNetwork.Backend.Tests.Integration.Substances;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Copies;

[Collection("Backend database integration")]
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
}
