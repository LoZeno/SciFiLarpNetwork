using System.Net;
using System.Text.Json;
using Marten;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.Networks;
using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Application.Skills;
using SciFiLarpNetwork.Backend.Domain.Breaches;
using SciFiLarpNetwork.Backend.Domain.CharacterSkills;
using SciFiLarpNetwork.Backend.Domain.Events.BreachEvents;
using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Infrastructure.BreachAlerts.BreachAlertDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Breaches.BreachDocuments;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Breaches;
using SciFiLarpNetwork.Backend.Tests.Integration.Contacts;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using SciFiLarpNetwork.Backend.Tests.Integration.HackingChallenges;
using SciFiLarpNetwork.Backend.Tests.Integration.NetworkSignIn;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;

namespace SciFiLarpNetwork.Backend.Tests.Integration.BreachAlerts;

/// <summary>Kira in a breach of a network without protection, and the characters who may notice.</summary>
/// <param name="breaches">The breaches of the data that made the hacker, when <see cref="Follow"/> takes one over.</param>
internal sealed class BreachAlertTestData(AdministratorAuthenticationFactory factory, BreachTestData? breaches = null)
{
    public const string AlertsPath = $"{DevicePath}/breach-alerts";

    /// <summary>Less than the silence that ends a hacking session.</summary>
    private static readonly TimeSpan LongestStep = TimeSpan.FromSeconds(100);

    /// <summary>The Storage of a character of the network, for the hacker to open.</summary>
    public BreachFileTestData Files { get; } = new(factory);

    public BreachTestData Breaches => breaches ?? Files.Nodes.Breaches;

    public HackingChallengeTestData Challenges => Breaches.Challenges;

    public NetworkSignInTestData SignIn => Files.Nodes.SignIn;

    public NetworkSummary Network { get; private set; } = null!;

    /// <summary>Kira, with the cookies of the latest hacking session.</summary>
    public SignedInCharacter Hacker { get; private set; } = null!;

    private IDocumentStore Store => factory.Services.GetRequiredService<IDocumentStore>();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async Task StartAsync()
    {
        await Files.StartAsync();
        Follow(Files.Network, Files.Hacker);
    }

    /// <summary>Goes on with a breach that other test data started.</summary>
    public void Follow(NetworkSummary network, SignedInCharacter hacker)
    {
        Network = network;
        Hacker = hacker;
    }

    /// <summary>Saves the settings and starts a breach that keeps them.</summary>
    public async Task StartAsync(HackingSettings settings)
    {
        await Challenges.SaveSettingsAsync(settings);
        await StartAsync();
    }

    /// <summary>A character registered for the hacker's event, with a printed card, who has the breached network.</summary>
    /// <param name="dayIndexes">The registered days of the event, or none for all.</param>
    public async Task<SignedInCharacter> CharacterAsync(string name, GameFlag[] gameFlags, params int[] dayIndexes)
    {
        var summary = await SignIn.Cards.RegisteredAsync(Hacker.Event!, name, dayIndexes);
        await GiveSkillsAsync(summary, gameFlags);
        var changed = await SignIn.ChangeAsync(summary, definition => definition with { NetworkIds = [Network.NetworkId] });
        return new SignedInCharacter(changed, "", Hacker.Event, await SignIn.Cards.PrintCodeAsync(Hacker.Event!, changed));
    }

    /// <summary>A defender who is not signed in.</summary>
    public Task<SignedInCharacter> DefenderAsync(string name = "Dana", int level = 1, params int[] dayIndexes) =>
        CharacterAsync(name,
            [GameFlag.AccessCybersecurity, .. Enumerable.Repeat(GameFlag.ImprovesCybersecurity, level - 1)], dayIndexes);

    /// <summary>A defender signed in to the breached network.</summary>
    public async Task<SignedInCharacter> SignedInDefenderAsync(string name = "Dana", int level = 1) =>
        await SignedInAsync(await DefenderAsync(name, level));

    public Task<SignedInCharacter> SignedInAsync(SignedInCharacter character) =>
        Breaches.Characters.SignedInOnAsync(character, Network.NetworkId);

    /// <summary>Gives the character one skill for each flag.</summary>
    public async Task GiveSkillsAsync(CharacterSummary character, params GameFlag[] gameFlags)
    {
        var talent = (await factory.Services.GetRequiredService<ITalentService>()
            .CreateTalentAsync(new TalentDefinition($"Talent of {character.Name}", null, [], [], []), Token)).Value!;
        var purchases = new List<SkillPurchase>();
        foreach (var gameFlag in gameFlags)
        {
            var skill = (await factory.Services.GetRequiredService<ISkillService>().CreateSkillAsync(
                new SkillDefinition($"Skill {purchases.Count} of {character.Name}", null, 0, false, false, [talent.TalentId], [gameFlag],
                    [], [], []), Token)).Value!;
            purchases.Add(new SkillPurchase(skill.SkillId, talent.TalentId, 1, null));
        }

        await new GameFlagTestData(factory).SaveSkillsAsync(character.CharacterId,
            new CharacterSkillsDefinition([talent.TalentId], purchases));
    }

    /// <summary>The hacker stays inside for a while, with the page asking for something now and then.</summary>
    public async Task SpendAsync(TimeSpan time, SignedInCharacter? hacker = null)
    {
        for (var left = time; left > TimeSpan.Zero; left -= LongestStep)
        {
            factory.Clock.Advance(left < LongestStep ? left : LongestStep);
            Assert.Equal(HttpStatusCode.OK, await ContactAsync(hacker));
        }
    }

    public Task SpendAsync(int minutes, int seconds = 0) => SpendAsync(new TimeSpan(0, minutes, seconds));

    /// <summary>The page of the hacker asks for something.</summary>
    public Task<HttpStatusCode> ContactAsync(SignedInCharacter? hacker = null) =>
        Breaches.StatusAsync(hacker ?? Hacker, BreachTestData.BreachPath);

    public Task LeaveAsync() => Breaches.LeaveAsync(Hacker);

    /// <summary>The hacker breaches the network again, from the same device.</summary>
    public async Task ComeBackAsync() => Hacker = await Breaches.IdentifiedAsync(Hacker, Network);

    /// <summary>The hacker breaches the network again through another host, as after a restart of the server.</summary>
    public async Task ComeBackAsync(HttpClient host)
    {
        using var response = await SendAsync(host, HttpMethod.Post,
            $"{DevicePath}/networks/{Network.NetworkId:D}/hacking-access", null,
            payload: new { accessCode = Hacker.CardCode }, header: ("Cookie", Hacker.Cookies));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Hacker = Hacker with
        {
            Cookies = $"{Hacker.Cookies.Split(';')[0]}; hacking-session={BreachTestData.CookieOf(response, "hacking-session")}"
        };
    }

    /// <summary>Everybody who may notice does, at the next interval.</summary>
    public async Task RaiseAlertsAsync()
    {
        factory.AlertDice.Number = 0;
        await SpendAsync(minutes: 3);
        factory.AlertDice.Reset();
    }

    /// <returns>Every stored alert, oldest first.</returns>
    public async Task<IReadOnlyList<BreachAlertDocument>> StoredAsync()
    {
        await using var query = Store.QuerySession();
        return await query.Query<BreachAlertDocument>().OrderBy(alert => alert.RaisedAtUtc).ToListAsync(Token);
    }

    /// <returns>How long each hacker was inside each network on each game day.</returns>
    public async Task<TimeSpan[]> InsideAsync()
    {
        await using var query = Store.QuerySession();
        return [.. (await query.Query<HackerDayTimeDocument>().ToListAsync(Token)).Select(day => day.Inside)];
    }

    /// <returns>The latest alert of the defender.</returns>
    public async Task<BreachAlertDocument> AlertOfAsync(SignedInCharacter defender) =>
        (await StoredAsync()).Last(alert => alert.DefenderId == defender.Summary.CharacterId);

    /// <summary>Everybody who may notice does.</summary>
    /// <returns>The alert of the defender.</returns>
    public async Task<BreachAlertDocument> RaisedForAsync(SignedInCharacter defender)
    {
        await RaiseAlertsAsync();
        return await AlertOfAsync(defender);
    }

    /// <summary>Ends the hacker's breach and starts one through a bridge, as SPEC-50 will.</summary>
    public async Task GoRemoteAsync()
    {
        await using var session = Store.LightweightSession();
        var streamId = BreachRules.StreamId(Hacker.Summary.CharacterId, Network.NetworkId);
        var started = (await session.Events.FetchStreamAsync(streamId, token: Token))
            .Select(stored => stored.Data).OfType<BreachStarted>().Last();
        var now = factory.Clock.GetUtcNow();
        session.Events.Append(streamId,
            new BreachEnded(started.BreachId, started.CharacterId, started.NetworkId, started.NetworkName, started.DeviceId,
                HackingSessionEndReason.BreachedAgain, started.OccurredAtUtc, now),
            started with
            {
                BreachId = Guid.NewGuid(),
                OccurredAtUtc = now,
                Watch = started.Watch! with { IsRemote = true }
            });
        await session.SaveChangesAsync(Token);
    }

    public async Task<BreachDocument> BreachAsync()
    {
        await using var query = Store.QuerySession();
        return (await query.LoadAsync<BreachDocument>(
            BreachRules.StreamId(Hacker.Summary.CharacterId, Network.NetworkId), Token))!;
    }

    public Task<HttpResponseMessage> StartTrackingAsync(SignedInCharacter defender, Guid targetId, string? plugCode = null) =>
        Challenges.StartAsync(defender, targetId, plugCode, target: "trackedHacker");

    public Task<ChallengeSnapshot> TrackingAsync(SignedInCharacter defender, Guid targetId) =>
        Challenges.StartedAsync(defender, targetId, target: "trackedHacker");

    public async Task<ErrorSnapshot> TrackingRefusalAsync(SignedInCharacter defender, Guid targetId, string? plugCode = null)
    {
        using var response = await StartTrackingAsync(defender, targetId, plugCode);
        return await ErrorAsync(response);
    }

    /// <summary>Wins a tracking challenge.</summary>
    public async Task TrackAsync(SignedInCharacter defender, Guid targetId)
    {
        using var response = await Challenges.WinAsync(defender, await TrackingAsync(defender, targetId));
        Assert.Equal("succeeded", (await HackingChallengeTestData.SnapshotAsync(response)).Outcome);
    }

    public async Task FailTrackingAsync(SignedInCharacter defender, Guid targetId)
    {
        using var response = await Challenges.GiveUpAsync(defender, await TrackingAsync(defender, targetId));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    public async Task<SirenDocument> ListAsync(SignedInCharacter defender)
    {
        using var response = await Breaches.SendAsync(defender, HttpMethod.Get, AlertsPath);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ReadAsync(response);
    }

    /// <returns>The defender's alerts as the API shows them, newest first.</returns>
    public async Task<JsonElement[]> AlertsAsync(SignedInCharacter defender) =>
        [.. (await ListAsync(defender)).Entities().Select(entity => entity.GetProperty("properties"))];

    /// <returns>What the defender has found through all their alerts, newest first in each.</returns>
    public async Task<JsonElement[]> FindingsAsync(SignedInCharacter defender) =>
        [.. (await AlertsAsync(defender)).SelectMany(alert => alert.GetProperty("findings").EnumerateArray())];

    /// <returns>The name of each found thing.</returns>
    public async Task<string[]> FoundAsync(SignedInCharacter defender) =>
        [.. (await FindingsAsync(defender)).Select(finding => finding.GetProperty("name").GetString()!)];

    public Task<HttpResponseMessage> MarkSeenAsync(SignedInCharacter defender, params Guid[] alertIds) =>
        Breaches.SendAsync(defender, HttpMethod.Post, $"{AlertsPath}/seen", new { alertIds });
}
