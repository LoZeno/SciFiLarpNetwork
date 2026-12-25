using System.Net;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Contacts;
using SciFiLarpNetwork.Backend.Tests.Integration.Datapads;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using SciFiLarpNetwork.Backend.Tests.Integration.Items;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Copies;

/// <summary>The rules of identifying a card and of the player route for its picture, run once for each kind of card.</summary>
/// <param name="kind">The kind of card in addresses and link relations, for example <c>item</c>.</param>
/// <param name="wrongKindCode">The error code for a known card of another kind.</param>
public abstract class CardIdentificationApiTestsBase(
    AdministratorAuthenticationFactory factory,
    string kind,
    string wrongKindCode) : IAsyncLifetime
{
    private static readonly ErrorSnapshot NotRecognized = new(HttpStatusCode.NotFound, "errors.codeNotRecognized");

    private protected string IdentificationPath => $"/local/api/v1/device/{kind}-identification";

    private protected string IdentificationRelation => $"urn:scifilarnetwork:rels:{kind}-identification";

    private protected ErrorSnapshot WrongKind => new(HttpStatusCode.Conflict, wrongKindCode);

    private protected ContactsTestData Characters { get; } = new(factory);

    private string PlayerImagesPath => $"/local/api/v1/device/{kind}-images";

    private string ImageRelation => $"urn:scifilarnetwork:rels:{kind}-image";

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync()
    {
        GC.SuppressFinalize(this);
        return ValueTask.CompletedTask;
    }

    /// <summary>A signed-in character who may identify the cards of this kind.</summary>
    private protected abstract Task<SignedInCharacter> IdentifierAsync();

    /// <summary>Prints the only card of something new.</summary>
    private protected abstract Task<IdentifiableCard> CardAsync();

    /// <summary>Prints the only card of something new that has a picture.</summary>
    private protected abstract Task<(IdentifiableCard Card, Guid ImageId)> CardWithPictureAsync(byte[] picture);

    private protected abstract Task DeactivateAsync(IdentifiableCard card);

    [Fact]
    public async Task IdentificationOffersOnlyIdentifyingACard()
    {
        var kira = await IdentifierAsync();

        var identification = await ReadAsync(await Characters.SendAsync(kira, HttpMethod.Get, IdentificationPath));

        Assert.Equal([$"identify-{kind}"], identification.ActionNames());
    }

    [Fact]
    public async Task QrCodeSentByAScannerInCapitalsAndWithSpacesIsIdentified()
    {
        var kira = await IdentifierAsync();
        var card = await CardAsync();

        using var response = await IdentifyAsync(kira, $" {card.QrCode.ToUpperInvariant()} ");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Trait("Category", "Typst")]
    [Fact]
    public async Task PrintedCodeIdentifiesTheSameCardAsTheQrCode()
    {
        var kira = await IdentifierAsync();
        var card = await CardAsync();
        var scanned = await IdentifiedAsync(kira, card.QrCode);

        var typed = await IdentifiedAsync(kira, await PrintedCodeAsync(card.QrCode));

        Assert.Equal(scanned.Root.GetRawText(), typed.Root.GetRawText());
    }

    [Trait("Category", "Typst")]
    [Fact]
    public async Task PrintedCodeOfADeactivatedCardIsIdentifiedAsUsedUp()
    {
        var kira = await IdentifierAsync();
        var card = await CardAsync();
        await DeactivateAsync(card);

        var identified = await IdentifiedAsync(kira, await PrintedCodeAsync(card.QrCode));

        Assert.True(identified.Property("isUsedUp").GetBoolean());
    }

    [Fact]
    public async Task DeactivatedCardIsIdentifiedAsUsedUp()
    {
        var kira = await IdentifierAsync();
        var card = await CardAsync();
        await DeactivateAsync(card);

        var identified = await IdentifiedAsync(kira, card.QrCode);

        Assert.True(identified.Property("isUsedUp").GetBoolean());
    }

    [Theory]
    [InlineData("11112222333344445555666677778888")]
    [InlineData("1111222233334444555566667777888Z")]
    [InlineData("7KQM-3XFA-V9TR")]
    [InlineData("ZZZZ-ZZZZ-ZZZZ")]
    [InlineData("https://example.com/menu")]
    [InlineData("")]
    [InlineData(null)]
    public async Task UnknownCodeIsNotRecognized(string? code)
    {
        var kira = await IdentifierAsync();

        using var response = await IdentifyAsync(kira, code);

        Assert.Equal(NotRecognized, await ErrorAsync(response));
    }

    [Fact]
    public async Task NetworkAccessCodeIsAnsweredLikeAnUnknownCode()
    {
        var kira = await IdentifierAsync();

        using var response = await IdentifyAsync(kira, kira.CardCode);

        Assert.Equal(NotRecognized, await ErrorAsync(response));
    }

    [Fact]
    public async Task DatapadCardIsOfAnotherKind()
    {
        var kira = await IdentifierAsync();
        var datapads = new DatapadReaderTestData(factory);
        var card = await datapads.CardAsync(await datapads.DatapadAsync());

        using var response = await IdentifyAsync(kira, card.QrCode);

        Assert.Equal(WrongKind, await ErrorAsync(response));
    }

    [Fact]
    public async Task CharacterCardIsOfAnotherKind()
    {
        var kira = await IdentifierAsync();

        using var response = await IdentifyAsync(kira, kira.Summary.QrIdentifier);

        Assert.Equal(WrongKind, await ErrorAsync(response));
    }

    [Fact]
    public async Task IdentifyingNeedsACharacterSession()
    {
        var kira = await IdentifierAsync();
        var card = await CardAsync();

        using var response = await IdentifyAsync(WithoutSession(kira), card.QrCode);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task CardWithoutAPictureHasNoPictureLink()
    {
        var kira = await IdentifierAsync();
        var card = await CardAsync();

        using var response = await IdentifyAsync(kira, card.QrCode);

        Assert.DoesNotContain(ImageRelation, await response.Content.ReadAsStringAsync(ItemTestData.Token),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task PictureOfAnIdentifiedCardIsServedToTheCharacter()
    {
        var kira = await IdentifierAsync();
        var picture = ItemTestImages.Png();
        var (card, _) = await CardWithPictureAsync(picture);
        var identified = await IdentifiedAsync(kira, card.QrCode);

        using var response = await Characters.SendAsync(kira, HttpMethod.Get, identified.LinkHref(ImageRelation)!);

        Assert.Equal(picture, await response.Content.ReadAsByteArrayAsync(ItemTestData.Token));
    }

    [Fact]
    public async Task PictureIsServedWithItsStoredTypeOnly()
    {
        var kira = await Characters.SignedInAsync();
        var (_, imageId) = await CardWithPictureAsync(ItemTestImages.Png());

        using var response = await PictureAsync(kira, imageId);

        Assert.Equal(("image/png", "nosniff"),
            (response.Content.Headers.ContentType?.MediaType, response.Headers.GetValues("X-Content-Type-Options").Single()));
    }

    [Fact]
    public async Task PictureNeedsACharacterSession()
    {
        var kira = await Characters.SignedInAsync();
        var (_, imageId) = await CardWithPictureAsync(ItemTestImages.Png());

        using var response = await PictureAsync(WithoutSession(kira), imageId);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task UnknownPictureIsNotFound()
    {
        var kira = await Characters.SignedInAsync();

        using var response = await PictureAsync(kira, Guid.NewGuid());

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.NotFound, "errors.notFound"), await ErrorAsync(response));
    }

    [Fact]
    public async Task PlayersGetNoPictureList()
    {
        var kira = await Characters.SignedInAsync();

        using var response = await Characters.SendAsync(kira, HttpMethod.Get, PlayerImagesPath);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private protected Task<string> PrintedCodeAsync(string qrCode) => PrintedCodes.OfAsync(factory, qrCode);

    private protected Task<HttpResponseMessage> IdentifyAsync(SignedInCharacter character, string? code) =>
        Characters.SendAsync(character, HttpMethod.Post, $"{IdentificationPath}/identifications", new { code });

    private protected async Task<SirenDocument> IdentifiedAsync(SignedInCharacter character, string code)
    {
        using var response = await IdentifyAsync(character, code);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ReadAsync(response);
    }

    private Task<HttpResponseMessage> PictureAsync(SignedInCharacter character, Guid imageId) =>
        Characters.SendAsync(character, HttpMethod.Get, $"{PlayerImagesPath}/{imageId:D}");

    private static SignedInCharacter WithoutSession(SignedInCharacter character) =>
        character with { Cookies = character.Cookies.Split(';')[0] };
}
