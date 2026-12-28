using SciFiLarpNetwork.Backend.Application.HackingLog;
using SciFiLarpNetwork.Backend.Domain.HackingLog;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;

namespace SciFiLarpNetwork.Backend.Tests.Integration.HackingLog;

/// <summary>The filters, the order and the pages of the hacking log.</summary>
[Collection("HackingLog database")]
public sealed class HackingLogServiceTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private static readonly HackingLogQuery Everything = new(AllEvents: true);

    private readonly HackingLogTestData _log = new(factory);

    public async ValueTask InitializeAsync()
    {
        await factory.ResetAsync();
        _log.SetNoonOf(0);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task EmptyLogHasOneEmptyPage()
    {
        var page = await _log.PageAsync(new HackingLogQuery());

        Assert.Equal((0, 1, 1, 0L), (page.Entries.Count, page.PageNumber, page.PageCount, page.TotalCount));
    }

    [Fact]
    public async Task NewestEntryComesFirst()
    {
        await _log.StoreAsync(
            _log.Entry("Second", _log.StartOf(0).AddHours(2)),
            _log.Entry("First", _log.StartOf(0).AddHours(1)),
            _log.Entry("Third", _log.StartOf(0).AddHours(3)));

        Assert.Equal(["Third", "Second", "First"], await _log.TargetsAsync(Everything));
    }

    [Fact]
    public async Task EntriesOfOneMomentKeepTheOrderTheyHappenedIn()
    {
        await _log.StoreAsync(_log.Entry("First"), _log.Entry("Second"));

        Assert.Equal(["Second", "First"], await _log.TargetsAsync(Everything));
    }

    [Fact]
    public async Task AdministratorEntryShowsTheAccountName()
    {
        var administrator = await _log.AdministratorAsync();
        await _log.StoreAsync(_log.Entry("Vault") with { AdministratorId = administrator.Id.ToString("D") });

        Assert.Equal(administrator.UserName, Assert.Single(await _log.EntriesAsync()).AdministratorName);
    }

    [Fact]
    public async Task GameMastersFilterFindsOnlyAdministratorEntries()
    {
        var administrator = await _log.AdministratorAsync();
        await _log.StoreAsync(
            _log.Entry("By a game master") with { AdministratorId = administrator.Id.ToString("D") },
            _log.Entry("By a character") with { CharacterId = Guid.NewGuid() });

        Assert.Equal(["By a game master"], await _log.TargetsAsync(Everything with { OnlyGameMasters = true }));
    }

    [Fact]
    public async Task CharacterFilterFindsOnlyThatCharacter()
    {
        var characterId = Guid.NewGuid();
        await _log.StoreAsync(
            _log.Entry("Mine") with { CharacterId = characterId },
            _log.Entry("Other") with { CharacterId = Guid.NewGuid() });

        Assert.Equal(["Mine"], await _log.TargetsAsync(Everything with { CharacterId = characterId }));
    }

    [Fact]
    public async Task NetworkFilterFindsOnlyThatNetwork()
    {
        var networkId = Guid.NewGuid();
        await _log.StoreAsync(_log.Entry("Here") with { NetworkId = networkId }, _log.Entry("Nowhere"));

        Assert.Equal(["Here"], await _log.TargetsAsync(Everything with { NetworkId = networkId }));
    }

    [Fact]
    public async Task KindFilterFindsOnlyThatKind()
    {
        await _log.StoreAsync(
            _log.Entry("Won") with { Kind = HackingLogEntryKind.ChallengeSucceeded },
            _log.Entry("Started"));

        Assert.Equal(["Won"], await _log.TargetsAsync(Everything with { Kind = HackingLogEntryKind.ChallengeSucceeded }));
    }

    [Fact]
    public async Task DatapadFilterFindsOnlyThatDatapad()
    {
        var datapadId = Guid.NewGuid();
        await _log.StoreAsync(_log.Entry("Diary") with { DatapadId = datapadId }, _log.Entry("Other"));

        Assert.Equal(["Diary"], await _log.TargetsAsync(Everything with { DatapadId = datapadId }));
    }

    [Fact]
    public async Task BreachFilterKeepsTheEntriesOfOneBreachTogether()
    {
        var breachId = Guid.NewGuid();
        await _log.StoreAsync(
            _log.Entry("Breach start") with { BreachId = breachId },
            _log.Entry("Other breach") with { BreachId = Guid.NewGuid() },
            _log.Entry("Breach end") with { BreachId = breachId });

        Assert.Equal(["Breach end", "Breach start"], await _log.TargetsAsync(Everything with { BreachId = breachId }));
    }

    [Theory]
    [InlineData("vault")]
    [InlineData("  AUL ")]
    public async Task SearchFindsAPartOfTheTargetName(string search)
    {
        await _log.StoreAsync(_log.Entry("The Vault"), _log.Entry("Diary"));

        Assert.Equal(["The Vault"], await _log.TargetsAsync(Everything with { Search = search }));
    }

    [Fact]
    public async Task DefaultIsTheEventOfTheCurrentGameDay()
    {
        var today = await _log.EventOnAsync("Today", 0, 1);
        await _log.EventOnAsync("Later", 5);
        await _log.EventOnAsync("Before", -5);

        Assert.Equal(today.EventId, (await _log.PageAsync(new HackingLogQuery())).EventId);
    }

    [Fact]
    public async Task WithoutAnEventTodayTheDefaultIsTheLastOne()
    {
        await _log.EventOnAsync("Long ago", -9);
        var last = await _log.EventOnAsync("Last", -5, -4);
        await _log.EventOnAsync("Later", 5);

        Assert.Equal(last.EventId, (await _log.PageAsync(new HackingLogQuery())).EventId);
    }

    [Fact]
    public async Task BeforeTheFirstEventEverythingIsListed()
    {
        await _log.EventOnAsync("Later", 5);
        await _log.StoreAsync(_log.Entry("Rehearsal"));

        Assert.Equal(["Rehearsal"], await _log.TargetsAsync(new HackingLogQuery()));
    }

    [Fact]
    public async Task EventHoldsItsGameDaysUntilTheNextMorning()
    {
        var larpEvent = await _log.EventOnAsync("Today", 0);
        await _log.StoreAsync(
            _log.Entry("Too early", _log.StartOf(0).AddTicks(-10)),
            _log.Entry("First moment", _log.StartOf(0)),
            _log.Entry("Last moment", _log.StartOf(1).AddTicks(-10)),
            _log.Entry("Too late", _log.StartOf(1)));

        Assert.Equal(["Last moment", "First moment"],
            await _log.TargetsAsync(new HackingLogQuery(larpEvent.EventId)));
    }

    [Fact]
    public async Task DaysBetweenTheDaysOfAnEventAreNotInIt()
    {
        var larpEvent = await _log.EventOnAsync("Two weekends", 0, 1, 7);
        await _log.StoreAsync(
            _log.Entry("First weekend", _log.StartOf(1)),
            _log.Entry("Week", _log.StartOf(4)),
            _log.Entry("Second weekend", _log.StartOf(7)));

        Assert.Equal(["Second weekend", "First weekend"],
            await _log.TargetsAsync(new HackingLogQuery(larpEvent.EventId)));
    }

    [Fact]
    public async Task DayFilterFindsOnlyThatGameDay()
    {
        var larpEvent = await _log.EventOnAsync("Weekend", 0, 1);
        await _log.StoreAsync(_log.Entry("Saturday", _log.StartOf(0)), _log.Entry("Sunday", _log.StartOf(1)));

        Assert.Equal(["Sunday"],
            await _log.TargetsAsync(new HackingLogQuery(larpEvent.EventId, Day: HackingLogTestData.Day(1))));
    }

    [Fact]
    public async Task UnknownEventHasNoEntries()
    {
        await _log.StoreAsync(_log.Entry("Vault"));

        Assert.Empty(await _log.TargetsAsync(new HackingLogQuery(Guid.NewGuid())));
    }

    [Fact]
    public async Task EventsAreOfferedWithTheirDaysLatestFirst()
    {
        await _log.EventOnAsync("Spring", 0, 1);
        await _log.EventOnAsync("Autumn", 5);
        await _log.EventOnAsync("No days");

        Assert.Equal(
            ["Autumn: 1", "Spring: 2"],
            (await _log.PageAsync(Everything)).Events.Select(larpEvent => $"{larpEvent.Name}: {larpEvent.Days.Count}"));
    }

    [Fact]
    public async Task FiltersAndSearchAndPagesWorkTogether()
    {
        var larpEvent = await _log.EventOnAsync("Today", 0);
        var networkId = Guid.NewGuid();
        await _log.StoreAsync(
        [
            .. Enumerable.Range(1, 51).Select(number =>
                _log.Entry($"Vault {number}", _log.StartOf(0).AddMinutes(number)) with { NetworkId = networkId }),
            _log.Entry("Vault elsewhere"),
            _log.Entry("Vault of yesterday", _log.StartOf(-1)) with { NetworkId = networkId },
            _log.Entry("Diary") with { NetworkId = networkId }
        ]);

        Assert.Equal(["Vault 1"], await _log.TargetsAsync(
            new HackingLogQuery(larpEvent.EventId, NetworkId: networkId, Search: "vault", PageNumber: 2)));
    }

    [Fact]
    public async Task PageHoldsFiftyEntries()
    {
        await _log.StoreAsync([.. Enumerable.Range(1, 51).Select(number => _log.Entry($"Vault {number}"))]);

        var page = await _log.PageAsync(Everything);

        Assert.Equal((50, 2, 51L), (page.Entries.Count, page.PageCount, page.TotalCount));
    }
}
