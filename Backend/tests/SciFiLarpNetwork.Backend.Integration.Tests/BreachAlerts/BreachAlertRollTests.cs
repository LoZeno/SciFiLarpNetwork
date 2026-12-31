using System.Net;
using Marten;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Domain.Characters;
using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Infrastructure.Players.PlayerDocuments;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Breaches;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using SciFiLarpNetwork.Backend.Tests.Integration.NetworkSignIn;
using SciFiLarpNetwork.Backend.Tests.Integration.TestDoubles;

namespace SciFiLarpNetwork.Backend.Tests.Integration.BreachAlerts;

/// <summary>Who may notice a breach, and when they get a roll for it (SPEC-70).</summary>
[Collection("BreachAlerts database")]
public sealed class BreachAlertRollTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private readonly BreachAlertTestData _data = new(factory);

    private FixedAlertDice Dice => factory.AlertDice;

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task EachDefenderRollsAtEachFullInterval()
    {
        await _data.StartAsync();
        await _data.DefenderAsync();
        await _data.DefenderAsync("Orin");
        var rolls = new List<int>();
        foreach (var seconds in new[] { 170, 10, 170, 10 })
        {
            await _data.SpendAsync(minutes: 0, seconds);
            rolls.Add(Dice.Rolls);
        }

        Assert.Equal([0, 2, 2, 4], rolls);
    }

    [Theory]
    [InlineData(39, 1)]
    [InlineData(40, 0)]
    public async Task ChanceGrowsWithTheLevelOfTheDefender(int roll, int alerts)
    {
        await _data.StartAsync();
        await _data.DefenderAsync(level: 4);
        Dice.Number = roll;
        await _data.SpendAsync(minutes: 3);

        Assert.Equal(alerts, (await _data.StoredAsync()).Count);
    }

    [Fact]
    public async Task DefenderRegisteredForAnotherDayOfTheEventIsAlerted()
    {
        await _data.StartAsync();
        await _data.DefenderAsync(dayIndexes: 1);
        await _data.RaiseAlertsAsync();

        Assert.Single(await _data.StoredAsync());
    }

    [Fact]
    public async Task CharacterWithoutAccessCybersecurityIsNotAlerted()
    {
        await _data.StartAsync();
        await _data.CharacterAsync("Dana", [GameFlag.ImprovesCybersecurity]);

        await AssertNobodyIsAlertedAsync();
    }

    [Fact]
    public async Task CharacterWithoutTheNetworkIsNotAlerted()
    {
        await _data.StartAsync();
        var defender = await _data.DefenderAsync();
        await _data.SignIn.ChangeAsync(defender.Summary, definition => definition with { NetworkIds = [] });

        await AssertNobodyIsAlertedAsync();
    }

    [Fact]
    public async Task CharacterWhoIsNotActiveIsNotAlerted()
    {
        await _data.StartAsync();
        var defender = await _data.DefenderAsync();
        await _data.SignIn.ChangeAsync(defender.Summary, definition => definition with { Status = CharacterStatus.Retired });

        await AssertNobodyIsAlertedAsync();
    }

    [Fact]
    public async Task CharacterOfAnotherEventIsNotAlerted()
    {
        await _data.StartAsync();
        var signedUp = await _data.SignIn.SignedUpAsync("Dana");
        await _data.GiveSkillsAsync(signedUp.Character, GameFlag.AccessCybersecurity);
        await _data.SignIn.ChangeAsync(signedUp.Character,
            definition => definition with { NetworkIds = [_data.Network.NetworkId] });

        await AssertNobodyIsAlertedAsync();
    }

    [Fact]
    public async Task HackerWithCybersecurityIsNotAlertedOfTheirOwnBreach()
    {
        await _data.StartAsync();
        await _data.GiveSkillsAsync(_data.Hacker.Summary, GameFlag.AccessHacking, GameFlag.AccessCybersecurity);
        await _data.SignIn.ChangeAsync(_data.Hacker.Summary,
            definition => definition with { NetworkIds = [_data.Network.NetworkId] });

        await AssertNobodyIsAlertedAsync();
    }

    [Fact]
    public async Task DefenderGetsOneAlertAndThenNoMoreRollsForABreach()
    {
        await _data.StartAsync();
        await _data.DefenderAsync();
        Dice.Number = 0;
        await _data.SpendAsync(minutes: 9);

        Assert.Equal((1, 1), ((await _data.StoredAsync()).Count, Dice.Rolls));
    }

    [Fact]
    public async Task ChanceOfZeroAlertsNobody()
    {
        await _data.StartAsync(HackingSettings.Default with { AlertChancePerLevel = 0 });
        await _data.DefenderAsync();

        await AssertNobodyIsAlertedAsync();
    }

    [Fact]
    public async Task ChanceOfAHundredAlertsEveryDefenderAtTheFirstRoll()
    {
        await _data.StartAsync(HackingSettings.Default with { AlertChancePerLevel = 100 });
        await _data.DefenderAsync();
        await _data.DefenderAsync("Orin");
        await _data.SpendAsync(minutes: 3);

        Assert.Equal(2, (await _data.StoredAsync()).Count);
    }

    [Fact]
    public async Task BreachKeepsTheSettingsItStartedWith()
    {
        await _data.StartAsync();
        await _data.DefenderAsync();
        await _data.Challenges.SaveSettingsAsync(HackingSettings.Default with { AlertIntervalMinutes = 1, AlertChancePerLevel = 100 });
        await _data.SpendAsync(minutes: 3);

        Assert.Equal((0, 1), ((await _data.StoredAsync()).Count, Dice.Rolls));
    }

    [Fact]
    public async Task TimeOfTwoBreachesOfTheNetworkAddsUp()
    {
        await _data.StartAsync();
        await _data.DefenderAsync();
        await _data.SpendAsync(minutes: 2);
        await _data.LeaveAsync();
        factory.Clock.Advance(TimeSpan.FromMinutes(30));
        await _data.ComeBackAsync();
        await _data.SpendAsync(minutes: 0, seconds: 50);
        var before = Dice.Rolls;
        await _data.SpendAsync(minutes: 1, seconds: 10);

        Assert.Equal((0, 1), (before, Dice.Rolls));
    }

    [Fact]
    public async Task TimeInDifferentNetworksDoesNotAddUp()
    {
        await _data.StartAsync();
        await _data.DefenderAsync();
        await _data.SpendAsync(minutes: 2);
        var other = await _data.Breaches.HackingAsync(_data.Hacker, await _data.Breaches.NetworkAsync(level: 0, code: "other"));
        await _data.SpendAsync(TimeSpan.FromMinutes(2), other);

        Assert.Equal(0, Dice.Rolls);
    }

    [Fact]
    public async Task TimeOfDifferentHackersDoesNotAddUp()
    {
        await _data.StartAsync();
        await _data.DefenderAsync();
        var other = await _data.Breaches.HackingAsync(
            await _data.CharacterAsync("Vex", [GameFlag.AccessHacking]), _data.Network);
        await _data.SpendAsync(minutes: 2);
        await _data.LeaveAsync();
        other = await _data.Breaches.IdentifiedAsync(other, _data.Network);
        await _data.SpendAsync(TimeSpan.FromMinutes(2), other);

        Assert.Equal(0, Dice.Rolls);
    }

    [Fact]
    public async Task TimeOfDifferentGameDaysDoesNotAddUp()
    {
        await _data.StartAsync();
        await _data.DefenderAsync();
        await _data.SpendAsync(minutes: 2);
        _data.SignIn.SetLocalNow(NetworkSignInTestData.On(1, 12));
        await _data.ComeBackAsync();
        await _data.SpendAsync(minutes: 2);

        Assert.Equal(0, Dice.Rolls);
    }

    [Fact]
    public async Task RollAfterALocalBreachBecameRemoteIsAboutTheRemoteOne()
    {
        await _data.StartAsync();
        var defender = await _data.DefenderAsync();
        await _data.SpendAsync(minutes: 2);
        await _data.GoRemoteAsync();
        Dice.Number = 0;
        await _data.SpendAsync(minutes: 1);

        Assert.True((await _data.AlertOfAsync(defender)).IsRemote);
    }

    [Fact]
    public async Task ClosedTabGivesNoRoll()
    {
        await _data.StartAsync();
        await _data.DefenderAsync();
        await _data.SpendAsync(minutes: 1, seconds: 30);
        factory.Clock.Advance(TimeSpan.FromMinutes(10));
        await _data.Breaches.SweepAsync();

        Assert.Equal((HttpStatusCode.Unauthorized, 0), (await _data.ContactAsync(), Dice.Rolls));
    }

    [Fact]
    public async Task TabThatComesBackInTimeCountsTheGap()
    {
        await _data.StartAsync();
        await _data.DefenderAsync();
        await _data.SpendAsync(minutes: 1, seconds: 30);
        await _data.SpendAsync(minutes: 1, seconds: 40);

        Assert.Equal(1, Dice.Rolls);
    }

    [Fact]
    public async Task GapThatPassesTwoIntervalsGivesTwoRolls()
    {
        await _data.StartAsync(HackingSettings.Default with { AlertIntervalMinutes = 1 });
        await _data.DefenderAsync();
        await _data.SpendAsync(minutes: 0, seconds: 40);
        await _data.SpendAsync(minutes: 1, seconds: 30);

        Assert.Equal(2, Dice.Rolls);
    }

    [Fact]
    public async Task GapThatPassesTwoIntervalsRaisesOneAlert()
    {
        await _data.StartAsync(HackingSettings.Default with { AlertIntervalMinutes = 1 });
        await _data.DefenderAsync();
        await _data.SpendAsync(minutes: 0, seconds: 40);
        Dice.Number = 0;
        await _data.SpendAsync(minutes: 1, seconds: 30);

        Assert.Single(await _data.StoredAsync());
    }

    [Fact]
    public async Task RestartOfTheServerForgetsNoTime()
    {
        await _data.StartAsync();
        await _data.DefenderAsync();
        await _data.SpendAsync(minutes: 2, seconds: 30);
        await using var restarted = factory.WithWebHostBuilder(_ => { });
        using var client = restarted.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        factory.Clock.Advance(TimeSpan.FromSeconds(60));
        using var request = new HttpRequestMessage(HttpMethod.Get, BreachTestData.BreachPath);
        request.Headers.Add("Cookie", _data.Hacker.Cookies);
        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal((HttpStatusCode.OK, 1), (response.StatusCode, Dice.Rolls));
    }

    [Fact]
    public async Task RestartOfTheServerBetweenTwoBreachesForgetsNoTime()
    {
        await _data.StartAsync();
        await _data.DefenderAsync();
        await _data.SpendAsync(minutes: 2);
        await _data.LeaveAsync();
        await using var restarted = factory.WithWebHostBuilder(_ => { });
        using var client = restarted.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        await _data.ComeBackAsync(client);
        factory.Clock.Advance(TimeSpan.FromSeconds(70));
        using var response = await DeviceApi.SendAsync(client, HttpMethod.Get, BreachTestData.BreachPath, null,
            header: ("Cookie", _data.Hacker.Cookies));

        Assert.Equal((HttpStatusCode.OK, 1), (response.StatusCode, Dice.Rolls));
    }

    [Fact]
    public async Task MoreDefendersTakeNoMoreReadsOfCharacters()
    {
        await _data.StartAsync();
        await _data.DefenderAsync();
        var forOne = await CharacterReadsOfARollAsync();
        await _data.DefenderAsync("Orin");
        await _data.DefenderAsync("Vex");

        Assert.Equal(forOne, await CharacterReadsOfARollAsync());
    }

    [Fact]
    public async Task RequestsAtTheSameMomentCountTheGapOnce()
    {
        await _data.StartAsync(HackingSettings.Default with { AlertIntervalMinutes = 1 });
        await _data.DefenderAsync();
        factory.Clock.Advance(TimeSpan.FromSeconds(65));
        await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => _data.ContactAsync()));
        factory.Clock.Advance(TimeSpan.FromSeconds(45));
        await _data.ContactAsync();

        Assert.Single(await _data.InsideAsync(), inside => inside < TimeSpan.FromSeconds(115));
    }

    /// <returns>How often the server reads characters in the request that brings the next roll.</returns>
    private async Task<int> CharacterReadsOfARollAsync()
    {
        await _data.SpendAsync(minutes: 2, seconds: 50);
        return await factory.NextRead.CountOfAsync<CharacterDocument>(
            factory.Services.GetRequiredService<IDocumentStore>(), () => _data.SpendAsync(minutes: 0, seconds: 10));
    }

    private async Task AssertNobodyIsAlertedAsync()
    {
        await _data.RaiseAlertsAsync();

        Assert.Empty(await _data.StoredAsync());
    }
}
