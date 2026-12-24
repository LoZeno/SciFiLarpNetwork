using System.Net;
using System.Text.Json;
using SciFiLarpNetwork.Backend.Application.Substances;
using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Domain.Substances;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Contacts;
using SciFiLarpNetwork.Backend.Tests.Integration.Datapads;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using SciFiLarpNetwork.Backend.Tests.Integration.Items;
using SciFiLarpNetwork.Backend.Tests.Integration.NetworkSignIn;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;
using static SciFiLarpNetwork.Backend.Tests.Integration.Substances.SubstanceTestData;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Substances;

/// <summary>Identifying substances by the QR code of a card over HTTP, and the player route for their pictures (WEBFORM-20).</summary>
[Collection("Substances database")]
public sealed class SubstanceIdentificationApiTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private const string IdentificationPath = "/local/api/v1/device/substance-identification";

    private const string IdentificationRelation = "urn:scifilarnetwork:rels:substance-identification";

    private const string PlayerImagesPath = "/local/api/v1/device/substance-images";

    private const string ImageRelation = "urn:scifilarnetwork:rels:substance-image";

    private static readonly ErrorSnapshot NotASubstance = new(HttpStatusCode.Conflict, "errors.notASubstance");

    private static readonly ErrorSnapshot NotIdentifiable =
        new(HttpStatusCode.Forbidden, "errors.substanceNotIdentifiable");

    private static readonly ErrorSnapshot NotRecognized = new(HttpStatusCode.NotFound, "errors.codeNotRecognized");

    private static readonly ErrorSnapshot SkillRequired =
        new(HttpStatusCode.Forbidden, "errors.characterSkillRequired");

    private readonly ContactsTestData characters = new(factory);

    private readonly GameFlagTestData gameFlags = new(factory);

    private readonly SubstanceTestData substances = new(factory);

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task HomeOffersIdentifyingSubstancesToACharacterWithTheSkill()
    {
        var kira = await ChemistAsync();

        Assert.Equal(IdentificationPath, (await SessionAsync(kira)).LinkHref(IdentificationRelation));
    }

    [Fact]
    public async Task HomeDoesNotOfferIdentifyingSubstancesWithoutTheSkill()
    {
        var kira = await characters.SignedInAsync();

        Assert.DoesNotContain(IdentificationRelation, (await SessionAsync(kira)).Root.GetRawText(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task HomeOffersIdentifyingSubstancesWhenItIsOpenToEveryone()
    {
        var kira = await characters.SignedInAsync();
        await OpenToEveryoneAsync();

        Assert.Equal(IdentificationPath, (await SessionAsync(kira)).LinkHref(IdentificationRelation));
    }

    [Fact]
    public async Task IdentificationOffersIdentifyingASubstance()
    {
        var kira = await ChemistAsync();

        var identification = await ReadAsync(await characters.SendAsync(kira, HttpMethod.Get, IdentificationPath));

        Assert.Equal(["identify-substance"], identification.ActionNames());
    }

    [Theory]
    [InlineData(SubstanceRole.Medicine, "medicine")]
    [InlineData(SubstanceRole.Ingredient, "ingredient")]
    public async Task CardShowsItsSubstance(SubstanceRole role, string roleName)
    {
        var kira = await ChemistAsync();
        var card = await CardAsync(await substances.SubstanceAsync("Antidote", role));

        var substance = await IdentifiedAsync(kira, card);

        Assert.Equal(
            ("Antidote", "Type of Antidote", roleName, "A clear liquid.", "Heals two wounds.", "ingestion", 3,
                "2027-05-01", false),
            (substance.Property("name").GetString(), substance.Property("typeName").GetString(),
                substance.Property("role").GetString(), substance.Property("description").GetString(),
                substance.Property("effect").GetString(), substance.Property("useMode").GetString(),
                substance.Property("efficacy").GetInt32(), substance.Property("expiresOn").GetString(),
                substance.Property("isUsedUp").GetBoolean()));
    }

    [Fact]
    public async Task AdministratorDataIsNeverSent()
    {
        var kira = await ChemistAsync();
        var card = await CardAsync(await AntidoteWithARecipeAsync());

        using var response = await IdentifyAsync(kira, card.QrCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Token));

        Assert.Equal(
            ["description", "effect", "efficacy", "expiresOn", "isUsedUp", "name", "role", "typeName", "useMode"],
            body.RootElement.GetProperty("properties").EnumerateObject().Select(property => property.Name).Order());
    }

    [Fact]
    public async Task RecipeIsNotSentAsEntitiesEither()
    {
        var kira = await ChemistAsync();
        var card = await CardAsync(await AntidoteWithARecipeAsync());

        using var response = await IdentifyAsync(kira, card.QrCode);

        Assert.DoesNotContain("Blue moss", await response.Content.ReadAsStringAsync(Token), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(SubstanceRole.Toxin)]
    [InlineData(SubstanceRole.Drug)]
    public async Task SubstanceOfARoleTheCharacterCannotReadIsRefused(SubstanceRole role)
    {
        var kira = await ChemistAsync();
        var card = await CardAsync(await substances.SubstanceAsync("Nightshade", role));

        using var response = await IdentifyAsync(kira, card.QrCode);

        Assert.Equal(NotIdentifiable, await ErrorAsync(response));
    }

    [Fact]
    public async Task RefusalSaysNothingOfTheSubstance()
    {
        var kira = await ChemistAsync();
        var card = await CardAsync(await substances.SubstanceAsync("Nightshade", SubstanceRole.Toxin));

        using var response = await IdentifyAsync(kira, card.QrCode);

        Assert.DoesNotContain("Nightshade", await response.Content.ReadAsStringAsync(Token), StringComparison.Ordinal);
    }

    [Fact]
    public async Task CharacterWithoutTheSkillIsRefused()
    {
        var kira = await characters.SignedInAsync();
        var card = await CardAsync(await substances.SubstanceAsync("Antidote"));

        using var response = await IdentifyAsync(kira, card.QrCode);

        Assert.Equal(SkillRequired, await ErrorAsync(response));
    }

    [Fact]
    public async Task EveryCharacterIdentifiesASubstanceWhenItIsOpenToEveryone()
    {
        var kira = await characters.SignedInAsync();
        await OpenToEveryoneAsync();

        var substance = await IdentifiedAsync(kira, await CardAsync(await substances.SubstanceAsync("Antidote")));

        Assert.Equal("Antidote", substance.Property("name").GetString());
    }

    [Fact]
    public async Task OpeningItToEveryoneDoesNotOpenToxins()
    {
        var kira = await characters.SignedInAsync();
        await OpenToEveryoneAsync();
        var card = await CardAsync(await substances.SubstanceAsync("Nightshade", SubstanceRole.Toxin));

        using var response = await IdentifyAsync(kira, card.QrCode);

        Assert.Equal(NotIdentifiable, await ErrorAsync(response));
    }

    [Fact]
    public async Task CardShowsTheCurrentDetailsOfItsSubstance()
    {
        var kira = await ChemistAsync();
        var substance = await substances.SubstanceAsync("Antidote");
        var card = await CardAsync(substance);
        await substances.Substances.UpdateSubstanceAsync(substance.SubstanceId, substance.Version,
            Definition("Cure-all", substance.SubstanceTypeId, substance.RarityId), Token);

        var identified = await IdentifiedAsync(kira, card);

        Assert.Equal("Cure-all", identified.Property("name").GetString());
    }

    [Fact]
    public async Task CodeTypedByAScannerInCapitalsAndWithSpacesIsIdentified()
    {
        var kira = await ChemistAsync();
        var card = await CardAsync(await substances.SubstanceAsync("Antidote"));

        using var response = await IdentifyAsync(kira, $" {card.QrCode.ToUpperInvariant()} ");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task DeactivatedCardIsIdentifiedAsUsedUp()
    {
        var kira = await ChemistAsync();
        var card = await CardAsync(await substances.SubstanceAsync("Antidote"));
        await substances.Copies.DeactivateCopyAsync(card.CopyId, Token);

        var substance = await IdentifiedAsync(kira, card);

        Assert.True(substance.Property("isUsedUp").GetBoolean());
    }

    [Fact]
    public async Task CardOfAnArchivedSubstanceIsIdentified()
    {
        var kira = await ChemistAsync();
        var substance = await substances.SubstanceAsync("Antidote");
        var card = await CardAsync(substance);
        await substances.ArchivedAsync(substance);

        var identified = await IdentifiedAsync(kira, card);

        Assert.Equal(("Antidote", false),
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
        var kira = await ChemistAsync();

        using var response = await IdentifyAsync(kira, code);

        Assert.Equal(NotRecognized, await ErrorAsync(response));
    }

    [Fact]
    public async Task NetworkAccessCodeIsAnsweredLikeAnUnknownCode()
    {
        var kira = await ChemistAsync();

        using var response = await IdentifyAsync(kira, kira.CardCode);

        Assert.Equal(NotRecognized, await ErrorAsync(response));
    }

    [Fact]
    public async Task ItemCardIsNotASubstance()
    {
        var kira = await ChemistAsync();
        var items = new ItemTestData(factory);
        var medkit = await items.ItemAsync();
        var card = (await items.Prints.PrintAsync(Guid.NewGuid(), [medkit.ItemId], 1, Token)).Value!.Cards.Single();

        using var response = await IdentifyAsync(kira, card.QrCode);

        Assert.Equal(NotASubstance, await ErrorAsync(response));
    }

    [Fact]
    public async Task DatapadCardIsNotASubstance()
    {
        var kira = await ChemistAsync();
        var datapads = new DatapadReaderTestData(factory);
        var card = await datapads.CardAsync(await datapads.DatapadAsync());

        using var response = await IdentifyAsync(kira, card.QrCode);

        Assert.Equal(NotASubstance, await ErrorAsync(response));
    }

    [Fact]
    public async Task CharacterCardIsNotASubstance()
    {
        var kira = await ChemistAsync();

        using var response = await IdentifyAsync(kira, kira.Summary.QrIdentifier);

        Assert.Equal(NotASubstance, await ErrorAsync(response));
    }

    [Fact]
    public async Task IdentifyingNeedsACharacterSession()
    {
        var kira = await ChemistAsync();
        var card = await CardAsync(await substances.SubstanceAsync("Antidote"));

        using var response = await IdentifyAsync(WithoutSession(kira), card.QrCode);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task SubstanceWithoutAPictureHasNoPictureLink()
    {
        var kira = await ChemistAsync();
        var card = await CardAsync(await substances.SubstanceAsync("Antidote"));

        using var response = await IdentifyAsync(kira, card.QrCode);

        Assert.DoesNotContain(ImageRelation, await response.Content.ReadAsStringAsync(Token), StringComparison.Ordinal);
    }

    [Fact]
    public async Task PictureOfAnIdentifiedSubstanceIsServedToTheCharacter()
    {
        var kira = await ChemistAsync();
        var picture = ItemTestImages.Png();
        var identified = await IdentifiedAsync(kira, await CardAsync(await SubstanceWithPictureAsync(picture)));

        using var response = await characters.SendAsync(kira, HttpMethod.Get, identified.LinkHref(ImageRelation)!);

        Assert.Equal(picture, await response.Content.ReadAsByteArrayAsync(Token));
    }

    [Fact]
    public async Task PictureIsServedWithItsStoredTypeOnly()
    {
        var kira = await characters.SignedInAsync();
        var substance = await SubstanceWithPictureAsync(ItemTestImages.Png());

        using var response = await characters.SendAsync(kira, HttpMethod.Get, $"{PlayerImagesPath}/{substance.ImageId:D}");

        Assert.Equal(("image/png", "nosniff"),
            (response.Content.Headers.ContentType?.MediaType, response.Headers.GetValues("X-Content-Type-Options").Single()));
    }

    [Fact]
    public async Task PictureNeedsACharacterSession()
    {
        var kira = await characters.SignedInAsync();
        var substance = await SubstanceWithPictureAsync(ItemTestImages.Png());

        using var response = await characters.SendAsync(WithoutSession(kira), HttpMethod.Get,
            $"{PlayerImagesPath}/{substance.ImageId:D}");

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

    /// <summary>A signed-in character that owns a skill with Gives Chemical Identification.</summary>
    private async Task<SignedInCharacter> ChemistAsync()
    {
        var character = await characters.SignedInAsync();
        await gameFlags.BuySkillAsync(character.Summary.CharacterId, GameFlag.GivesChemicalIdentification);
        return character;
    }

    private Task OpenToEveryoneAsync() =>
        gameFlags.SaveOpenToEveryoneAsync(0, OpenToEveryone.Default with { SubstanceIdentification = true });

    private async Task<SirenDocument> SessionAsync(SignedInCharacter character) =>
        await ReadAsync(await characters.SendAsync(character, HttpMethod.Get, "/local/api/v1/device/character-session"));

    private Task<HttpResponseMessage> IdentifyAsync(SignedInCharacter character, string? code) =>
        characters.SendAsync(character, HttpMethod.Post, $"{IdentificationPath}/identifications", new { code });

    private async Task<SirenDocument> IdentifiedAsync(SignedInCharacter character, SubstanceCopySummary card)
    {
        using var response = await IdentifyAsync(character, card.QrCode);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ReadAsync(response);
    }

    /// <summary>Prints the substance's only card.</summary>
    private async Task<SubstanceCopySummary> CardAsync(SubstanceSummary substance)
    {
        await substances.Prints.PrintAsync(Guid.NewGuid(), [substance.SubstanceId], 1, Token);
        return Assert.Single((await substances.Copies.GetCopiesAsync(substance.SubstanceId, Token))!);
    }

    private async Task<SubstanceSummary> AntidoteWithARecipeAsync()
    {
        var moss = await substances.IngredientAsync("Blue moss");
        return await substances.SubstanceAsync("Antidote", SubstanceRole.Medicine,
            new SubstanceIngredient(moss.SubstanceId, 2));
    }

    private async Task<SubstanceSummary> SubstanceWithPictureAsync(byte[] picture)
    {
        var substance = await substances.SubstanceAsync("Antidote");
        return (await substances.Images.SetImageAsync(substance.SubstanceId, substance.Version, picture, Token)).Value!;
    }

    private static SignedInCharacter WithoutSession(SignedInCharacter character) =>
        character with { Cookies = character.Cookies.Split(';')[0] };
}
