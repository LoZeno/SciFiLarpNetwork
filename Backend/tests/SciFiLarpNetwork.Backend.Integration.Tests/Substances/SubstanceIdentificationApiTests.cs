using System.Net;
using System.Text.Json;
using SciFiLarpNetwork.Backend.Application.Substances;
using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Domain.Substances;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Contacts;
using SciFiLarpNetwork.Backend.Tests.Integration.Copies;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using SciFiLarpNetwork.Backend.Tests.Integration.Items;
using SciFiLarpNetwork.Backend.Tests.Integration.NetworkSignIn;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;
using static SciFiLarpNetwork.Backend.Tests.Integration.Substances.SubstanceTestData;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Substances;

/// <summary>Identifying substances by a code on their card over HTTP, and the player route for their pictures (WEBFORM-20).</summary>
[Collection("Substances database")]
public sealed class SubstanceIdentificationApiTests(AdministratorAuthenticationFactory factory)
    : CardIdentificationApiTestsBase(factory, "substance", "errors.notASubstance")
{
    private static readonly ErrorSnapshot NotIdentifiable =
        new(HttpStatusCode.Forbidden, "errors.substanceNotIdentifiable");

    private static readonly ErrorSnapshot SkillRequired =
        new(HttpStatusCode.Forbidden, "errors.characterSkillRequired");

    private readonly GameFlagTestData gameFlags = new(factory);

    private readonly ItemTestData items = new(factory);

    private readonly SubstanceTestData substances = new(factory);

    [Fact]
    public async Task HomeOffersIdentifyingSubstancesToACharacterWithTheSkill()
    {
        var kira = await IdentifierAsync();

        Assert.Equal(IdentificationPath, (await SessionAsync(kira)).LinkHref(IdentificationRelation));
    }

    [Fact]
    public async Task HomeDoesNotOfferIdentifyingSubstancesWithoutTheSkill()
    {
        var kira = await Characters.SignedInAsync();

        Assert.DoesNotContain(IdentificationRelation, (await SessionAsync(kira)).Root.GetRawText(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task HomeOffersIdentifyingSubstancesWhenItIsOpenToEveryone()
    {
        var kira = await Characters.SignedInAsync();
        await OpenToEveryoneAsync();

        Assert.Equal(IdentificationPath, (await SessionAsync(kira)).LinkHref(IdentificationRelation));
    }

    [Theory]
    [InlineData(SubstanceRole.Medicine, "medicine")]
    [InlineData(SubstanceRole.Ingredient, "ingredient")]
    public async Task CardShowsItsSubstance(SubstanceRole role, string roleName)
    {
        var kira = await IdentifierAsync();
        var card = await CardAsync(await substances.SubstanceAsync("Antidote", role));

        var substance = await IdentifiedAsync(kira, card.QrCode);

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
        var kira = await IdentifierAsync();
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
        var kira = await IdentifierAsync();
        var card = await CardAsync(await AntidoteWithARecipeAsync());

        using var response = await IdentifyAsync(kira, card.QrCode);

        Assert.DoesNotContain("Blue moss", await response.Content.ReadAsStringAsync(Token), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(SubstanceRole.Toxin)]
    [InlineData(SubstanceRole.Drug)]
    public async Task SubstanceOfARoleTheCharacterCannotReadIsRefused(SubstanceRole role)
    {
        var kira = await IdentifierAsync();
        var card = await CardAsync(await substances.SubstanceAsync("Nightshade", role));

        using var response = await IdentifyAsync(kira, card.QrCode);

        Assert.Equal(NotIdentifiable, await ErrorAsync(response));
    }

    [Trait("Category", "Typst")]
    [Fact]
    public async Task PrintedCodeOfARoleTheCharacterCannotReadIsRefused()
    {
        var kira = await IdentifierAsync();
        var card = await CardAsync(await substances.SubstanceAsync("Nightshade", SubstanceRole.Toxin));

        using var response = await IdentifyAsync(kira, await PrintedCodeAsync(card.QrCode));

        Assert.Equal(NotIdentifiable, await ErrorAsync(response));
    }

    [Fact]
    public async Task RefusalSaysNothingOfTheSubstance()
    {
        var kira = await IdentifierAsync();
        var card = await CardAsync(await substances.SubstanceAsync("Nightshade", SubstanceRole.Toxin));

        using var response = await IdentifyAsync(kira, card.QrCode);

        Assert.DoesNotContain("Nightshade", await response.Content.ReadAsStringAsync(Token), StringComparison.Ordinal);
    }

    [Fact]
    public async Task CharacterWithoutTheSkillIsRefused()
    {
        var kira = await Characters.SignedInAsync();
        var card = await CardAsync();

        using var response = await IdentifyAsync(kira, card.QrCode);

        Assert.Equal(SkillRequired, await ErrorAsync(response));
    }

    [Fact]
    public async Task EveryCharacterIdentifiesASubstanceWhenItIsOpenToEveryone()
    {
        var kira = await Characters.SignedInAsync();
        await OpenToEveryoneAsync();

        var substance = await IdentifiedAsync(kira, (await CardAsync()).QrCode);

        Assert.Equal("Antidote", substance.Property("name").GetString());
    }

    [Fact]
    public async Task OpeningItToEveryoneDoesNotOpenToxins()
    {
        var kira = await Characters.SignedInAsync();
        await OpenToEveryoneAsync();
        var card = await CardAsync(await substances.SubstanceAsync("Nightshade", SubstanceRole.Toxin));

        using var response = await IdentifyAsync(kira, card.QrCode);

        Assert.Equal(NotIdentifiable, await ErrorAsync(response));
    }

    [Fact]
    public async Task CardShowsTheCurrentDetailsOfItsSubstance()
    {
        var kira = await IdentifierAsync();
        var substance = await substances.SubstanceAsync("Antidote");
        var card = await CardAsync(substance);
        await substances.Substances.UpdateSubstanceAsync(substance.SubstanceId, substance.Version,
            Definition("Cure-all", substance.SubstanceTypeId, substance.RarityId), Token);

        var identified = await IdentifiedAsync(kira, card.QrCode);

        Assert.Equal("Cure-all", identified.Property("name").GetString());
    }

    [Fact]
    public async Task CardOfAnArchivedSubstanceIsIdentified()
    {
        var kira = await IdentifierAsync();
        var substance = await substances.SubstanceAsync("Antidote");
        var card = await CardAsync(substance);
        await substances.ArchivedAsync(substance);

        var identified = await IdentifiedAsync(kira, card.QrCode);

        Assert.Equal(("Antidote", false),
            (identified.Property("name").GetString(), identified.Property("isUsedUp").GetBoolean()));
    }

    [Fact]
    public async Task ItemCardIsNotASubstance()
    {
        var kira = await IdentifierAsync();
        var medkit = await items.ItemAsync();
        var card = (await items.Prints.PrintAsync(Guid.NewGuid(), [medkit.ItemId], 1, Token)).Value!.Cards.Single();

        using var response = await IdentifyAsync(kira, card.QrCode);

        Assert.Equal(WrongKind, await ErrorAsync(response));
    }

    /// <summary>A signed-in character that owns a skill with Gives Chemical Identification.</summary>
    private protected override async Task<SignedInCharacter> IdentifierAsync()
    {
        var character = await Characters.SignedInAsync();
        await gameFlags.BuySkillAsync(character.Summary.CharacterId, GameFlag.GivesChemicalIdentification);
        return character;
    }

    private protected override async Task<IdentifiableCard> CardAsync() =>
        await CardAsync(await substances.SubstanceAsync("Antidote"));

    private protected override async Task<(IdentifiableCard Card, Guid ImageId)> CardWithPictureAsync(byte[] picture)
    {
        var substance = await substances.SubstanceAsync("Antidote");
        var pictured = (await substances.Images.SetImageAsync(substance.SubstanceId, substance.Version, picture, Token)).Value!;
        return (await CardAsync(pictured), pictured.ImageId!.Value);
    }

    private protected override Task DeactivateAsync(IdentifiableCard card) =>
        substances.Copies.DeactivateCopyAsync(card.CopyId, Token);

    private Task OpenToEveryoneAsync() =>
        gameFlags.SaveOpenToEveryoneAsync(0, OpenToEveryone.Default with { SubstanceIdentification = true });

    private async Task<SirenDocument> SessionAsync(SignedInCharacter character) =>
        await ReadAsync(await Characters.SendAsync(character, HttpMethod.Get, "/local/api/v1/device/character-session"));

    /// <summary>Prints the substance's only card.</summary>
    private async Task<IdentifiableCard> CardAsync(SubstanceSummary substance)
    {
        await substances.Prints.PrintAsync(Guid.NewGuid(), [substance.SubstanceId], 1, Token);
        var copy = Assert.Single((await substances.Copies.GetCopiesAsync(substance.SubstanceId, Token))!);
        return new IdentifiableCard(copy.CopyId, copy.QrCode);
    }

    private async Task<SubstanceSummary> AntidoteWithARecipeAsync()
    {
        var moss = await substances.IngredientAsync("Blue moss");
        return await substances.SubstanceAsync("Antidote", SubstanceRole.Medicine,
            new SubstanceIngredient(moss.SubstanceId, 2));
    }
}
