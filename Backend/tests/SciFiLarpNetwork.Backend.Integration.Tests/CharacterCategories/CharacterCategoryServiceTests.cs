using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.CharacterCategories;
using SciFiLarpNetwork.Backend.Application.Skills;
using SciFiLarpNetwork.Backend.Domain.CharacterCategories;
using SciFiLarpNetwork.Backend.Domain.Skills;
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

    private ISkillService Skills => factory.Services.GetRequiredService<ISkillService>();

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task CreatedCharacterTypeKeepsEveryField()
    {
        var empath = await CreateTalentAsync("Empath");

        var result = await Categories.CreateEntryAsync(CharacterType,
            new CharacterCategoryDefinition("  Counselor  ", 3, empath.TalentId, []), TestContext.Current.CancellationToken);

        Assert.Equivalent(
            new CharacterCategorySummary(result.Value!.EntryId, CharacterType, "Counselor", 3, empath.TalentId, "Empath", false, [],
                false, 1),
            result.Value,
            strict: true);
    }

    [Fact]
    public async Task CreatedSpeciesKeepsItsBaselineSkillsInNameOrder()
    {
        var training = await CreateSkillAsync("Training", isMultiPurchase: true, flags: [GameFlag.GivesExtraTalent]);
        var logic = await CreateSkillAsync("Logic");

        var result = await Categories.CreateEntryAsync(Species,
            new CharacterCategoryDefinition("Vulcan", null, null,
                [new BaselineSkill(training.SkillId, 3), new BaselineSkill(logic.SkillId, 1)]),
            TestContext.Current.CancellationToken);

        Assert.Equivalent(
            new CharacterCategorySummary(result.Value!.EntryId, Species, "Vulcan", null, null, null, false,
                [
                    new BaselineSkillSummary(logic.SkillId, "Logic", 1, false, false),
                    new BaselineSkillSummary(training.SkillId, "Training", 3, false, true)
                ],
                false, 1),
            await Categories.GetEntryAsync(Species, result.Value.EntryId, TestContext.Current.CancellationToken),
            strict: true);
    }

    [Theory]
    [InlineData(" ", null, CatalogOutcome.InvalidName)]
    [InlineData("Pilot", -1, CatalogOutcome.InvalidTalentLimit)]
    [InlineData("Pilot", 100, CatalogOutcome.InvalidTalentLimit)]
    public async Task InvalidDefinitionIsRejected(string name, int? talentLimit, CatalogOutcome expected)
    {
        var result = await Categories.CreateEntryAsync(CharacterType, new CharacterCategoryDefinition(name, talentLimit, null, []),
            TestContext.Current.CancellationToken);

        Assert.Equal(expected, result.Outcome);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(99)]
    public async Task TalentLimitBoundsAreAccepted(int talentLimit)
    {
        var result = await Categories.CreateEntryAsync(CharacterType, new CharacterCategoryDefinition("Pilot", talentLimit, null, []),
            TestContext.Current.CancellationToken);

        Assert.Equal(talentLimit, result.Value!.TalentLimit);
    }

    [Fact]
    public async Task ASpeciesSetsNoTalentLimitOrBaselineTalent()
    {
        var empath = await CreateTalentAsync("Empath");

        var outcomes = new[]
        {
            (await Categories.CreateEntryAsync(Species, new CharacterCategoryDefinition("Vulcan", 2, null, []),
                TestContext.Current.CancellationToken)).Outcome,
            (await Categories.CreateEntryAsync(Species, new CharacterCategoryDefinition("Vulcan", null, empath.TalentId, []),
                TestContext.Current.CancellationToken)).Outcome
        };

        Assert.Equal([CatalogOutcome.NotForThisList, CatalogOutcome.NotForThisList], outcomes);
    }

    [Fact]
    public async Task ACharacterTypeSetsNoBaselineSkills()
    {
        var logic = await CreateSkillAsync("Logic");

        var result = await Categories.CreateEntryAsync(CharacterType,
            new CharacterCategoryDefinition("Pilot", null, null, [new BaselineSkill(logic.SkillId, 1)]),
            TestContext.Current.CancellationToken);

        Assert.Equal(CatalogOutcome.NotForThisList, result.Outcome);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(100)]
    public async Task BaselineSkillCountOutside1To99IsRejected(int count)
    {
        var training = await CreateSkillAsync("Training", isMultiPurchase: true);

        var result = await Categories.CreateEntryAsync(Species,
            new CharacterCategoryDefinition("Vulcan", null, null, [new BaselineSkill(training.SkillId, count)]),
            TestContext.Current.CancellationToken);

        Assert.Equal(CatalogOutcome.InvalidBaselineSkills, result.Outcome);
    }

    [Fact]
    public async Task ABaselineSkillGivenTwiceIsRejected()
    {
        var logic = await CreateSkillAsync("Logic");

        var result = await Categories.CreateEntryAsync(Species,
            new CharacterCategoryDefinition("Vulcan", null, null,
                [new BaselineSkill(logic.SkillId, 1), new BaselineSkill(logic.SkillId, 1)]),
            TestContext.Current.CancellationToken);

        Assert.Equal(CatalogOutcome.InvalidBaselineSkills, result.Outcome);
    }

    [Fact]
    public async Task ACountAbove1IsRejectedForASkillThatIsNotMultiPurchase()
    {
        var logic = await CreateSkillAsync("Logic");

        var result = await Categories.CreateEntryAsync(Species,
            new CharacterCategoryDefinition("Vulcan", null, null, [new BaselineSkill(logic.SkillId, 2)]),
            TestContext.Current.CancellationToken);

        Assert.Equal(CatalogOutcome.InvalidBaselineSkills, result.Outcome);
    }

    [Fact]
    public async Task UnknownBaselineSkillIsRejected()
    {
        var result = await Categories.CreateEntryAsync(Species,
            new CharacterCategoryDefinition("Vulcan", null, null, [new BaselineSkill(Guid.NewGuid(), 1)]),
            TestContext.Current.CancellationToken);

        Assert.Equal(CatalogOutcome.UnknownSkill, result.Outcome);
    }

    [Fact]
    public async Task ArchivedSkillCannotBecomeABaselineSkill()
    {
        var logic = await CreateSkillAsync("Logic");
        await Skills.ArchiveSkillAsync(logic.SkillId, TestContext.Current.CancellationToken);

        var result = await Categories.CreateEntryAsync(Species,
            new CharacterCategoryDefinition("Vulcan", null, null, [new BaselineSkill(logic.SkillId, 1)]),
            TestContext.Current.CancellationToken);

        Assert.Equal(CatalogOutcome.BaselineSkillArchived, result.Outcome);
    }

    [Fact]
    public async Task BaselineSkillArchivedAfterItWasGivenIsKeptOnEdit()
    {
        var logic = await CreateSkillAsync("Logic", isMultiPurchase: true);
        var vulcan = await CreateAsync(Species, "Vulcan", baselineSkills: [new BaselineSkill(logic.SkillId, 1)]);
        await Skills.ArchiveSkillAsync(logic.SkillId, TestContext.Current.CancellationToken);

        var result = await Categories.UpdateEntryAsync(Species, vulcan.EntryId, vulcan.Version,
            new CharacterCategoryDefinition("Vulcans", null, null, [new BaselineSkill(logic.SkillId, 2)]),
            TestContext.Current.CancellationToken);

        Assert.Equivalent(
            new { Name = "Vulcans", BaselineSkills = new[] { new BaselineSkillSummary(logic.SkillId, "Logic", 2, true, false) } },
            result.Value);
    }

    [Fact]
    public async Task BaselineCountKeptAfterTheSkillLostMultiPurchaseIsKeptOnEdit()
    {
        var pinch = await CreateSkillAsync("Nerve pinch", isMultiPurchase: true);
        var vulcan = await CreateAsync(Species, "Vulcan", baselineSkills: [new BaselineSkill(pinch.SkillId, 2)]);
        await Skills.UpdateSkillAsync(pinch.SkillId, pinch.Version,
            new SkillDefinition("Nerve pinch", null, 1, false, false, [], [], [], [], []), TestContext.Current.CancellationToken);

        var result = await Categories.UpdateEntryAsync(Species, vulcan.EntryId, vulcan.Version,
            new CharacterCategoryDefinition("Vulcans", null, null, [new BaselineSkill(pinch.SkillId, 2)]),
            TestContext.Current.CancellationToken);

        Assert.Equivalent(
            new { Name = "Vulcans", BaselineSkills = new[] { new BaselineSkillSummary(pinch.SkillId, "Nerve pinch", 2, false, false) } },
            result.Value);
    }

    [Fact]
    public async Task RaisingABaselineCountAfterTheSkillLostMultiPurchaseIsRejected()
    {
        var pinch = await CreateSkillAsync("Nerve pinch", isMultiPurchase: true);
        var vulcan = await CreateAsync(Species, "Vulcan", baselineSkills: [new BaselineSkill(pinch.SkillId, 2)]);
        await Skills.UpdateSkillAsync(pinch.SkillId, pinch.Version,
            new SkillDefinition("Nerve pinch", null, 1, false, false, [], [], [], [], []), TestContext.Current.CancellationToken);

        var result = await Categories.UpdateEntryAsync(Species, vulcan.EntryId, vulcan.Version,
            new CharacterCategoryDefinition("Vulcan", null, null, [new BaselineSkill(pinch.SkillId, 3)]),
            TestContext.Current.CancellationToken);

        Assert.Equal(CatalogOutcome.InvalidBaselineSkills, result.Outcome);
    }

    [Fact]
    public async Task UnchangedBaselineSkillsInAnotherOrderKeepTheVersion()
    {
        var logic = await CreateSkillAsync("Logic");
        var calm = await CreateSkillAsync("Calm");
        var vulcan = await CreateAsync(Species, "Vulcan",
            baselineSkills: [new BaselineSkill(logic.SkillId, 1), new BaselineSkill(calm.SkillId, 1)]);

        var result = await Categories.UpdateEntryAsync(Species, vulcan.EntryId, vulcan.Version,
            new CharacterCategoryDefinition("Vulcan", null, null,
                [new BaselineSkill(calm.SkillId, 1), new BaselineSkill(logic.SkillId, 1)]),
            TestContext.Current.CancellationToken);

        Assert.Equal(1, result.Value!.Version);
    }

    [Fact]
    public async Task ChangedBaselineSkillCountIsSaved()
    {
        var training = await CreateSkillAsync("Training", isMultiPurchase: true);
        var vulcan = await CreateAsync(Species, "Vulcan", baselineSkills: [new BaselineSkill(training.SkillId, 1)]);

        var result = await Categories.UpdateEntryAsync(Species, vulcan.EntryId, vulcan.Version,
            new CharacterCategoryDefinition("Vulcan", null, null, [new BaselineSkill(training.SkillId, 2)]),
            TestContext.Current.CancellationToken);

        Assert.Equal((2L, 2), (result.Value!.Version, result.Value.BaselineSkills.Single().Count));
    }

    [Fact]
    public async Task NameIsUniqueWithinAListIgnoringCase()
    {
        await CreateAsync(Species, "Vulcan");

        var result = await Categories.CreateEntryAsync(Species, CharacterCategoryDefinition.Named("VULCAN"),
            TestContext.Current.CancellationToken);

        Assert.Equal(CatalogOutcome.NameAlreadyUsed, result.Outcome);
    }

    [Fact]
    public async Task TheSameNameMayBeUsedInBothLists()
    {
        await CreateAsync(Species, "Android");

        var result = await Categories.CreateEntryAsync(CharacterType, CharacterCategoryDefinition.Named("Android"),
            TestContext.Current.CancellationToken);

        Assert.Equal(CatalogOutcome.Succeeded, result.Outcome);
    }

    [Fact]
    public async Task RenamingToAnotherEntrysNameIsRejected()
    {
        await CreateAsync(Species, "Vulcan");
        var human = await CreateAsync(Species, "Human");

        var result = await Categories.UpdateEntryAsync(Species, human.EntryId, human.Version,
            CharacterCategoryDefinition.Named("vulcan"), TestContext.Current.CancellationToken);

        Assert.Equal(CatalogOutcome.NameAlreadyUsed, result.Outcome);
    }

    [Fact]
    public async Task ChangingOnlyTheCaseOfTheNameIsAccepted()
    {
        var human = await CreateAsync(Species, "human");

        var result = await Categories.UpdateEntryAsync(Species, human.EntryId, human.Version,
            CharacterCategoryDefinition.Named("Human"), TestContext.Current.CancellationToken);

        Assert.Equal(("Human", 2L), (result.Value!.Name, result.Value.Version));
    }

    [Fact]
    public async Task EditedCharacterTypeKeepsEveryField()
    {
        var empath = await CreateTalentAsync("Empath");
        var pilot = await CreateAsync(CharacterType, "Pilot");

        var result = await Categories.UpdateEntryAsync(CharacterType, pilot.EntryId, pilot.Version,
            new CharacterCategoryDefinition(" Ace pilot ", 4, empath.TalentId, []), TestContext.Current.CancellationToken);

        Assert.Equivalent(
            new CharacterCategorySummary(pilot.EntryId, CharacterType, "Ace pilot", 4, empath.TalentId, "Empath", false, [], false, 2),
            await Categories.GetEntryAsync(CharacterType, pilot.EntryId, TestContext.Current.CancellationToken),
            strict: true);
        Assert.Equal(CatalogOutcome.Succeeded, result.Outcome);
    }

    [Fact]
    public async Task UnchangedEditKeepsTheVersion()
    {
        var pilot = await CreateAsync(CharacterType, "Pilot", talentLimit: 4);

        var result = await Categories.UpdateEntryAsync(CharacterType, pilot.EntryId, pilot.Version,
            new CharacterCategoryDefinition(" Pilot ", 4, null, []), TestContext.Current.CancellationToken);

        Assert.Equal(1, result.Value!.Version);
    }

    [Fact]
    public async Task EditBasedOnAnOlderVersionIsStale()
    {
        var human = await CreateAsync(Species, "Human");
        await Categories.UpdateEntryAsync(Species, human.EntryId, human.Version, CharacterCategoryDefinition.Named("Humans"),
            TestContext.Current.CancellationToken);

        var result = await Categories.UpdateEntryAsync(Species, human.EntryId, human.Version,
            CharacterCategoryDefinition.Named("Humanity"), TestContext.Current.CancellationToken);

        Assert.Equal(CatalogOutcome.StaleVersion, result.Outcome);
    }

    [Fact]
    public async Task EntryOfTheOtherListIsNotFound()
    {
        var human = await CreateAsync(Species, "Human");

        var outcomes = new[]
        {
            (await Categories.UpdateEntryAsync(CharacterType, human.EntryId, human.Version,
                CharacterCategoryDefinition.Named("Human"), TestContext.Current.CancellationToken)).Outcome,
            (await Categories.ArchiveEntryAsync(CharacterType, human.EntryId, TestContext.Current.CancellationToken)).Outcome
        };

        Assert.Equivalent(
            new { Outcomes = new[] { CatalogOutcome.NotFound, CatalogOutcome.NotFound }, Entry = (CharacterCategorySummary?)null },
            new { Outcomes = outcomes, Entry = await Categories.GetEntryAsync(CharacterType, human.EntryId, TestContext.Current.CancellationToken) });
    }

    [Fact]
    public async Task UnknownBaselineTalentIsRejected()
    {
        var result = await Categories.CreateEntryAsync(CharacterType,
            new CharacterCategoryDefinition("Counselor", null, Guid.NewGuid(), []), TestContext.Current.CancellationToken);

        Assert.Equal(CatalogOutcome.UnknownTalent, result.Outcome);
    }

    [Fact]
    public async Task ArchivedTalentCannotBecomeABaselineTalent()
    {
        var empath = await CreateTalentAsync("Empath");
        await Talents.ArchiveTalentAsync(empath.TalentId, TestContext.Current.CancellationToken);

        var result = await Categories.CreateEntryAsync(CharacterType,
            new CharacterCategoryDefinition("Counselor", null, empath.TalentId, []), TestContext.Current.CancellationToken);

        Assert.Equal(CatalogOutcome.BaselineTalentArchived, result.Outcome);
    }

    [Fact]
    public async Task BaselineTalentArchivedAfterItWasChosenIsKeptOnEdit()
    {
        var empath = await CreateTalentAsync("Empath");
        var counselor = await CreateAsync(CharacterType, "Counselor", baselineTalentId: empath.TalentId);
        await Talents.ArchiveTalentAsync(empath.TalentId, TestContext.Current.CancellationToken);

        var result = await Categories.UpdateEntryAsync(CharacterType, counselor.EntryId, counselor.Version,
            new CharacterCategoryDefinition("Counselors", 2, empath.TalentId, []), TestContext.Current.CancellationToken);

        Assert.Equivalent(
            new { Name = "Counselors", TalentLimit = (int?)2, BaselineTalentId = (Guid?)empath.TalentId, IsBaselineTalentArchived = true },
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
        var counselor = await CreateAsync(CharacterType, "Counselor");

        var result = await factory.Clock.HoldAtFirstReadAsync(
            () => Categories.UpdateEntryAsync(CharacterType, counselor.EntryId, counselor.Version,
                new CharacterCategoryDefinition("Counselor", null, empath.TalentId, []), TestContext.Current.CancellationToken),
            () => Talents.ArchiveTalentAsync(empath.TalentId, TestContext.Current.CancellationToken));

        Assert.Equal(CatalogOutcome.ConcurrentChange, result.Outcome);
    }

    [Fact]
    public async Task ArchivingANewBaselineSkillDuringTheEditRejectsTheEdit()
    {
        var logic = await CreateSkillAsync("Logic");
        var vulcan = await CreateAsync(Species, "Vulcan");

        var result = await factory.Clock.HoldAtFirstReadAsync(
            () => Categories.UpdateEntryAsync(Species, vulcan.EntryId, vulcan.Version,
                new CharacterCategoryDefinition("Vulcan", null, null, [new BaselineSkill(logic.SkillId, 1)]),
                TestContext.Current.CancellationToken),
            () => Skills.ArchiveSkillAsync(logic.SkillId, TestContext.Current.CancellationToken));

        Assert.Equal(CatalogOutcome.ConcurrentChange, result.Outcome);
    }

    [Fact]
    public async Task ConcurrentCreatesWithTheSameNameLetOnlyOneSucceed()
    {
        using var overlap = new Barrier(2);
        factory.Clock.ReadBarrier = overlap;

        var outcomes = await Task.WhenAll(
            Task.Run(async () => (await Categories.CreateEntryAsync(Species, CharacterCategoryDefinition.Named("Vulcan"),
                TestContext.Current.CancellationToken)).Outcome),
            Task.Run(async () => (await Categories.CreateEntryAsync(Species, CharacterCategoryDefinition.Named("VULCAN"),
                TestContext.Current.CancellationToken)).Outcome));
        factory.Clock.ReadBarrier = null;

        Assert.Equal([CatalogOutcome.Succeeded, CatalogOutcome.NameAlreadyUsed], outcomes.Order());
    }

    private async Task<CharacterCategorySummary> CreateAsync(
        CharacterCategoryList list,
        string name,
        int? talentLimit = null,
        Guid? baselineTalentId = null,
        IReadOnlyList<BaselineSkill>? baselineSkills = null) =>
        (await Categories.CreateEntryAsync(list,
            new CharacterCategoryDefinition(name, talentLimit, baselineTalentId, baselineSkills ?? []),
            TestContext.Current.CancellationToken)).Value!;

    private async Task<TalentSummary> CreateTalentAsync(string name) =>
        (await Talents.CreateTalentAsync(new TalentDefinition(name, null, [], [], []), TestContext.Current.CancellationToken)).Value!;

    private async Task<SkillSummary> CreateSkillAsync(string name, bool isMultiPurchase = false, IReadOnlyList<GameFlag>? flags = null) =>
        (await Skills.CreateSkillAsync(new SkillDefinition(name, null, 1, isMultiPurchase, false, [], flags ?? [], [], [], []),
            TestContext.Current.CancellationToken)).Value!;
}
