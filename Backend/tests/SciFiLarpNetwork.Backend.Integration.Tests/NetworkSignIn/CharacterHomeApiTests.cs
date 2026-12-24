using System.Net;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Api.CharacterFeatures;
using SciFiLarpNetwork.Backend.Api.NetworkSignIn;
using SciFiLarpNetwork.Backend.Application.CharacterCategories;
using SciFiLarpNetwork.Backend.Application.GameSettings;
using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Application.Skills;
using SciFiLarpNetwork.Backend.Domain.CharacterCategories;
using SciFiLarpNetwork.Backend.Domain.CharacterSkills;
using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using SciFiLarpNetwork.Common.Localization;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;

namespace SciFiLarpNetwork.Backend.Tests.Integration.NetworkSignIn;

/// <summary>What the character session tells the character home, and the skill check of character actions (WEBFORM-38).</summary>
[Collection("NetworkSignIn database")]
public sealed class CharacterHomeApiTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private const string SessionPath = "/local/api/v1/device/character-session";
    private const string SessionCookiePrefix = "character-session=";

    private readonly NetworkSignInTestData data = new(factory);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private ICharacterSkillService CharacterSkills => factory.Services.GetRequiredService<ICharacterSkillService>();

    private ISkillService Skills => factory.Services.GetRequiredService<ISkillService>();

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task SessionLinksOnlyTheFeaturesThatNeedNoSkill()
    {
        var setup = await SignedInAsync();

        Assert.Equal([SampleCharacterFeatures.OpenToEveryone.Relation], await FeatureRelationsAsync(setup));
    }

    [Fact]
    public async Task SessionLinksAFeatureWhoseSkillTheCharacterBought()
    {
        var setup = await SignedInAsync();
        await BuySkillAsync(setup, SampleCharacterFeatures.RequiredFlag);

        Assert.Equal(
            [SampleCharacterFeatures.OpenToEveryone.Relation, SampleCharacterFeatures.NeedsASkill.Relation],
            await FeatureRelationsAsync(setup));
    }

    [Fact]
    public async Task SessionDoesNotLinkAFeatureForAnotherSkill()
    {
        var setup = await SignedInAsync();
        await BuySkillAsync(setup, GameFlag.ImprovesItemCreation);

        Assert.Equal([SampleCharacterFeatures.OpenToEveryone.Relation], await FeatureRelationsAsync(setup));
    }

    [Fact]
    public async Task SessionLinksAFeatureOpenToEveryoneWithoutItsSkill()
    {
        var setup = await SignedInAsync();
        await OpenToEveryoneAsync(0, isOpen: true);

        Assert.Contains(SampleCharacterFeatures.NeedsASkill.Relation, await FeatureRelationsAsync(setup));
    }

    [Fact]
    public async Task SessionStopsLinkingAFeatureWhenItIsNoLongerOpenToEveryone()
    {
        var setup = await SignedInAsync();
        await OpenToEveryoneAsync(0, isOpen: true);
        await OpenToEveryoneAsync(1, isOpen: false);

        Assert.DoesNotContain(SampleCharacterFeatures.NeedsASkill.Relation, await FeatureRelationsAsync(setup));
    }

    [Fact]
    public async Task ActionOpenToEveryoneRunsWithoutItsSkill()
    {
        var setup = await SignedInAsync();
        await OpenToEveryoneAsync(0, isOpen: true);

        using var response = await ActWithASkillAsync(setup, setup.Cookies);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task ActionIsRefusedAgainWhenItIsNoLongerOpenToEveryone()
    {
        var setup = await SignedInAsync();
        await OpenToEveryoneAsync(0, isOpen: true);
        await OpenToEveryoneAsync(1, isOpen: false);

        using var response = await ActWithASkillAsync(setup, setup.Cookies);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Forbidden, "errors.characterSkillRequired"), await ErrorAsync(response));
    }

    [Fact]
    public async Task ActionOpenToEveryoneStillNeedsASignedInCharacter()
    {
        var setup = await SignedInAsync();
        await OpenToEveryoneAsync(0, isOpen: true);

        using var response = await ActWithASkillAsync(setup, setup.DeviceCookie);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Unauthorized, "errors.characterSessionEnded"), await ErrorAsync(response));
    }

    [Fact]
    public async Task ImprovementCountsWhenItsFeatureIsOpenToEveryone()
    {
        var setup = await SignedInAsync();
        await BuySkillAsync(setup, GameFlag.ImprovesItemCreation);
        await OpenToEveryoneAsync(0, isOpen: true);

        Assert.Contains(GameFlag.ImprovesItemCreation, await GameFlagsAsync(setup.Character.CharacterId));
    }

    [Fact]
    public async Task ImprovementDoesNotCountWithoutItsAccessFlag()
    {
        var setup = await SignedInAsync();
        await BuySkillAsync(setup, GameFlag.ImprovesItemCreation);

        Assert.Empty(await GameFlagsAsync(setup.Character.CharacterId));
    }

    [Fact]
    public async Task UnknownCharacterGetsNoWaivedFlag()
    {
        await OpenToEveryoneAsync(0, isOpen: true);

        Assert.Empty(await GameFlagsAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task SessionLinksAFeatureWhoseSkillTheSpeciesGives()
    {
        var setup = await SignedInAsync();
        var skill = await CreateSkillAsync(SampleCharacterFeatures.RequiredFlag);
        await factory.Services.GetRequiredService<ICharacterCategoryService>().CreateEntryAsync(
            CharacterCategoryList.Species,
            new CharacterCategoryDefinition("Synthetic", null, null, [new BaselineSkill(skill.SkillId, 1)]), Token);
        await data.ChangeAsync(setup.Character, definition => definition with { Species = "Synthetic" });

        Assert.Contains(SampleCharacterFeatures.NeedsASkill.Relation, await FeatureRelationsAsync(setup));
    }

    [Fact]
    public async Task SessionLinksAFeatureWhoseSkillWasArchivedLater()
    {
        var setup = await SignedInAsync();
        var skill = await BuySkillAsync(setup, SampleCharacterFeatures.RequiredFlag);
        await Skills.ArchiveSkillAsync(skill.SkillId, Token);

        Assert.Contains(SampleCharacterFeatures.NeedsASkill.Relation, await FeatureRelationsAsync(setup));
    }

    [Fact]
    public async Task SessionStopsLinkingAFeatureWhenTheCharacterLosesTheSkill()
    {
        var setup = await SignedInAsync();
        await BuySkillAsync(setup, SampleCharacterFeatures.RequiredFlag);
        await SaveSkillsAsync(setup, new CharacterSkillsDefinition([], []));

        Assert.Equal([SampleCharacterFeatures.OpenToEveryone.Relation], await FeatureRelationsAsync(setup));
    }

    [Theory]
    [InlineData("en", "Sign in")]
    [InlineData("it", "Accedi")]
    public async Task FeatureLinkHasItsAddressAndItsNameInTheRequestLanguage(string language, string title)
    {
        var setup = await SignedInAsync();
        setup.Client.DefaultRequestHeaders.AcceptLanguage.ParseAdd(language);

        var link = (await ReadSessionAsync(setup)).Root.GetProperty("links").EnumerateArray()
            .Single(item => item.GetProperty("rel")[0].GetString() == SampleCharacterFeatures.OpenToEveryone.Relation);

        Assert.Equal(
            ($"/local{SampleCharacterFeatures.OpenToEveryone.Path}", title),
            (link.GetProperty("href").GetString(), link.GetProperty("title").GetString()));
    }

    [Fact]
    public async Task SessionShowsTheAddressOfTheOpenInbox()
    {
        var setup = await SignedInAsync();
        await ChangeInboxAsync(setup, isOpen: true);

        Assert.Equal("#kira@public", await InboxAddressAsync(setup));
    }

    [Fact]
    public async Task SessionShowsNoAddressForAClosedInbox()
    {
        var setup = await SignedInAsync();
        await ChangeInboxAsync(setup, isOpen: true);
        await ChangeInboxAsync(setup, isOpen: false);

        Assert.Null(await InboxAddressAsync(setup));
    }

    [Fact]
    public async Task SessionShowsNoAddressForAnInboxInAnotherNetwork()
    {
        var setup = await SignedInAsync();
        var group = await data.NetworkAsync("group");
        await data.ChangeAsync(setup.Character, definition => definition with
        {
            NetworkIds = [group],
            Inboxes = [new InboxInput(group, true, "kira")]
        });

        Assert.Null(await InboxAddressAsync(setup));
    }

    [Fact]
    public async Task ActionThatNeedsASkillIsRefusedWithoutIt()
    {
        var setup = await SignedInAsync();

        using var response = await ActWithASkillAsync(setup, setup.Cookies);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Forbidden, "errors.characterSkillRequired"), await ErrorAsync(response));
    }

    [Fact]
    public async Task ActionThatNeedsASkillRunsWithIt()
    {
        var setup = await SignedInAsync();
        await BuySkillAsync(setup, SampleCharacterFeatures.RequiredFlag);

        using var response = await ActWithASkillAsync(setup, setup.Cookies);

        Assert.Equal("Kira", (await ReadAsync(response)).Property("name").GetString());
    }

    [Fact]
    public async Task ActionThatNeedsASkillChecksTheSessionFirst()
    {
        var setup = await SignedInAsync();

        using var response = await ActWithASkillAsync(setup, setup.DeviceCookie);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Unauthorized, "errors.characterSessionEnded"), await ErrorAsync(response));
    }

    [Fact]
    public void EveryFeatureEndpointChecksTheSessionAndTheFeaturesSkill()
    {
        var endpoints = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .ToArray();

        Assert.Empty(factory.Services.GetServices<CharacterFeature>()
            .SelectMany(feature => GuardProblems(feature, endpoints)));
    }

    [Fact]
    public void EveryFeatureHasItsName()
    {
        var catalog = new LocalizationCatalog();

        Assert.Empty(factory.Services.GetServices<CharacterFeature>()
            .Where(feature => !catalog.TryGetText(feature.TitleKey, "en", out _))
            .Select(feature => feature.TitleKey));
    }

    private static IEnumerable<string> GuardProblems(CharacterFeature feature, RouteEndpoint[] endpoints)
    {
        var guarded = endpoints.Where(endpoint => IsUnder(endpoint, feature.Path)).ToArray();
        if (guarded.Length == 0)
        {
            yield return $"{feature.Relation}: no endpoint at {feature.Path}";
        }

        foreach (var endpoint in guarded)
        {
            if (endpoint.Metadata.GetMetadata<RequireCharacterSessionAttribute>() is null)
            {
                yield return $"{endpoint.DisplayName}: no character session check";
            }

            if (feature.RequiredFlag is { } flag
                && !endpoint.Metadata.GetOrderedMetadata<RequireGameFlagAttribute>().Any(guard => guard.GameFlag == flag))
            {
                yield return $"{endpoint.DisplayName}: no check for {flag}";
            }
        }
    }

    private static bool IsUnder(RouteEndpoint endpoint, string path)
    {
        var route = $"/{endpoint.RoutePattern.RawText?.TrimStart('/')}";
        return route == path || route.StartsWith($"{path}/", StringComparison.Ordinal);
    }

    private async Task<Setup> SignedInAsync()
    {
        var client = CreateClient(factory);
        var administratorToken = await AdministratorTokenAsync(factory, client);
        var network = await data.DefaultNetworkAsync();
        var deviceCookie = $"device={await RegisterAsync(client, administratorToken, "Lab terminal", network)}";
        var signedUp = await data.SignedUpAsync();
        using var response = await SendAsync(client, HttpMethod.Post, $"{DevicePath}/networks/{network:D}/sign-in", null,
            payload: new { accessCode = signedUp.Code }, header: ("Cookie", deviceCookie));
        var sessionCookie = response.Headers.GetValues("Set-Cookie")
            .Single(value => value.StartsWith(SessionCookiePrefix, StringComparison.Ordinal))
            .Split(';')[0];
        return new Setup(client, network, signedUp.Character, deviceCookie, $"{deviceCookie}; {sessionCookie}");
    }

    private static async Task<SirenDocument> ReadSessionAsync(Setup setup)
    {
        using var response = await SendAsync(setup.Client, HttpMethod.Get, SessionPath, null, header: ("Cookie", setup.Cookies));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ReadAsync(response);
    }

    private static async Task<string[]> FeatureRelationsAsync(Setup setup)
    {
        string[] samples = [SampleCharacterFeatures.OpenToEveryone.Relation, SampleCharacterFeatures.NeedsASkill.Relation];
        return [.. (await ReadSessionAsync(setup)).Root.GetProperty("links").EnumerateArray()
            .Select(link => link.GetProperty("rel")[0].GetString()!)
            .Where(samples.Contains)];
    }

    private static async Task<string?> InboxAddressAsync(Setup setup) =>
        (await ReadSessionAsync(setup)).Root.GetProperty("properties").TryGetProperty("inboxAddress", out var address)
            ? address.GetString()
            : null;

    private static Task<HttpResponseMessage> ActWithASkillAsync(Setup setup, string cookies) =>
        SendAsync(setup.Client, HttpMethod.Post, $"/local{SampleCharacterFeatures.NeedsASkill.Path}", null,
            header: ("Cookie", cookies));

    private Task<CharacterSummary> ChangeInboxAsync(Setup setup, bool isOpen) =>
        data.ChangeAsync(setup.Character, definition => definition with
        {
            Inboxes = [new InboxInput(setup.Network, isOpen, "kira")]
        });

    /// <summary>Switches the sample feature's flag, as a game master does between two player requests.</summary>
    private async Task OpenToEveryoneAsync(long version, bool isOpen)
    {
        var result = await factory.Services.GetRequiredService<IGameSettingsService<OpenToEveryone>>()
            .SaveAsync(version, OpenToEveryone.Default with { TechnicalWorkbench = isOpen }, Token);
        if (result.Outcome != GameSettingsOutcome.Succeeded)
        {
            throw new InvalidOperationException(result.Outcome.ToString());
        }
    }

    private Task<IReadOnlySet<GameFlag>> GameFlagsAsync(Guid characterId) =>
        factory.Services.GetRequiredService<ICharacterGameFlagService>().GetGameFlagsAsync(characterId, Token);

    private async Task<SkillSummary> CreateSkillAsync(GameFlag gameFlag, params Guid[] talentIds) =>
        (await Skills.CreateSkillAsync(
            new SkillDefinition("Slicing", null, 0, false, false, talentIds, [gameFlag], [], [], []), Token)).Value!;

    private async Task<SkillSummary> BuySkillAsync(Setup setup, GameFlag gameFlag)
    {
        var talent = (await factory.Services.GetRequiredService<ITalentService>()
            .CreateTalentAsync(new TalentDefinition("Technology", null, [], [], []), Token)).Value!;
        var skill = await CreateSkillAsync(gameFlag, talent.TalentId);
        await SaveSkillsAsync(setup, new CharacterSkillsDefinition(
            [talent.TalentId], [new SkillPurchase(skill.SkillId, talent.TalentId, 1, null)]));
        return skill;
    }

    private async Task SaveSkillsAsync(Setup setup, CharacterSkillsDefinition definition)
    {
        var characterId = setup.Character.CharacterId;
        var current = (await CharacterSkills.GetCharacterSkillsAsync(characterId, Token))!;
        var result = await CharacterSkills.SaveCharacterSkillsAsync(characterId, current.Version, definition, Token);
        if (result.Outcome != RosterOutcome.Succeeded)
        {
            throw new InvalidOperationException(result.Outcome.ToString());
        }
    }

    private sealed record Setup(
        HttpClient Client,
        Guid Network,
        CharacterSummary Character,
        string DeviceCookie,
        string Cookies);
}
