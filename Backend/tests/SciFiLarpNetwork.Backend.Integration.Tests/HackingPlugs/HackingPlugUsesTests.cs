using JasperFx;
using Marten;
using SciFiLarpNetwork.Backend.Application.HackingPlugs;
using SciFiLarpNetwork.Backend.Domain.Events.HackingPlugEvents;
using SciFiLarpNetwork.Backend.Domain.Hacking;
using SciFiLarpNetwork.Backend.Domain.HackingPlugs;
using SciFiLarpNetwork.Backend.Infrastructure.HackingPlugs;
using SciFiLarpNetwork.Backend.Infrastructure.HackingPlugs.HackingPlugDocuments;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.LarpEvents;
using static SciFiLarpNetwork.Backend.Tests.Integration.HackingPlugs.HackingPlugTestData;

namespace SciFiLarpNetwork.Backend.Tests.Integration.HackingPlugs;

[Collection("HackingPlugs database")]
public sealed class HackingPlugUsesTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private static readonly PlugDefinition SingleUse = Spike with { UsageMode = PlugUsageMode.SingleUse, RemainingUses = 1 };
    private static readonly PlugDefinition Permanent = Spike with { UsageMode = PlugUsageMode.Permanent, RemainingUses = null };

    private readonly HackingPlugTestData _data = new(factory);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public static TheoryData<PlugChallenge, PlugUseRefusal> RefusedChallenges => new()
    {
        { Challenge(hackingLevel: null), PlugUseRefusal.HackingNotAllowed },
        { Challenge(target: HackingTarget.Network), PlugUseRefusal.TargetTakesNoPlug },
        { Challenge(difficulty: 6), PlugUseRefusal.PlugTooWeak }
    };

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task GuaranteePlugIsApplied()
    {
        var created = await _data.CreateAsync();

        Assert.Equal(
            new PlugApplication(new AppliedPlug(created.Plug.PlugId, "Spike", PlugPower.Guarantee(5), 2), null),
            await _data.UseAsync(created.Code));
    }

    [Fact]
    public async Task BoostPlugRaisesTheLevel()
    {
        var created = await _data.CreateAsync(Spike with { Power = PlugPower.Boost(1.5m, 5) });

        Assert.Equal(3.5m, (await _data.UseAsync(created.Code)).Plug!.EffectiveLevel);
    }

    [Fact]
    public async Task CodeIsFoundInLowerCaseWithoutDashes()
    {
        var created = await _data.CreateAsync();

        Assert.Null((await _data.UseAsync(created.Code!.Replace("-", " ").ToLowerInvariant())).Refusal);
    }

    [Fact]
    public async Task UseSpendsOneUse()
    {
        var created = await _data.CreateAsync();

        await _data.UseAsync(created.Code);

        Assert.Equal(2, await _data.RemainingUsesAsync(created.Plug.PlugId));
    }

    [Fact]
    public async Task PermanentPlugIsNeverSpent()
    {
        var created = await _data.CreateAsync(Permanent);
        await _data.UseAsync(created.Code);

        Assert.Null((await _data.UseAsync(created.Code)).Refusal);
    }

    [Fact]
    public async Task SingleUsePlugWorksOnce()
    {
        var created = await _data.CreateAsync(SingleUse);
        await _data.UseAsync(created.Code);

        Assert.Equal(PlugUseRefusal.PlugExhausted, (await _data.UseAsync(created.Code)).Refusal);
    }

    [Theory]
    [MemberData(nameof(RefusedChallenges))]
    public async Task RefusedChallengeSpendsNothing(PlugChallenge challenge, PlugUseRefusal refusal)
    {
        var created = await _data.CreateAsync();

        var application = await _data.UseAsync(created.Code, challenge);

        Assert.Equal((new PlugApplication(null, refusal), 3), (application, await _data.RemainingUsesAsync(created.Plug.PlugId)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("nonsense")]
    [InlineData("ABCD-EFGH-JKLM-NPQR")]
    public async Task UnknownCodeIsRefused(string? code) =>
        Assert.Equal(PlugUseRefusal.UnknownPlug, (await _data.UseAsync(code)).Refusal);

    [Fact]
    public async Task ArchivedPlugIsRefused()
    {
        var created = await _data.CreateAsync();
        await _data.Plugs.ArchivePlugAsync(created.Plug.PlugId, Token);

        Assert.Equal(PlugUseRefusal.PlugArchived, (await _data.UseAsync(created.Code)).Refusal);
    }

    [Fact]
    public async Task ChallengeThatIsNotSavedSpendsNothing()
    {
        var created = await _data.CreateAsync();
        await using var taken = _data.OpenSession();
        StartChallenge(taken, Guid.NewGuid(), "Challenge");
        await taken.SaveChangesAsync(Token);
        await using var session = _data.OpenSession();
        var challenge = Challenge();
        await _data.Uses.ApplyAsync(session, created.Code, challenge, Token);
        StartChallenge(session, challenge.ChallengeId, "Challenge");

        await Assert.ThrowsAsync<DocumentAlreadyExistsException>(() => session.SaveChangesAsync(Token));

        Assert.Equal(3, await _data.RemainingUsesAsync(created.Plug.PlugId));
    }

    [Fact]
    public async Task ChallengeThatLosesTheLastUseIsNotSaved()
    {
        var created = await _data.CreateAsync(SingleUse);
        await using var session = _data.OpenSession();
        var challenge = Challenge();
        await _data.Uses.ApplyAsync(session, created.Code, challenge, Token);
        StartChallenge(session, challenge.ChallengeId, "Challenge");
        await _data.UseAsync(created.Code);

        await Assert.ThrowsAnyAsync<ConcurrencyException>(() => session.SaveChangesAsync(Token));

        Assert.Empty(await factory.LoadStreamEventsAsync(challenge.ChallengeId));
    }

    [Fact]
    public async Task OnlyOneOfManyChallengesGetsTheLastUse()
    {
        var created = await _data.CreateAsync(SingleUse);

        var applications = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => _data.UseAsync(created.Code)));

        Assert.Equal((1, 4), (
            applications.Count(application => application.Plug is not null),
            applications.Count(application => application.Refusal == PlugUseRefusal.PlugExhausted)));
    }

    [Fact]
    public async Task CodeRegeneratedDuringTheLookupIsRefused()
    {
        var created = await _data.CreateAsync();
        factory.NextRead.ArmBeforeReadOf<HackingPlugDocument>(_data.Store, async () =>
            await _data.Plugs.RegenerateCodeAsync(created.Plug.PlugId, created.Plug.Version, Token));

        Assert.Equal(PlugUseRefusal.UnknownPlug, (await _data.UseAsync(created.Code)).Refusal);
    }

    [Fact]
    public async Task UseIsRecordedInTheAuditTrail()
    {
        var created = await _data.CreateAsync();
        var challenge = Challenge(target: HackingTarget.Inbox);

        await _data.UseAsync(created.Code, challenge);

        var used = (await factory.LoadStreamEventsAsync(created.Plug.PlugId)).Select(e => e.Data).OfType<HackingPlugUsed>().Single();
        Assert.Equal(
            (challenge.ChallengeId, challenge.CharacterId, HackingTarget.Inbox, PlugPower.Guarantee(5)),
            (used.ChallengeId, used.CharacterId, used.Target, used.Power));
    }

    [Fact]
    public async Task HistoryShowsWhoUsedThePlugOnWhat()
    {
        var created = await _data.CreateAsync();
        var kira = await new LarpEventTestData(factory).CreateCharacterAsync("Kira");
        var challenge = Challenge(target: HackingTarget.Message, characterId: kira.CharacterId);
        await _data.UseAsync(created.Code, challenge);

        var use = (await HistoryAsync(created))!.Uses.Single();

        Assert.Equal(
            new PlugUseSummary(use.UsedAtUtc, kira.CharacterId, "Kira", HackingTarget.Message, challenge.ChallengeId, PlugKind.Guarantee),
            use);
    }

    [Fact]
    public async Task HistoryHasTheNewestUseFirst()
    {
        var created = await _data.CreateAsync();
        var first = Challenge();
        var second = Challenge();
        await _data.UseAsync(created.Code, first);
        factory.Clock.Advance(TimeSpan.FromMinutes(1));
        await _data.UseAsync(created.Code, second);

        var history = await HistoryAsync(created);

        Assert.Equal([second.ChallengeId, first.ChallengeId], history!.Uses.Select(use => use.ChallengeId));
    }

    [Fact]
    public async Task HistoryIsSplitIntoPages()
    {
        var created = await _data.CreateAsync(Permanent);
        for (var use = 0; use <= PlugUsePage.PageSize; use++)
        {
            await _data.UseAsync(created.Code);
        }

        var last = await _data.History.GetUsesAsync(created.Plug.PlugId, 2, Token);

        Assert.Equal((1, 2, 2, 51L), (last!.Uses.Count, last.PageNumber, last.PageCount, last.TotalCount));
    }

    [Fact]
    public async Task HistoryLeavesOutOtherPlugs()
    {
        var spike = await _data.CreateAsync();
        var needle = await _data.CreateAsync(Spike with { Name = "Needle" });
        await _data.UseAsync(needle.Code);

        Assert.Empty((await HistoryAsync(spike))!.Uses);
    }

    [Fact]
    public async Task UnknownPlugHasNoHistory() => Assert.Null(await _data.History.GetUsesAsync(Guid.NewGuid(), 1, Token));

    private Task<PlugUsePage?> HistoryAsync(PlugWithCode plug) => _data.History.GetUsesAsync(plug.Plug.PlugId, 1, Token);
}
