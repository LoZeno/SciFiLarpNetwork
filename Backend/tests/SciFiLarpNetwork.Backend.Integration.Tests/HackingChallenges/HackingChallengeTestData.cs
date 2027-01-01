using System.Net;
using Marten;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.GameSettings;
using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Application.Skills;
using SciFiLarpNetwork.Backend.Domain.CharacterSkills;
using SciFiLarpNetwork.Backend.Domain.Events.HackingChallengeEvents;
using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Domain.HackingChallenges;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Infrastructure.HackingChallenges;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Contacts;
using SciFiLarpNetwork.Backend.Tests.Integration.NetworkSignIn;
using SciFiLarpNetwork.Backend.Tests.Integration.TestDoubles;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;

namespace SciFiLarpNetwork.Backend.Tests.Integration.HackingChallenges;

/// <summary>Signed-in hackers and the challenges they play over the device API.</summary>
internal sealed class HackingChallengeTestData(AdministratorAuthenticationFactory factory)
{
    public const string ChallengesPath = "/local/api/v1/device/hacking-challenges";

    /// <summary>A key that is in no alphabet, so it is never a hit or a penalty.</summary>
    private const char OtherKey = '!';

    public ContactsTestData Characters { get; } = new(factory);

    public ChallengeTargets Targets => factory.HackingTargets;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>A signed-in character with hacking level 1.</summary>
    public Task<SignedInCharacter> HackerAsync(string name = "Kira") => SkilledAsync(name, GameFlag.AccessHacking);

    public async Task<SignedInCharacter> SkilledAsync(string name, params GameFlag[] gameFlags)
    {
        var character = await Characters.SignedInAsync(name, inbox: null);
        var talent = (await factory.Services.GetRequiredService<ITalentService>()
            .CreateTalentAsync(new TalentDefinition(name, null, [], [], []), Token)).Value!;
        var purchases = new List<SkillPurchase>();
        foreach (var gameFlag in gameFlags)
        {
            var skill = (await factory.Services.GetRequiredService<ISkillService>().CreateSkillAsync(
                new SkillDefinition($"{name} {purchases.Count}", null, 0, false, false, [talent.TalentId], [gameFlag], [], [], []),
                Token)).Value!;
            purchases.Add(new SkillPurchase(skill.SkillId, talent.TalentId, 1, null));
        }

        await new GameFlagTestData(factory).SaveSkillsAsync(character.Summary.CharacterId,
            new CharacterSkillsDefinition([talent.TalentId], purchases));
        return character;
    }

    public async Task SaveSettingsAsync(HackingSettings settings)
    {
        var service = factory.Services.GetRequiredService<IGameSettingsService<HackingSettings>>();
        var saved = await service.SaveAsync((await service.GetAsync(Token)).Version, settings, Token);
        Assert.Equal(GameSettingsOutcome.Succeeded, saved.Outcome);
    }

    public Task<HttpResponseMessage> StartAsync(SignedInCharacter hacker, Guid targetId, string? plugCode = null,
        Guid? requestId = null, string target = "inbox") =>
        Characters.SendAsync(hacker, HttpMethod.Post, ChallengesPath,
            new { requestId = requestId ?? Guid.NewGuid(), target, targetId, plugCode });

    public Task<HttpResponseMessage> CloseStartAsync(SignedInCharacter hacker, Guid requestId) =>
        Characters.SendAsync(hacker, HttpMethod.Post, $"{ChallengesPath}/closed-requests", new { requestId });

    public async Task<ChallengeSnapshot> StartedAsync(SignedInCharacter hacker, Guid targetId, string? plugCode = null,
        string target = "inbox")
    {
        using var response = await StartAsync(hacker, targetId, plugCode, target: target);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await SnapshotAsync(response);
    }

    public Task<HttpResponseMessage> SendKeysAsync(SignedInCharacter hacker, ChallengeSnapshot challenge, int firstKey,
        string keys, bool noneLeft = false) =>
        Characters.SendAsync(hacker, HttpMethod.Post, $"{ChallengesPath}/{challenge.Id:D}/keys", new { firstKey, keys, noneLeft });

    public async Task<ChallengeSnapshot> PlayedAsync(SignedInCharacter hacker, ChallengeSnapshot challenge, int firstKey,
        string keys, bool noneLeft = false)
    {
        using var response = await SendKeysAsync(hacker, challenge, firstKey, keys, noneLeft);
        return await SnapshotAsync(response);
    }

    /// <summary>Presses the right key until <paramref name="hits"/> more hits are made.</summary>
    /// <returns>The answer to the last key.</returns>
    public async Task<HttpResponseMessage> HitAsync(SignedInCharacter hacker, ChallengeSnapshot challenge, long hits)
    {
        HttpResponseMessage? answer = null;
        for (var hit = 0; hit < hits; hit++)
        {
            answer?.Dispose();
            factory.Clock.Advance(TimeSpan.FromSeconds(1));
            var progress = await ProgressAsync(hacker);
            answer = await SendKeysAsync(hacker, challenge, progress.NextKey, progress.Characters.Target.ToString());
        }

        return answer!;
    }

    /// <summary>Wins by one key sent over the API. The hits before it are appended as the event of one group of keys,
    /// linked and attributed as the product does.</summary>
    /// <returns>The answer to the winning key.</returns>
    public async Task<HttpResponseMessage> WinAsync(SignedInCharacter hacker, ChallengeSnapshot challenge)
    {
        if (challenge.RequiredHits > 1)
        {
            await AppendHitsAsync(hacker, challenge, (int)challenge.RequiredHits - 1);
        }

        return await HitAsync(hacker, challenge, hits: 1);
    }

    /// <summary>Wins with every key sent over the API, as a player does.</summary>
    public Task<HttpResponseMessage> WinKeyByKeyAsync(SignedInCharacter hacker, ChallengeSnapshot challenge) =>
        HitAsync(hacker, challenge, challenge.RequiredHits);

    public Task<HttpResponseMessage> GetAsync(SignedInCharacter hacker, ChallengeSnapshot challenge) =>
        Characters.SendAsync(hacker, HttpMethod.Get, $"{ChallengesPath}/{challenge.Id:D}");

    public Task<HttpResponseMessage> GiveUpAsync(SignedInCharacter hacker, ChallengeSnapshot challenge) =>
        Characters.SendAsync(hacker, HttpMethod.Post, $"{ChallengesPath}/{challenge.Id:D}/give-up");

    /// <summary>Starts on the target and gives up at once.</summary>
    public async Task FailAsync(SignedInCharacter hacker, Guid targetId)
    {
        using var response = await GiveUpAsync(hacker, await StartedAsync(hacker, targetId));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    /// <summary>What the server's sweep does once a minute, also right after it starts.</summary>
    public Task SweepAsync() => factory.Services.GetRequiredService<HackingChallengeSweep>().SweepAsync(Token);

    public async Task<object[]> EventsAsync(SignedInCharacter hacker) =>
        [.. (await factory.LoadStreamEventsAsync(HackingChallengeRules.StreamId(hacker.Summary.CharacterId))).Select(e => e.Data)];

    public async Task<HackingChallengeEnded[]> EndsAsync(SignedInCharacter hacker) =>
        [.. (await EventsAsync(hacker)).OfType<HackingChallengeEnded>()];

    public async Task<bool> IsOpenAsync(Guid targetId) => (await factory.LoadStreamEventsAsync(targetId)).Count > 0;

    /// <summary>Makes every try to open the target fail to save.</summary>
    public async Task BlockOpeningAsync(Guid targetId)
    {
        await using var session = factory.Services.GetRequiredService<IDocumentStore>().LightweightSession();
        ChallengeTargets.Open(session, targetId);
        await session.SaveChangesAsync(Token);
        Targets.MakeUnsavable(targetId);
    }

    /// <summary>Ends the character's challenge without reading the clock, as the sweep does when its time is over.</summary>
    public async Task EndOutOfTimeAsync(SignedInCharacter hacker)
    {
        var started = (await EventsAsync(hacker)).OfType<HackingChallengeStarted>().Last();
        await using var session = factory.Services.GetRequiredService<IDocumentStore>().LightweightSession();
        session.Events.Append(HackingChallengeRules.StreamId(started.CharacterId),
            new HackingChallengeEnded(started.ChallengeId, started.CharacterId, started.Target, started.TargetId,
                ChallengeFacts.Of(started), ChallengeOutcome.Failed, ChallengeFailure.OutOfTime, CooldownUntilUtc: null,
                started.Terms.DeadlineUtc));
        await session.SaveChangesAsync(Token);
    }

    /// <summary>Keys that change nothing in the challenge.</summary>
    public static string Keys(int count) => new(OtherKey, count);

    public static async Task<ChallengeSnapshot> SnapshotAsync(HttpResponseMessage response)
    {
        var document = await ReadAsync(response);
        return new ChallengeSnapshot(
            document.Property("challengeId").GetGuid(),
            document.Property("requiredHits").GetInt64(),
            document.Property("hits").GetInt64(),
            document.Property("nextKey").GetInt32(),
            document.Property("secondsLeft").GetInt32(),
            document.Property("outcome").GetString()!);
    }

    private async Task AppendHitsAsync(SignedInCharacter hacker, ChallengeSnapshot challenge, int hits)
    {
        factory.Clock.Advance(TimeSpan.FromSeconds(hits));
        var characterId = hacker.Summary.CharacterId;
        var now = factory.Clock.GetUtcNow();
        var terms = (await EventsAsync(hacker)).OfType<HackingChallengeStarted>().Last().Terms;
        var before = await ProgressAsync(hacker);
        var after = new ChallengeProgress(before.NextKey + hits, before.Hits + hits,
            ChallengeCharacters.Draw(terms.PenaltyCharacterCount), KeystrokeAllowance.Spend(before, terms, now, hits));
        await using var session = factory.Services.GetRequiredService<IDocumentStore>().LightweightSession();
        session.LastModifiedBy = characterId.ToString("D");
        session.CorrelationId = challenge.Id.ToString("D");
        session.Events.Append(HackingChallengeRules.StreamId(characterId),
            new HackingChallengeKeysPlayed(challenge.Id, characterId, before.NextKey, after.NextKey - 1, after, now));
        await session.SaveChangesAsync(Token);
    }

    private async Task<ChallengeProgress> ProgressAsync(SignedInCharacter hacker) =>
        (await EventsAsync(hacker)).Last(e => e is not HackingChallengeEnded) switch
        {
            HackingChallengeKeysPlayed played => played.Progress,
            HackingChallengeStarted started => ChallengeProgress.Start(started.Characters, started.OccurredAtUtc),
            var other => throw new InvalidOperationException(other.GetType().Name)
        };
}

internal sealed record ChallengeSnapshot(
    Guid Id, long RequiredHits, long Hits, int NextKey, int SecondsLeft, string Outcome);
