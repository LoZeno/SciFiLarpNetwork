using System.Net;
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

/// <summary>Identifying substances by a code on their card over HTTP, and the player route for their pictures (WEBFORM-20, WEBFORM-21).</summary>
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

    [Theory]
    [InlineData(GameFlag.GivesChemicalIdentification)]
    [InlineData(GameFlag.GivesToxinIdentification)]
    public async Task HomeOffersIdentifyingSubstancesToACharacterWithTheSkill(GameFlag gameFlag)
    {
        var kira = await IdentifierAsync(gameFlag);

        Assert.Equal(IdentificationPath, (await SessionAsync(kira)).LinkHref(IdentificationRelation));
    }

    [Fact]
    public async Task HomeDoesNotOfferIdentifyingSubstancesWithoutTheSkill()
    {
        var kira = await Characters.SignedInAsync();

        Assert.DoesNotContain(IdentificationRelation, (await SessionAsync(kira)).Root.GetRawText(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task HomeOffersIdentifyingSubstancesWhenItIsOpenToEveryone(bool substancesOpen, bool toxinsOpen)
    {
        var kira = await Characters.SignedInAsync();
        await OpenToEveryoneAsync(substancesOpen, toxinsOpen);

        Assert.Equal(IdentificationPath, (await SessionAsync(kira)).LinkHref(IdentificationRelation));
    }

    [Theory]
    [InlineData(GameFlag.GivesChemicalIdentification, SubstanceRole.Medicine, "medicine")]
    [InlineData(GameFlag.GivesChemicalIdentification, SubstanceRole.Ingredient, "ingredient")]
    [InlineData(GameFlag.GivesToxinIdentification, SubstanceRole.Ingredient, "ingredient")]
    [InlineData(GameFlag.GivesToxinIdentification, SubstanceRole.Toxin, "toxin")]
    [InlineData(GameFlag.GivesToxinIdentification, SubstanceRole.Drug, "drug")]
    public async Task CardShowsItsSubstance(GameFlag gameFlag, SubstanceRole role, string roleName)
    {
        var kira = await IdentifierAsync(gameFlag);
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

    [Theory]
    [InlineData(GameFlag.GivesChemicalIdentification, SubstanceRole.Medicine)]
    [InlineData(GameFlag.GivesToxinIdentification, SubstanceRole.Toxin)]
    public async Task AdministratorDataIsNeverSent(GameFlag gameFlag, SubstanceRole role)
    {
        var kira = await IdentifierAsync(gameFlag);
        var card = await CardAsync(await SubstanceWithARecipeAsync(role));

        var identified = await IdentifiedAsync(kira, card.QrCode);

        Assert.Equal(
            ["description", "effect", "efficacy", "expiresOn", "isUsedUp", "name", "role", "typeName", "useMode"],
            identified.Root.GetProperty("properties").EnumerateObject().Select(property => property.Name).Order());
    }

    [Theory]
    [InlineData(GameFlag.GivesChemicalIdentification, SubstanceRole.Medicine)]
    [InlineData(GameFlag.GivesToxinIdentification, SubstanceRole.Toxin)]
    public async Task RecipeIsNotSentAsEntitiesEither(GameFlag gameFlag, SubstanceRole role)
    {
        var kira = await IdentifierAsync(gameFlag);
        var card = await CardAsync(await SubstanceWithARecipeAsync(role));

        using var response = await ResultAsync(kira, card.QrCode);

        Assert.DoesNotContain("Blue moss", await response.Content.ReadAsStringAsync(Token), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(GameFlag.GivesChemicalIdentification, SubstanceRole.Toxin)]
    [InlineData(GameFlag.GivesChemicalIdentification, SubstanceRole.Drug)]
    [InlineData(GameFlag.GivesToxinIdentification, SubstanceRole.Medicine)]
    public async Task SubstanceOfARoleTheCharacterCannotReadIsRefused(GameFlag gameFlag, SubstanceRole role)
    {
        var kira = await IdentifierAsync(gameFlag);
        var card = await CardAsync(await substances.SubstanceAsync("Nightshade", role));

        using var response = await ResultAsync(kira, card.QrCode);

        Assert.Equal(NotIdentifiable, await ErrorAsync(response));
    }

    [Trait("Category", "Typst")]
    [Fact]
    public async Task PrintedCodeOfARoleTheCharacterCannotReadIsRefused()
    {
        var kira = await IdentifierAsync();
        var card = await CardAsync(await substances.SubstanceAsync("Nightshade", SubstanceRole.Toxin));

        using var response = await ResultAsync(kira, await PrintedCodeAsync(card.QrCode));

        Assert.Equal(NotIdentifiable, await ErrorAsync(response));
    }

    [Fact]
    public async Task RefusalSaysNothingOfTheSubstance()
    {
        var kira = await IdentifierAsync();
        var card = await CardAsync(await substances.SubstanceAsync("Nightshade", SubstanceRole.Toxin));

        using var response = await ResultAsync(kira, card.QrCode);

        Assert.DoesNotContain("Nightshade", await response.Content.ReadAsStringAsync(Token), StringComparison.Ordinal);
    }

    [Fact]
    public async Task RunningIdentificationLooksTheSameForASubstanceTheCharacterCannotRead()
    {
        var kira = await IdentifierAsync();
        var readable = await CardAsync(await substances.SubstanceAsync("Antidote"));
        var unreadable = await CardAsync(await substances.SubstanceAsync("Nightshade", SubstanceRole.Toxin));

        var shown = await WithoutIdentityAsync(kira, readable);

        Assert.Equal(shown, await WithoutIdentityAsync(kira, unreadable));
    }

    [Fact]
    public async Task SubstanceTheCharacterCannotReadIsRefusedAtOnceWithoutAWait()
    {
        var kira = await IdentifierAsync();
        var card = await CardAsync(await substances.SubstanceAsync("Nightshade", SubstanceRole.Toxin));
        await SaveWaitAsync(0);

        using var response = await IdentifyAsync(kira, card.QrCode);

        Assert.Equal(NotIdentifiable, await ErrorAsync(response));
    }

    [Fact]
    public async Task SkillGainedDuringTheWaitLeavesTheResultUnchanged()
    {
        var kira = await IdentifierAsync();
        var card = await CardAsync(await substances.SubstanceAsync("Nightshade", SubstanceRole.Toxin));
        var identificationId = await StartedAsync(kira, card.QrCode);
        await OpenToEveryoneAsync(substances: false, toxins: true);
        PassTheWait();

        using var response = await AskAsync(kira, identificationId);

        Assert.Equal(NotIdentifiable, await ErrorAsync(response));
    }

    [Fact]
    public async Task ChangingTheSubstanceDuringTheWaitLeavesTheResultUnchanged()
    {
        var kira = await IdentifierAsync();
        var substance = await substances.SubstanceAsync("Antidote");
        var identificationId = await StartedAsync(kira, (await CardAsync(substance)).QrCode);
        await substances.Substances.UpdateSubstanceAsync(substance.SubstanceId, substance.Version,
            Definition("Cure-all", substance.SubstanceTypeId, substance.RarityId), Token);
        PassTheWait();

        Assert.Equal("Antidote", (await AskedCardAsync(kira, identificationId)).Property("name").GetString());
    }

    [Fact]
    public async Task IdentifyingAnItemStopsTheRunningIdentificationOfASubstance()
    {
        var kira = await IdentifierAsync();
        var running = await StartedAsync(kira, (await CardAsync()).QrCode);
        var medkit = await items.ItemAsync();
        var card = (await items.Prints.PrintAsync(Guid.NewGuid(), [medkit.ItemId], 1, Token)).Value!.Cards.Single();
        using var other = await Characters.SendAsync(kira, HttpMethod.Post,
            "/local/api/v1/device/item-identification/identifications",
            new { requestId = Guid.NewGuid(), code = card.QrCode });

        using var response = await AskAsync(kira, running);

        Assert.Equal((HttpStatusCode.Created, Stopped), (other.StatusCode, await ErrorAsync(response)));
    }

    [Theory]
    [InlineData("GET", "")]
    [InlineData("POST", "/identifications")]
    [InlineData("GET", "/identifications/5f0d7a11-93c4-4c6e-9b1e-0f2f6f2f7a64")]
    [InlineData("DELETE", "/identifications/5f0d7a11-93c4-4c6e-9b1e-0f2f6f2f7a64")]
    public async Task CharacterWithoutTheSkillIsRefused(string method, string path)
    {
        var kira = await Characters.SignedInAsync();
        var card = await CardAsync();

        using var response = await Characters.SendAsync(kira, new HttpMethod(method), IdentificationPath + path,
            method == "POST" ? new { requestId = Guid.NewGuid(), code = card.QrCode } : null);

        Assert.Equal(SkillRequired, await ErrorAsync(response));
    }

    [Fact]
    public async Task LosingAccessDuringTheWaitHidesTheResult()
    {
        var kira = await Characters.SignedInAsync();
        await OpenToEveryoneAsync(substances: true, toxins: false);
        var identificationId = await StartedAsync(kira, (await CardAsync()).QrCode);
        await gameFlags.SaveOpenToEveryoneAsync(1, OpenToEveryone.Default);
        PassTheWait();

        using var response = await AskAsync(kira, identificationId);

        Assert.Equal(SkillRequired, await ErrorAsync(response));
    }

    [Fact]
    public async Task EveryCharacterIdentifiesASubstanceWhenItIsOpenToEveryone()
    {
        var kira = await Characters.SignedInAsync();
        await OpenToEveryoneAsync(substances: true, toxins: false);

        var substance = await IdentifiedAsync(kira, (await CardAsync()).QrCode);

        Assert.Equal("Antidote", substance.Property("name").GetString());
    }

    [Fact]
    public async Task EveryCharacterIdentifiesAToxinWhenToxinsAreOpenToEveryone()
    {
        var kira = await Characters.SignedInAsync();
        await OpenToEveryoneAsync(substances: false, toxins: true);
        var card = await CardAsync(await substances.SubstanceAsync("Nightshade", SubstanceRole.Toxin));

        var toxin = await IdentifiedAsync(kira, card.QrCode);

        Assert.Equal("Nightshade", toxin.Property("name").GetString());
    }

    [Theory]
    [InlineData(true, false, SubstanceRole.Toxin)]
    [InlineData(false, true, SubstanceRole.Medicine)]
    public async Task OpeningOneIdentificationToEveryoneDoesNotOpenTheOther(
        bool substancesOpen, bool toxinsOpen, SubstanceRole role)
    {
        var kira = await Characters.SignedInAsync();
        await OpenToEveryoneAsync(substancesOpen, toxinsOpen);
        var card = await CardAsync(await substances.SubstanceAsync("Nightshade", role));

        using var response = await ResultAsync(kira, card.QrCode);

        Assert.Equal(NotIdentifiable, await ErrorAsync(response));
    }

    [Theory]
    [InlineData(SubstanceRole.Medicine)]
    [InlineData(SubstanceRole.Toxin)]
    public async Task OpenIdentificationAddsToTheCharactersOwn(SubstanceRole role)
    {
        var kira = await IdentifierAsync(GameFlag.GivesChemicalIdentification);
        await OpenToEveryoneAsync(substances: false, toxins: true);
        var card = await CardAsync(await substances.SubstanceAsync("Nightshade", role));

        var substance = await IdentifiedAsync(kira, card.QrCode);

        Assert.Equal("Nightshade", substance.Property("name").GetString());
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
    private protected override Task<SignedInCharacter> IdentifierAsync() =>
        IdentifierAsync(GameFlag.GivesChemicalIdentification);

    private async Task<SignedInCharacter> IdentifierAsync(GameFlag gameFlag)
    {
        var character = await Characters.SignedInAsync();
        await gameFlags.BuySkillAsync(character.Summary.CharacterId, gameFlag);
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

    private protected override WaitTimes WithWait(int seconds) =>
        WaitTimes.Default with { SubstanceIdentificationSeconds = seconds };

    /// <summary>The answer to a start, without the values that differ between any two starts.</summary>
    private async Task<string> WithoutIdentityAsync(SignedInCharacter character, IdentifiableCard card)
    {
        using var response = await IdentifyAsync(character, card.QrCode);
        var body = await ReadAsync(response);
        return $"{response.StatusCode} {body.Root.GetRawText()}"
            .Replace(body.Property("identificationId").GetString()!, "id", StringComparison.Ordinal)
            .Replace(body.Property("startedAtUtc").GetString()!, "start", StringComparison.Ordinal);
    }

    private protected override Task DeactivateAsync(IdentifiableCard card) =>
        substances.Copies.DeactivateCopyAsync(card.CopyId, Token);

    private Task OpenToEveryoneAsync(bool substances, bool toxins) =>
        gameFlags.SaveOpenToEveryoneAsync(0, OpenToEveryone.Default with
        {
            SubstanceIdentification = substances,
            ToxinIdentification = toxins
        });

    private async Task<SirenDocument> SessionAsync(SignedInCharacter character) =>
        await ReadAsync(await Characters.SendAsync(character, HttpMethod.Get, "/local/api/v1/device/character-session"));

    /// <summary>Prints the substance's only card.</summary>
    private async Task<IdentifiableCard> CardAsync(SubstanceSummary substance)
    {
        await substances.Prints.PrintAsync(Guid.NewGuid(), [substance.SubstanceId], 1, Token);
        var copy = Assert.Single((await substances.Copies.GetCopiesAsync(substance.SubstanceId, Token))!);
        return new IdentifiableCard(copy.CopyId, copy.QrCode);
    }

    private async Task<SubstanceSummary> SubstanceWithARecipeAsync(SubstanceRole role)
    {
        var moss = await substances.IngredientAsync("Blue moss");
        return await substances.SubstanceAsync("Antidote", role,
            new SubstanceIngredient(moss.SubstanceId, 2));
    }
}
