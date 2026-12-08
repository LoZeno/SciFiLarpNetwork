using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.CharacterCategories;
using SciFiLarpNetwork.Backend.Application.Skills;
using SciFiLarpNetwork.Backend.Domain.CharacterCategories;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Skills;

[Collection("Backend database integration")]
public sealed class TalentPrerequisiteServiceTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private ITalentService Talents => factory.Services.GetRequiredService<ITalentService>();

    private ISkillService Skills => factory.Services.GetRequiredService<ISkillService>();

    private ICharacterCategoryService Categories => factory.Services.GetRequiredService<ICharacterCategoryService>();

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task CreatedTalentKeepsEveryPrerequisite()
    {
        var vulcan = await CreateEntryAsync(CharacterCategoryList.Species, "Vulcan");
        var human = await CreateEntryAsync(CharacterCategoryList.Species, "Human");
        var pilot = await CreateEntryAsync(CharacterCategoryList.CharacterType, "Pilot");
        var logic = await CreateAsync("Logic");
        var calm = await CreateAsync("Calm");
        var focus = await CreateAsync("Focus");

        var result = await Talents.CreateTalentAsync(
            new TalentDefinition("Mind meld", null, [vulcan.EntryId, human.EntryId, vulcan.EntryId], [pilot.EntryId],
                [[logic.TalentId], [calm.TalentId, focus.TalentId]]),
            TestContext.Current.CancellationToken);

        Assert.Equivalent(
            new
            {
                SpeciesIds = new[] { vulcan.EntryId, human.EntryId },
                CharacterTypeIds = new[] { pilot.EntryId },
                PrerequisiteGroups = new[] { new[] { logic.TalentId }, new[] { calm.TalentId, focus.TalentId } }
            },
            result.Value,
            strict: false);
    }

    [Fact]
    public async Task UnknownSpeciesIsRejected()
    {
        var result = await Talents.CreateTalentAsync(new TalentDefinition("Mind meld", null, [Guid.NewGuid()], [], []),
            TestContext.Current.CancellationToken);

        Assert.Equal(CatalogOutcome.UnknownSpecies, result.Outcome);
    }

    [Fact]
    public async Task CharacterTypeIsNotASpecies()
    {
        var pilot = await CreateEntryAsync(CharacterCategoryList.CharacterType, "Pilot");

        var result = await Talents.CreateTalentAsync(new TalentDefinition("Mind meld", null, [pilot.EntryId], [], []),
            TestContext.Current.CancellationToken);

        Assert.Equal(CatalogOutcome.UnknownSpecies, result.Outcome);
    }

    [Fact]
    public async Task SpeciesIsNotACharacterType()
    {
        var vulcan = await CreateEntryAsync(CharacterCategoryList.Species, "Vulcan");

        var result = await Talents.CreateTalentAsync(new TalentDefinition("Mind meld", null, [], [vulcan.EntryId], []),
            TestContext.Current.CancellationToken);

        Assert.Equal(CatalogOutcome.UnknownCharacterType, result.Outcome);
    }

    [Fact]
    public async Task ArchivedSpeciesAndCharacterTypesMayBeRequired()
    {
        var vulcan = await CreateEntryAsync(CharacterCategoryList.Species, "Vulcan");
        var pilot = await CreateEntryAsync(CharacterCategoryList.CharacterType, "Pilot");
        await Categories.ArchiveEntryAsync(CharacterCategoryList.Species, vulcan.EntryId, TestContext.Current.CancellationToken);
        await Categories.ArchiveEntryAsync(CharacterCategoryList.CharacterType, pilot.EntryId, TestContext.Current.CancellationToken);

        var result = await Talents.CreateTalentAsync(new TalentDefinition("Mind meld", null, [vulcan.EntryId], [pilot.EntryId], []),
            TestContext.Current.CancellationToken);

        Assert.Equal(CatalogOutcome.Succeeded, result.Outcome);
    }

    [Fact]
    public async Task UnknownPrerequisiteTalentIsRejected()
    {
        var result = await Talents.CreateTalentAsync(new TalentDefinition("Mind meld", null, [], [], [[Guid.NewGuid()]]),
            TestContext.Current.CancellationToken);

        Assert.Equal(CatalogOutcome.UnknownPrerequisite, result.Outcome);
    }

    [Fact]
    public async Task SkillIsNotAPrerequisiteTalent()
    {
        var talent = await CreateAsync("Pilot");
        var skill = (await Skills.CreateSkillAsync(new SkillDefinition("Flying", null, 1, false, false, [talent.TalentId], [], [], [], []),
            TestContext.Current.CancellationToken)).Value!;

        var result = await Talents.CreateTalentAsync(new TalentDefinition("Ace", null, [], [], [[skill.SkillId]]),
            TestContext.Current.CancellationToken);

        Assert.Equal(CatalogOutcome.UnknownPrerequisite, result.Outcome);
    }

    [Theory]
    [InlineData(true, CatalogOutcome.EmptyPrerequisiteGroup)]
    [InlineData(false, CatalogOutcome.DuplicatePrerequisite)]
    public async Task MalformedGroupsAreRejected(bool empty, CatalogOutcome expected)
    {
        var logic = await CreateAsync("Logic");
        IReadOnlyList<Guid> group = empty ? [] : [logic.TalentId, logic.TalentId];

        var result = await Talents.CreateTalentAsync(new TalentDefinition("Mind meld", null, [], [], [group]),
            TestContext.Current.CancellationToken);

        Assert.Equal(expected, result.Outcome);
    }

    [Fact]
    public async Task TalentCannotRequireItself()
    {
        var logic = await CreateAsync("Logic");

        var result = await UpdateAsync(logic, [[logic.TalentId]]);

        Assert.Equal(CatalogOutcome.SelfPrerequisite, result.Outcome);
    }

    [Fact]
    public async Task IndirectLoopThroughAChoiceIsRejected()
    {
        var first = await CreateAsync("Logic");
        var other = await CreateAsync("Calm");
        var second = await CreateAsync("Focus", [[other.TalentId, first.TalentId]]);
        var third = await CreateAsync("Mind meld", [[second.TalentId]]);

        var result = await UpdateAsync(first, [[third.TalentId]]);

        Assert.Equal(CatalogOutcome.PrerequisiteLoop, result.Outcome);
    }

    [Fact]
    public async Task ChangingOnlyPrerequisitesAddsOneVersion()
    {
        var logic = await CreateAsync("Logic");
        var meld = await CreateAsync("Mind meld");

        var result = await UpdateAsync(meld, [[logic.TalentId]]);

        Assert.Equal(("Mind meld", 2L, logic.TalentId), (result.Value!.Name, result.Value.Version, result.Value.PrerequisiteGroups[0][0]));
    }

    [Fact]
    public async Task ChangingNameAndPrerequisitesTogetherIsOneEdit()
    {
        var vulcan = await CreateEntryAsync(CharacterCategoryList.Species, "Vulcan");
        var meld = await CreateAsync("Mind meld");

        var result = await Talents.UpdateTalentAsync(meld.TalentId, meld.Version,
            new TalentDefinition("Mind link", null, [vulcan.EntryId], [], []), TestContext.Current.CancellationToken);

        Assert.Equivalent(
            new { Name = "Mind link", SpeciesIds = new[] { vulcan.EntryId }, Version = 3L },
            result.Value,
            strict: false);
    }

    [Fact]
    public async Task UnchangedEditKeepsTheVersion()
    {
        var logic = await CreateAsync("Logic");
        var meld = await CreateAsync("Mind meld", [[logic.TalentId]]);

        var result = await UpdateAsync(meld, [[logic.TalentId]]);

        Assert.Equal(1, result.Value!.Version);
    }

    [Fact]
    public async Task ParallelEditsThatWouldCloseALoopLetOnlyOneSucceed()
    {
        var first = await CreateAsync("Logic");
        var second = await CreateAsync("Focus");
        using var overlap = new Barrier(2);
        factory.Clock.ReadBarrier = overlap;

        var results = await Task.WhenAll(
            Task.Run(() => UpdateAsync(first, [[second.TalentId]])),
            Task.Run(() => UpdateAsync(second, [[first.TalentId]])));
        factory.Clock.ReadBarrier = null;

        Assert.Equal([CatalogOutcome.Succeeded, CatalogOutcome.ConcurrentChange], results.Select(result => result.Outcome).Order());
    }

    [Fact]
    public async Task TalentAndSkillPrerequisiteEditsDoNotBlockEachOther()
    {
        var first = await CreateAsync("Logic");
        var second = await CreateAsync("Focus");
        var flying = (await Skills.CreateSkillAsync(new SkillDefinition("Flying", null, 1, false, false, [first.TalentId], [], [], [], []),
            TestContext.Current.CancellationToken)).Value!;
        var aces = (await Skills.CreateSkillAsync(new SkillDefinition("Aces", null, 1, false, false, [first.TalentId], [], [], [], []),
            TestContext.Current.CancellationToken)).Value!;
        using var overlap = new Barrier(2);
        factory.Clock.ReadBarrier = overlap;

        var results = await Task.WhenAll(
            Task.Run(async () => (await UpdateAsync(first, [[second.TalentId]])).Outcome),
            Task.Run(async () => (await Skills.UpdateSkillAsync(aces.SkillId, aces.Version,
                new SkillDefinition("Aces", null, 1, false, false, [first.TalentId], [], [], [], [[flying.SkillId]]),
                TestContext.Current.CancellationToken)).Outcome));
        factory.Clock.ReadBarrier = null;

        Assert.Equal([CatalogOutcome.Succeeded, CatalogOutcome.Succeeded], results);
    }

    private Task<CatalogResult<TalentSummary>> UpdateAsync(TalentSummary talent, IReadOnlyList<IReadOnlyList<Guid>> groups) =>
        Talents.UpdateTalentAsync(talent.TalentId, talent.Version,
            new TalentDefinition(talent.Name, talent.Description, talent.SpeciesIds, talent.CharacterTypeIds, groups),
            TestContext.Current.CancellationToken);

    private async Task<TalentSummary> CreateAsync(string name, IReadOnlyList<IReadOnlyList<Guid>>? groups = null) =>
        (await Talents.CreateTalentAsync(new TalentDefinition(name, null, [], [], groups ?? []),
            TestContext.Current.CancellationToken)).Value!;

    private async Task<CharacterCategorySummary> CreateEntryAsync(CharacterCategoryList list, string name) =>
        (await Categories.CreateEntryAsync(list, new CharacterCategoryDefinition(name, null, null),
            TestContext.Current.CancellationToken)).Value!;
}
