using System.Net;
using SciFiLarpNetwork.Backend.Application.Items;
using SciFiLarpNetwork.Backend.Domain.Items;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Contacts;
using SciFiLarpNetwork.Backend.Tests.Integration.Datapads;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using SciFiLarpNetwork.Backend.Tests.Integration.Substances;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;
using static SciFiLarpNetwork.Backend.Tests.Integration.Items.ItemTestData;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Items;

/// <summary>Identifying items by the QR code of a card over HTTP, and the player route for their pictures (WEBFORM-19).</summary>
[Collection("Items database")]
public sealed class ItemIdentificationApiTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private const string IdentificationPath = "/local/api/v1/device/item-identification";

    private const string PlayerImagesPath = "/local/api/v1/device/item-images";

    private const string ImageRelation = "urn:scifilarnetwork:rels:item-image";

    private static readonly ErrorSnapshot NotAnItem = new(HttpStatusCode.Conflict, "errors.notAnItem");

    private static readonly ErrorSnapshot NotRecognized = new(HttpStatusCode.NotFound, "errors.codeNotRecognized");

    private readonly ContactsTestData characters = new(factory);

    private readonly ItemTestData items = new(factory);

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task HomeOffersIdentifyingItemsWithoutASkillOrAnInbox()
    {
        var kira = await characters.SignedInAsync(inbox: null);

        var session = await ReadAsync(await characters.SendAsync(kira, HttpMethod.Get,
            "/local/api/v1/device/character-session"));

        Assert.Equal(IdentificationPath, session.LinkHref("urn:scifilarnetwork:rels:item-identification"));
    }

    [Fact]
    public async Task IdentificationOffersIdentifyingAnItem()
    {
        var kira = await characters.SignedInAsync();

        var identification = await ReadAsync(await characters.SendAsync(kira, HttpMethod.Get, IdentificationPath));

        Assert.Equal(["identify-item"], identification.ActionNames());
    }

    [Fact]
    public async Task CardShowsItsItem()
    {
        var kira = await characters.SignedInAsync();
        var card = await CardAsync(await items.ItemAsync());

        var item = await IdentifiedAsync(kira, card);

        Assert.Equal(
            ("Medkit", "Type of Medkit", "A small kit.", "Heals two wounds.", 3, "2027-05-01", false),
            (item.Property("name").GetString(), item.Property("typeName").GetString(),
                item.Property("description").GetString(), item.Property("effect").GetString(),
                item.Property("charges").GetInt32(), item.Property("expiresOn").GetString(),
                item.Property("isUsedUp").GetBoolean()));
    }

    [Fact]
    public async Task AdministratorDataIsNeverSent()
    {
        var kira = await characters.SignedInAsync();
        var cell = await items.ItemAsync("Power cell");
        var card = await CardAsync(await items.ItemAsync("Medkit", new ItemComponent(cell.ItemId, 2)));

        using var response = await IdentifyAsync(kira, card.QrCode);
        using var body = System.Text.Json.JsonDocument.Parse(await response.Content.ReadAsStringAsync(Token));

        Assert.Equal(
            ["charges", "description", "effect", "expiresOn", "isUsedUp", "name", "typeName"],
            body.RootElement.GetProperty("properties").EnumerateObject().Select(property => property.Name).Order());
    }

    [Fact]
    public async Task ComponentsAreNotSentAsEntitiesEither()
    {
        var kira = await characters.SignedInAsync();
        var cell = await items.ItemAsync("Power cell");
        var card = await CardAsync(await items.ItemAsync("Medkit", new ItemComponent(cell.ItemId, 2)));

        using var response = await IdentifyAsync(kira, card.QrCode);

        Assert.DoesNotContain("Power cell", await response.Content.ReadAsStringAsync(Token), StringComparison.Ordinal);
    }

    [Fact]
    public async Task CardShowsTheCurrentDetailsOfItsItem()
    {
        var kira = await characters.SignedInAsync();
        var item = await items.ItemAsync();
        var card = await CardAsync(item);
        await items.Items.UpdateItemAsync(item.ItemId, item.Version,
            Definition("Field kit", item.ItemTypeId, item.RarityId), Token);

        var identified = await IdentifiedAsync(kira, card);

        Assert.Equal("Field kit", identified.Property("name").GetString());
    }

    [Fact]
    public async Task CodeTypedByAScannerInCapitalsAndWithSpacesIsIdentified()
    {
        var kira = await characters.SignedInAsync();
        var card = await CardAsync(await items.ItemAsync());

        using var response = await IdentifyAsync(kira, $" {card.QrCode.ToUpperInvariant()} ");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task DeactivatedCardIsIdentifiedAsUsedUp()
    {
        var kira = await characters.SignedInAsync();
        var card = await CardAsync(await items.ItemAsync());
        await items.Copies.DeactivateCopyAsync(card.CopyId, Token);

        var item = await IdentifiedAsync(kira, card);

        Assert.True(item.Property("isUsedUp").GetBoolean());
    }

    [Fact]
    public async Task CardOfAnArchivedItemIsIdentified()
    {
        var kira = await characters.SignedInAsync();
        var item = await items.ItemAsync();
        var card = await CardAsync(item);
        await items.Items.ArchiveItemAsync(item.ItemId, Token);

        var identified = await IdentifiedAsync(kira, card);

        Assert.Equal(("Medkit", false),
            (identified.Property("name").GetString(), identified.Property("isUsedUp").GetBoolean()));
    }

    [Theory]
    [InlineData("11112222333344445555666677778888")]
    [InlineData("1111222233334444555566667777888Z")]
    [InlineData("https://example.com/menu")]
    [InlineData("")]
    [InlineData(null)]
    public async Task UnknownCodeIsNotRecognized(string? code)
    {
        var kira = await characters.SignedInAsync();

        using var response = await IdentifyAsync(kira, code);

        Assert.Equal(NotRecognized, await ErrorAsync(response));
    }

    [Fact]
    public async Task NetworkAccessCodeIsAnsweredLikeAnUnknownCode()
    {
        var kira = await characters.SignedInAsync();

        using var response = await IdentifyAsync(kira, kira.CardCode);

        Assert.Equal(NotRecognized, await ErrorAsync(response));
    }

    [Fact]
    public async Task SubstanceCardIsNotAnItem()
    {
        var kira = await characters.SignedInAsync();
        var substances = new SubstanceTestData(factory);
        var antidote = await substances.SubstanceAsync("Antidote");
        var card = (await substances.Prints.PrintAsync(Guid.NewGuid(), [antidote.SubstanceId], 1, Token)).Value!.Cards.Single();

        using var response = await IdentifyAsync(kira, card.QrCode);

        Assert.Equal(NotAnItem, await ErrorAsync(response));
    }

    [Fact]
    public async Task DatapadCardIsNotAnItem()
    {
        var kira = await characters.SignedInAsync();
        var datapads = new DatapadReaderTestData(factory);
        var card = await datapads.CardAsync(await datapads.DatapadAsync());

        using var response = await IdentifyAsync(kira, card.QrCode);

        Assert.Equal(NotAnItem, await ErrorAsync(response));
    }

    [Fact]
    public async Task CharacterCardIsNotAnItem()
    {
        var kira = await characters.SignedInAsync();

        using var response = await IdentifyAsync(kira, kira.Summary.QrIdentifier);

        Assert.Equal(NotAnItem, await ErrorAsync(response));
    }

    [Fact]
    public async Task IdentifyingNeedsACharacterSession()
    {
        var kira = await characters.SignedInAsync();
        var card = await CardAsync(await items.ItemAsync());

        using var response = await IdentifyAsync(WithoutSession(kira), card.QrCode);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task ItemWithoutAPictureHasNoPictureLink()
    {
        var kira = await characters.SignedInAsync();
        var card = await CardAsync(await items.ItemAsync());

        using var response = await IdentifyAsync(kira, card.QrCode);

        Assert.DoesNotContain(ImageRelation, await response.Content.ReadAsStringAsync(Token), StringComparison.Ordinal);
    }

    [Fact]
    public async Task PictureOfAnIdentifiedItemIsServedToTheCharacter()
    {
        var kira = await characters.SignedInAsync();
        var picture = ItemTestImages.Png();
        var identified = await IdentifiedAsync(kira, await CardAsync(await ItemWithPictureAsync(picture)));

        using var response = await characters.SendAsync(kira, HttpMethod.Get, identified.LinkHref(ImageRelation)!);

        Assert.Equal(picture, await response.Content.ReadAsByteArrayAsync(Token));
    }

    [Fact]
    public async Task PictureIsServedWithItsStoredTypeOnly()
    {
        var kira = await characters.SignedInAsync();
        var item = await ItemWithPictureAsync(ItemTestImages.Png());

        using var response = await characters.SendAsync(kira, HttpMethod.Get, $"{PlayerImagesPath}/{item.ImageId:D}");

        Assert.Equal(("image/png", "nosniff"),
            (response.Content.Headers.ContentType?.MediaType, response.Headers.GetValues("X-Content-Type-Options").Single()));
    }

    [Fact]
    public async Task PictureNeedsACharacterSession()
    {
        var kira = await characters.SignedInAsync();
        var item = await ItemWithPictureAsync(ItemTestImages.Png());

        using var response = await characters.SendAsync(WithoutSession(kira), HttpMethod.Get,
            $"{PlayerImagesPath}/{item.ImageId:D}");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task UnknownPictureIsNotFound()
    {
        var kira = await characters.SignedInAsync();

        using var response = await characters.SendAsync(kira, HttpMethod.Get, $"{PlayerImagesPath}/{Guid.NewGuid():D}");

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.NotFound, "errors.notFound"), await ErrorAsync(response));
    }

    [Fact]
    public async Task PlayersGetNoPictureList()
    {
        var kira = await characters.SignedInAsync();

        using var response = await characters.SendAsync(kira, HttpMethod.Get, PlayerImagesPath);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task AdministratorPictureEndpointRefusesACharacterSession()
    {
        var kira = await characters.SignedInAsync();
        var item = await ItemWithPictureAsync(ItemTestImages.Png());

        using var response = await characters.SendAsync(kira, HttpMethod.Get, $"/local/api/v1/item-images/{item.ImageId:D}");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private Task<HttpResponseMessage> IdentifyAsync(SignedInCharacter character, string? code) =>
        characters.SendAsync(character, HttpMethod.Post, $"{IdentificationPath}/identifications", new { code });

    private async Task<SirenDocument> IdentifiedAsync(SignedInCharacter character, ItemCopySummary card)
    {
        using var response = await IdentifyAsync(character, card.QrCode);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ReadAsync(response);
    }

    /// <summary>Prints the item's only card.</summary>
    private async Task<ItemCopySummary> CardAsync(ItemSummary item)
    {
        await items.Prints.PrintAsync(Guid.NewGuid(), [item.ItemId], 1, Token);
        return Assert.Single((await items.Copies.GetCopiesAsync(item.ItemId, Token))!);
    }

    private async Task<ItemSummary> ItemWithPictureAsync(byte[] picture)
    {
        var item = await items.ItemAsync();
        return (await items.Images.SetImageAsync(item.ItemId, item.Version, picture, Token)).Value!;
    }

    private static SignedInCharacter WithoutSession(SignedInCharacter character) =>
        character with { Cookies = character.Cookies.Split(';')[0] };
}
