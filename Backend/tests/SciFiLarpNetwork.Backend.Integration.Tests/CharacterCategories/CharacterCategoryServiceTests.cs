using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.CharacterCategories;
using SciFiLarpNetwork.Backend.Application.Skills;
using SciFiLarpNetwork.Backend.Domain.CharacterCategories;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.TestDoubles;

namespace SciFiLarpNetwork.Backend.Tests.Integration.CharacterCategories;

[Collection("Backend database integration")]
public sealed class CharacterCategoryServiceTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private const CharacterCategoryList Species = CharacterCategoryList.Species;
    private const CharacterCategoryList CharacterType = CharacterCategoryList.CharacterType;

    private ICharacterCategoryService Categories => factory.Services.GetRequiredService<ICharacterCategoryService>();

    private ITalentService Talents => factory.Services.GetRequiredService<ITalentService>();

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task CreatedEntryKeepsEveryField()
    {
        var empath = await CreateTalentAsync("Empath");

        var result = await Categories.CreateEntryAsync(Species, new CharacterCategoryDefinition("  Vulcan  ", 3, empath.TalentId),
            TestContext.Current.CancellationToken);

        Assert.Equivalent(
            new CharacterCategorySummary(result.Value!.EntryId, Species, "Vulcan", 3, empath.TalentId, "Empath", false, false, 1),
            result.Value,
            strict: true);
    }

    [Theory]
    [InlineData(" ", null, CatalogOutcome.InvalidName)]
    [InlineData("Vulcan", -1, CatalogOutcome.InvalidTalentLimit)]
    [InlineData("Vulcan", 100, CatalogOutcome.InvalidTalentLimit)]
    public async Task InvalidDefinitionIsRejected(string name, int? talentLimit, CatalogOutcome expected)
    {
        var result = await Categories.CreateEntryAsync(Species, new CharacterCategoryDefinition(name, talentLimit, null),
            TestContext.Current.CancellationToken);

        Assert.Equal(expected, result.Outcome);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(99)]
    public async Task TalentLimitBoundsAreAccepted(int talentLimit)
    {
        var result = await Categories.CreateEntryAsync(Species, new CharacterCategoryDefinition("Vulcan", talentLimit, null),
            TestContext.Current.CancellationToken);

        Assert.Equal(talentLimit, result.Value!.TalentLimit);
    }

    [Fact]
    public async Task NameIsUniqueWithinAListIgnoringCase()
    {
        await CreateAsync(Species, "Vulcan");

        var result = await Categories.CreateEntryAsync(Species, new CharacterCategoryDefinition("VULCAN", null, null),
            TestContext.Current.CancellationToken);

        Assert.Equal(CatalogOutcome.NameAlreadyUsed, result.Outcome);
    }

    [Fact]
    public async Task TheSameNameMayBeUsedInBothLists()
    {
        await CreateAsync(Species, "Android");

        var result = await Categories.CreateEntryAsync(CharacterType, new CharacterCategoryDefinition("Android", null, null),
            TestContext.Current.CancellationToken);

        Assert.Equal(CatalogOutcome.Succeeded, result.Outcome);
    }

    [Fact]
    public async Task RenamingToAnotherEntrysNameIsRejected()
    {
        await CreateAsync(Species, "Vulcan");
        var human = await CreateAsync(Species, "Human");

        var result = await Categories.UpdateEntryAsync(Species, human.EntryId, human.Version,
            new CharacterCategoryDefinition("vulcan", null, null), TestContext.Current.CancellationToken);

        Assert.Equal(CatalogOutcome.NameAlreadyUsed, result.Outcome);
    }

    [Fact]
    public async Task ChangingOnlyTheCaseOfTheNameIsAccepted()
    {
        var human = await CreateAsync(Species, "human");

        var result = await Categories.UpdateEntryAsync(Species, human.EntryId, human.Version,
            new CharacterCategoryDefinition("Human", null, null), TestContext.Current.CancellationToken);

        Assert.Equal(("Human", 2L), (result.Value!.Name, result.Value.Version));
    }

    [Fact]
    public async Task EditedCharacterTypeKeepsEveryField()
    {
        var empath = await CreateTalentAsync("Empath");
        var pilot = await CreateAsync(CharacterType, "Pilot");

        var result = await Categories.UpdateEntryAsync(CharacterType, pilot.EntryId, pilot.Version,
            new CharacterCategoryDefinition(" Ace pilot ", 4, empath.TalentId), TestContext.Current.CancellationToken);

        Assert.Equivalent(
            new CharacterCategorySummary(pilot.EntryId, CharacterType, "Ace pilot", 4, empath.TalentId, "Empath", false, false, 2),
            await Categories.GetEntryAsync(CharacterType, pilot.EntryId, TestContext.Current.CancellationToken),
            strict: true);
        Assert.Equal(CatalogOutcome.Succeeded, result.Outcome);
    }

    [Fact]
    public async Task UnchangedEditKeepsTheVersion()
    {
        var human = await CreateAsync(Species, "Human", talentLimit: 4);

        var result = await Categories.UpdateEntryAsync(Species, human.EntryId, human.Version,
            new CharacterCategoryDefinition(" Human ", 4, null), TestContext.Current.CancellationToken);

        Assert.Equal(1, result.Value!.Version);
    }

    [Fact]
    public async Task EditBasedOnAnOlderVersionIsStale()
    {
        var human = await CreateAsync(Species, "Human");
        await Categories.UpdateEntryAsync(Species, human.EntryId, human.Version, new CharacterCategoryDefinition("Humans", null, null),
            TestContext.Current.CancellationToken);

        var result = await Categories.UpdateEntryAsync(Species, human.EntryId, human.Version,
            new CharacterCategoryDefinition("Humanity", null, null), TestContext.Current.CancellationToken);

        Assert.Equal(CatalogOutcome.StaleVersion, result.Outcome);
    }

    [Fact]
    public async Task EntryOfTheOtherListIsNotFound()
    {
        var human = await CreateAsync(Species, "Human");

        var outcomes = new[]
        {
            (await Categories.UpdateEntryAsync(CharacterType, human.EntryId, human.Version,
                new CharacterCategoryDefinition("Human", null, null), TestContext.Current.CancellationToken)).Outcome,
            (await Categories.ArchiveEntryAsync(CharacterType, human.EntryId, TestContext.Current.CancellationToken)).Outcome
        };

        Assert.Equivalent(
            new { Outcomes = new[] { CatalogOutcome.NotFound, CatalogOutcome.NotFound }, Entry = (CharacterCategorySummary?)null },
            new { Outcomes = outcomes, Entry = await Categories.GetEntryAsync(CharacterType, human.EntryId, TestContext.Current.CancellationToken) });
    }

    [Fact]
    public async Task UnknownBaselineTalentIsRejected()
    {
        var result = await Categories.CreateEntryAsync(Species, new CharacterCategoryDefinition("Vulcan", null, Guid.NewGuid()),
            TestContext.Current.CancellationToken);

        Assert.Equal(CatalogOutcome.UnknownTalent, result.Outcome);
    }

    [Fact]
    public async Task ArchivedTalentCannotBecomeABaselineTalent()
    {
        var empath = await CreateTalentAsync("Empath");
        await Talents.ArchiveTalentAsync(empath.TalentId, TestContext.Current.CancellationToken);

        var result = await Categories.CreateEntryAsync(Species, new CharacterCategoryDefinition("Vulcan", null, empath.TalentId),
            TestContext.Current.CancellationToken);

        Assert.Equal(CatalogOutcome.BaselineTalentArchived, result.Outcome);
    }

    [Fact]
    public async Task BaselineTalentArchivedAfterItWasChosenIsKeptOnEdit()
    {
        var empath = await CreateTalentAsync("Empath");
        var vulcan = await CreateAsync(Species, "Vulcan", baselineTalentId: empath.TalentId);
        await Talents.ArchiveTalentAsync(empath.TalentId, TestContext.Current.CancellationToken);

        var result = await Categories.UpdateEntryAsync(Species, vulcan.EntryId, vulcan.Version,
            new CharacterCategoryDefinition("Vulcans", 2, empath.TalentId), TestContext.Current.CancellationToken);

        Assert.Equivalent(
            new { Name = "Vulcans", TalentLimit = (int?)2, BaselineTalentId = (Guid?)empath.TalentId, IsBaselineTalentArchived = true },
            result.Value);
    }

    [Fact]
    public async Task ArchivedEntriesAreListedOnlyOnRequestInNameOrder()
    {
        await CreateAsync(Species, "vulcan");
        await CreateAsync(Species, "Human");
        var andorian = await CreateAsync(Species, "Andorian");
        await CreateAsync(CharacterType, "Pilot");
        await Categories.ArchiveEntryAsync(Species, andorian.EntryId, TestContext.Current.CancellationToken);

        Assert.Equal(
            new { Active = "Human,vulcan", All = "Andorian,Human,vulcan" },
            new
            {
                Active = string.Join(',', (await Categories.GetEntriesAsync(Species, false, TestContext.Current.CancellationToken)).Select(e => e.Name)),
                All = string.Join(',', (await Categories.GetEntriesAsync(Species, true, TestContext.Current.CancellationToken)).Select(e => e.Name))
            });
    }

    [Fact]
    public async Task ArchiveAndUnarchiveToggleTheEntry()
    {
        var pilot = await CreateAsync(CharacterType, "Pilot");

        var archived = await Categories.ArchiveEntryAsync(CharacterType, pilot.EntryId, TestContext.Current.CancellationToken);
        var archivedAgain = await Categories.ArchiveEntryAsync(CharacterType, pilot.EntryId, TestContext.Current.CancellationToken);
        var unarchived = await Categories.UnarchiveEntryAsync(CharacterType, pilot.EntryId, TestContext.Current.CancellationToken);

        Assert.Equal(
            [(true, 2L), (true, 2L), (false, 3L)],
            new[] { archived, archivedAgain, unarchived }.Select(r => (r.Value!.IsArchived, r.Value.Version)));
    }

    [Fact]
    public async Task ArchivingAnUnknownEntryIsNotFound()
    {
        var result = await Categories.ArchiveEntryAsync(Species, Guid.NewGuid(), TestContext.Current.CancellationToken);

        Assert.Equal(CatalogOutcome.NotFound, result.Outcome);
    }

    [Fact]
    public async Task ArchivingTheChosenBaselineTalentDuringTheEditRejectsTheEdit()
    {
        var empath = await CreateTalentAsync("Empath");
        var vulcan = await CreateAsync(Species, "Vulcan");

        var result = await factory.Clock.HoldAtFirstReadAsync(
            () => Categories.UpdateEntryAsync(Species, vulcan.EntryId, vulcan.Version,
                new CharacterCategoryDefinition("Vulcan", null, empath.TalentId), TestContext.Current.CancellationToken),
            () => Talents.ArchiveTalentAsync(empath.TalentId, TestContext.Current.CancellationToken));

        Assert.Equal(CatalogOutcome.ConcurrentChange, result.Outcome);
    }

    [Fact]
    public async Task ConcurrentCreatesWithTheSameNameLetOnlyOneSucceed()
    {
        using var overlap = new Barrier(2);
        factory.Clock.ReadBarrier = overlap;

        var outcomes = await Task.WhenAll(
            Task.Run(async () => (await Categories.CreateEntryAsync(Species, new CharacterCategoryDefinition("Vulcan", null, null),
                TestContext.Current.CancellationToken)).Outcome),
            Task.Run(async () => (await Categories.CreateEntryAsync(Species, new CharacterCategoryDefinition("VULCAN", null, null),
                TestContext.Current.CancellationToken)).Outcome));
        factory.Clock.ReadBarrier = null;

        Assert.Equal([CatalogOutcome.Succeeded, CatalogOutcome.NameAlreadyUsed], outcomes.Order());
    }

    private async Task<CharacterCategorySummary> CreateAsync(
        CharacterCategoryList list,
        string name,
        int? talentLimit = null,
        Guid? baselineTalentId = null) =>
        (await Categories.CreateEntryAsync(list, new CharacterCategoryDefinition(name, talentLimit, baselineTalentId),
            TestContext.Current.CancellationToken)).Value!;

    private async Task<TalentSummary> CreateTalentAsync(string name) =>
        (await Talents.CreateTalentAsync(new TalentDefinition(name, null, [], [], []), TestContext.Current.CancellationToken)).Value!;
}
