using System.Net;
using SciFiLarpNetwork.Backend.Application.Items;
using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Domain.Items;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Contacts;
using SciFiLarpNetwork.Backend.Tests.Integration.Copies;
using SciFiLarpNetwork.Backend.Tests.Integration.NetworkSignIn;
using SciFiLarpNetwork.Backend.Tests.Integration.Substances;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;
using static SciFiLarpNetwork.Backend.Tests.Integration.Items.ItemTestData;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Items;

/// <summary>Identifying items by a code on their card over HTTP, and the player route for their pictures (WEBFORM-19).</summary>
[Collection("Items database")]
public sealed class ItemIdentificationApiTests(AdministratorAuthenticationFactory factory)
    : CardIdentificationApiTestsBase(factory, "item", "errors.notAnItem")
{
    private readonly ItemTestData items = new(factory);

    private readonly SubstanceTestData substances = new(factory);

    private readonly GameFlagTestData gameFlags = new(factory);

    [Fact]
    public async Task HomeOffersIdentifyingItemsWithoutASkillOrAnInbox()
    {
        var kira = await Characters.SignedInAsync(inbox: null);

        var session = await ReadAsync(await Characters.SendAsync(kira, HttpMethod.Get,
            "/local/api/v1/device/character-session"));

        Assert.Equal(IdentificationPath, session.LinkHref(IdentificationRelation));
    }

    [Fact]
    public async Task CardShowsItsItem()
    {
        var kira = await Characters.SignedInAsync();
        var card = await CardAsync(await items.ItemAsync());

        var item = await IdentifiedAsync(kira, card.QrCode);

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
        var kira = await Characters.SignedInAsync();
        var cell = await items.ItemAsync("Power cell");
        var card = await CardAsync(await items.ItemAsync("Medkit", new ItemComponent(cell.ItemId, 2)));

        var identified = await IdentifiedAsync(kira, card.QrCode);

        Assert.Equal(
            ["charges", "description", "effect", "expiresOn", "isUsedUp", "name", "typeName"],
            identified.Root.GetProperty("properties").EnumerateObject().Select(property => property.Name).Order());
    }

    [Fact]
    public async Task ComponentsAreNotSentAsEntitiesEither()
    {
        var kira = await Characters.SignedInAsync();
        var cell = await items.ItemAsync("Power cell");
        var card = await CardAsync(await items.ItemAsync("Medkit", new ItemComponent(cell.ItemId, 2)));

        using var response = await ResultAsync(kira, card.QrCode);

        Assert.DoesNotContain("Power cell", await response.Content.ReadAsStringAsync(Token), StringComparison.Ordinal);
    }

    [Fact]
    public async Task CardShowsTheCurrentDetailsOfItsItem()
    {
        var kira = await Characters.SignedInAsync();
        var item = await items.ItemAsync();
        var card = await CardAsync(item);
        await items.Items.UpdateItemAsync(item.ItemId, item.Version,
            Definition("Field kit", item.ItemTypeId, item.RarityId), Token);

        var identified = await IdentifiedAsync(kira, card.QrCode);

        Assert.Equal("Field kit", identified.Property("name").GetString());
    }

    [Fact]
    public async Task ChangingTheItemDuringTheWaitLeavesTheResultUnchanged()
    {
        var kira = await Characters.SignedInAsync();
        var item = await items.ItemAsync();
        var identificationId = await StartedAsync(kira, (await CardAsync(item)).QrCode);
        await items.Items.UpdateItemAsync(item.ItemId, item.Version,
            Definition("Field kit", item.ItemTypeId, item.RarityId), Token);
        PassTheWait();

        Assert.Equal("Medkit", (await AskedCardAsync(kira, identificationId)).Property("name").GetString());
    }

    [Fact]
    public async Task IdentifyingASubstanceStopsTheRunningIdentificationOfAnItem()
    {
        var kira = await Characters.SignedInAsync();
        await gameFlags.BuySkillAsync(kira.Summary.CharacterId, GameFlag.GivesChemicalIdentification);
        var running = await StartedAsync(kira, (await CardAsync()).QrCode);
        using var other = await Characters.SendAsync(kira, HttpMethod.Post,
            "/local/api/v1/device/substance-identification/identifications",
            new { requestId = Guid.NewGuid(), code = await SubstanceQrCodeAsync() });

        using var response = await AskAsync(kira, running);

        Assert.Equal((HttpStatusCode.Created, Stopped), (other.StatusCode, await ErrorAsync(response)));
    }

    [Fact]
    public async Task IdentificationOfAnotherCharacterCannotBeRead()
    {
        var kira = await Characters.SignedInAsync();
        var zed = await Characters.SignedInAsync("Zed", "zed");
        var identificationId = await StartedAsync(kira, (await CardAsync()).QrCode);

        using var response = await AskAsync(zed, identificationId);

        Assert.Equal(Stopped, await ErrorAsync(response));
    }

    [Fact]
    public async Task CardOfAnArchivedItemIsIdentified()
    {
        var kira = await Characters.SignedInAsync();
        var item = await items.ItemAsync();
        var card = await CardAsync(item);
        await items.Items.ArchiveItemAsync(item.ItemId, Token);

        var identified = await IdentifiedAsync(kira, card.QrCode);

        Assert.Equal(("Medkit", false),
            (identified.Property("name").GetString(), identified.Property("isUsedUp").GetBoolean()));
    }

    [Fact]
    public async Task SubstanceCardIsNotAnItem()
    {
        var kira = await Characters.SignedInAsync();

        using var response = await IdentifyAsync(kira, await SubstanceQrCodeAsync());

        Assert.Equal(WrongKind, await ErrorAsync(response));
    }

    [Trait("Category", "Typst")]
    [Fact]
    public async Task PrintedCodeOfASubstanceCardIsNotAnItem()
    {
        var kira = await Characters.SignedInAsync();

        using var response = await IdentifyAsync(kira, await PrintedCodeAsync(await SubstanceQrCodeAsync()));

        Assert.Equal(WrongKind, await ErrorAsync(response));
    }

    [Fact]
    public async Task AdministratorPictureEndpointRefusesACharacterSession()
    {
        var kira = await Characters.SignedInAsync();
        var (_, imageId) = await CardWithPictureAsync(ItemTestImages.Png());

        using var response = await Characters.SendAsync(kira, HttpMethod.Get, $"/local/api/v1/item-images/{imageId:D}");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private protected override Task<SignedInCharacter> IdentifierAsync() => Characters.SignedInAsync();

    private protected override async Task<IdentifiableCard> CardAsync() => await CardAsync(await items.ItemAsync());

    private protected override async Task<(IdentifiableCard Card, Guid ImageId)> CardWithPictureAsync(byte[] picture)
    {
        var item = await items.ItemAsync();
        var pictured = (await items.Images.SetImageAsync(item.ItemId, item.Version, picture, Token)).Value!;
        return (await CardAsync(pictured), pictured.ImageId!.Value);
    }

    private protected override WaitTimes WithWait(int seconds) =>
        WaitTimes.Default with { ItemIdentificationSeconds = seconds };

    private protected override Task DeactivateAsync(IdentifiableCard card) =>
        items.Copies.DeactivateCopyAsync(card.CopyId, Token);

    /// <summary>Prints the item's only card.</summary>
    private async Task<IdentifiableCard> CardAsync(ItemSummary item)
    {
        await items.Prints.PrintAsync(Guid.NewGuid(), [item.ItemId], 1, Token);
        var copy = Assert.Single((await items.Copies.GetCopiesAsync(item.ItemId, Token))!);
        return new IdentifiableCard(copy.CopyId, copy.QrCode);
    }

    private async Task<string> SubstanceQrCodeAsync()
    {
        var antidote = await substances.SubstanceAsync("Antidote");
        return (await substances.Prints.PrintAsync(Guid.NewGuid(), [antidote.SubstanceId], 1, Token)).Value!.Cards.Single().QrCode;
    }
}
