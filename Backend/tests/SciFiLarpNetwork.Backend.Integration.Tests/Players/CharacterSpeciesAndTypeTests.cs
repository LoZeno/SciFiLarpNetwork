using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.CharacterCategories;
using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Application.Skills;
using SciFiLarpNetwork.Backend.Domain.CharacterCategories;
using SciFiLarpNetwork.Backend.Domain.CharacterSkills;
using SciFiLarpNetwork.Backend.Domain.Events.CharacterEvents;
using SciFiLarpNetwork.Backend.Domain.Players;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Players;

[Collection("Backend database integration")]
public sealed class CharacterSpeciesAndTypeTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private const CharacterCategoryList Species = CharacterCategoryList.Species;
    private const CharacterCategoryList CharacterType = CharacterCategoryList.CharacterType;

    private IPlayerService Players => factory.Services.GetRequiredService<IPlayerService>();

    private ICharacterService Characters => factory.Services.GetRequiredService<ICharacterService>();

    private ICharacterSkillService CharacterSkills => factory.Services.GetRequiredService<ICharacterSkillService>();

    private ICharacterCategoryService Categories => factory.Services.GetRequiredService<ICharacterCategoryService>();

    private ITalentService Talents => factory.Services.GetRequiredService<ITalentService>();

    private ISkillService Skills => factory.Services.GetRequiredService<ISkillService>();

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task NewNamesCreateEntriesWithNoLimitAndNoBaselineTalent()
    {
        var character = await CreateCharacterAsync(species: " Vulcan ", characterType: "Pilot");

        Assert.Equivalent(
            new
            {
                Species = new CharacterCategorySummary(character.Species!.EntryId, Species, "Vulcan", null, null, null, false, false, 1),
                CharacterType = new CharacterCategorySummary(character.CharacterType!.EntryId, CharacterType, "Pilot", null, null, null,
                    false, false, 1)
            },
            new
            {
                Species = (await Categories.GetEntriesAsync(Species, false, TestContext.Current.CancellationToken)).Single(),
                CharacterType = (await Categories.GetEntriesAsync(CharacterType, false, TestContext.Current.CancellationToken)).Single()
            },
            strict: true);
    }

    [Fact]
    public async Task ExistingEntryIsUsedIgnoringCase()
    {
        var vulcan = await CreateEntryAsync(Species, "Vulcan");

        var character = await CreateCharacterAsync(species: "VULCAN");

        Assert.Equal(new CharacterCategoryReference(vulcan.EntryId, "Vulcan", false), character.Species);
    }

    [Theory]
    [InlineData(CharacterCategoryList.Species, RosterOutcome.SpeciesArchived)]
    [InlineData(CharacterCategoryList.CharacterType, RosterOutcome.CharacterTypeArchived)]
    public async Task ArchivedEntryCannotBePicked(CharacterCategoryList list, RosterOutcome expected)
    {
        var entry = await CreateEntryAsync(list, "Vulcan");
        await Categories.ArchiveEntryAsync(list, entry.EntryId, TestContext.Current.CancellationToken);
        var player = await CreatePlayerAsync();

        var result = await Characters.CreateCharacterAsync(player.PlayerId,
            CharacterDefinitions.Named("Kira") with
            {
                Species = list == Species ? "Vulcan" : null,
                CharacterType = list == CharacterType ? "Vulcan" : null
            },
            TestContext.Current.CancellationToken);

        Assert.Equal(expected, result.Outcome);
    }

    [Fact]
    public async Task SpeciesArchivedBeforeTheCharacterSaveCommitsRejectsTheSave()
    {
        var vulcan = await CreateEntryAsync(Species, "Vulcan");
        var character = await CreateCharacterAsync(species: "Human");
        factory.NextCommit.ArmBeforeSaveOf<CharacterSpeciesChanged>(
            () => Categories.ArchiveEntryAsync(Species, vulcan.EntryId, CancellationToken.None));

        var result = await Characters.UpdateCharacterAsync(character.CharacterId, character.Version,
            CharacterDefinitions.From(character) with { Species = "Vulcan" }, TestContext.Current.CancellationToken);

        Assert.Equal(
            (RosterOutcome.ConcurrentChange, "Human"),
            (result.Outcome, (await ReloadAsync(character)).Species!.Name));
    }

    [Fact]
    public async Task CharactersCreatedTogetherWithTheSameNewSpeciesShareOneEntry()
    {
        var first = await CreatePlayerAsync();
        var second = await CreatePlayerAsync();
        using var overlap = new Barrier(2);
        factory.Clock.FirstReadBarrier = overlap;

        var created = await Task.WhenAll(
            Task.Run(() => Characters.CreateCharacterAsync(first.PlayerId,
                CharacterDefinitions.Named("Kira") with { Species = "Vulcan" }, TestContext.Current.CancellationToken)),
            Task.Run(() => Characters.CreateCharacterAsync(second.PlayerId,
                CharacterDefinitions.Named("Odo") with { Species = "VULCAN" }, TestContext.Current.CancellationToken)));
        var entries = await Categories.GetEntriesAsync(Species, true, TestContext.Current.CancellationToken);

        Assert.Equal(
            (RosterOutcome.Succeeded, RosterOutcome.Succeeded, entries.Single().EntryId, entries.Single().EntryId),
            (created[0].Outcome, created[1].Outcome, created[0].Value!.Species!.EntryId, created[1].Value!.Species!.EntryId));
    }

    [Fact]
    public async Task CharactersUpdatedTogetherWithTheSameNewSpeciesLetOneSaveAndReportTheOther()
    {
        var kira = await CreateCharacterAsync();
        var odo = await CreateCharacterAsync();
        using var overlap = new Barrier(2);
        factory.Clock.FirstReadBarrier = overlap;

        var outcomes = await Task.WhenAll(
            Task.Run(async () => (await Characters.UpdateCharacterAsync(kira.CharacterId, kira.Version,
                CharacterDefinitions.From(kira) with { Species = "Vulcan" }, TestContext.Current.CancellationToken)).Outcome),
            Task.Run(async () => (await Characters.UpdateCharacterAsync(odo.CharacterId, odo.Version,
                CharacterDefinitions.From(odo) with { Species = "VULCAN" }, TestContext.Current.CancellationToken)).Outcome));

        Assert.Equal(
            ($"{RosterOutcome.Succeeded},{RosterOutcome.ConcurrentChange}", 1),
            (string.Join(',', outcomes.Order()), (await Categories.GetEntriesAsync(Species, true, TestContext.Current.CancellationToken)).Count));
    }

    [Fact]
    public async Task CurrentEntryArchivedLaterIsKept()
    {
        var character = await CreateCharacterAsync(species: "Vulcan");
        await Categories.ArchiveEntryAsync(Species, character.Species!.EntryId, TestContext.Current.CancellationToken);

        var result = await Characters.UpdateCharacterAsync(character.CharacterId, character.Version,
            CharacterDefinitions.From(character) with { Species = "vulcan", Title = "Captain" }, TestContext.Current.CancellationToken);

        Assert.Equal(
            (RosterOutcome.Succeeded, new CharacterCategoryReference(character.Species.EntryId, "Vulcan", true)),
            (result.Outcome, result.Value!.Species));
    }

    [Theory]
    [InlineData(CharacterCategoryList.Species)]
    [InlineData(CharacterCategoryList.CharacterType)]
    public async Task ShownEntryRenamedMeanwhileIsKept(CharacterCategoryList list)
    {
        var character = await CreateCharacterAsync(species: "Humn", characterType: "Humn");
        var shown = list == Species ? character.Species! : character.CharacterType!;
        var entry = (await Categories.GetEntriesAsync(list, false, TestContext.Current.CancellationToken)).Single();
        await Categories.UpdateEntryAsync(list, entry.EntryId, entry.Version, new CharacterCategoryDefinition("Human", null, null),
            TestContext.Current.CancellationToken);

        var result = await Characters.UpdateCharacterAsync(character.CharacterId, character.Version,
            CharacterDefinitions.From(character) with
            {
                Title = "Captain",
                SpeciesEntryId = character.Species!.EntryId,
                CharacterTypeEntryId = character.CharacterType!.EntryId
            },
            TestContext.Current.CancellationToken);

        Assert.Equal(
            (new CharacterCategoryReference(shown.EntryId, "Human", false), 1),
            (list == Species ? result.Value!.Species : result.Value!.CharacterType,
                (await Categories.GetEntriesAsync(list, true, TestContext.Current.CancellationToken)).Count));
    }

    [Fact]
    public async Task BlankNameClearsTheEntry()
    {
        var character = await CreateCharacterAsync(species: "Vulcan", characterType: "Pilot");

        var result = await Characters.UpdateCharacterAsync(character.CharacterId, character.Version,
            CharacterDefinitions.From(character) with { Species = " ", CharacterType = null }, TestContext.Current.CancellationToken);

        Assert.Equal((null, null), (result.Value!.Species, result.Value.CharacterType));
    }

    [Fact]
    public async Task PickedEntryGivesItsBaselineTalentOutsideTheLimit()
    {
        var empath = await CreateTalentAsync("Empath");
        await CreateEntryAsync(Species, "Vulcan", talentLimit: 0, baselineTalentId: empath.TalentId);

        var character = await CreateCharacterAsync(species: "Vulcan");

        Assert.Equivalent(
            new
            {
                TalentLimit = (int?)0,
                CountedTalents = 0,
                Talents = new[] { new CharacterTalentSummary(empath.TalentId, "Empath", false, false, true) },
                BaselineTalents = new[] { new CharacterBaselineSummary(Species, "Vulcan", empath.TalentId, "Empath", empath.TalentId, "Empath") }
            },
            await SkillsOfAsync(character),
            strict: false);
    }

    [Fact]
    public async Task BaselineTalentIsKeptAfterTheEntryChangesUntilUpdated()
    {
        var empath = await CreateTalentAsync("Empath");
        var logic = await CreateTalentAsync("Logic");
        var vulcan = await CreateEntryAsync(Species, "Vulcan", baselineTalentId: empath.TalentId);
        var character = await CreateCharacterAsync(species: "Vulcan");
        await Categories.UpdateEntryAsync(Species, vulcan.EntryId, vulcan.Version,
            new CharacterCategoryDefinition("Vulcan", null, logic.TalentId), TestContext.Current.CancellationToken);

        var before = await SkillsOfAsync(character);
        var updated = await CharacterSkills.SaveCharacterSkillsAsync(character.CharacterId, before.Version,
            new CharacterSkillsDefinition([], [], UpdateBaselineTalents: true), TestContext.Current.CancellationToken);

        Assert.Equivalent(
            new
            {
                Before = new
                {
                    HasOutOfDateBaselineTalents = true,
                    Talents = new[] { new CharacterTalentSummary(empath.TalentId, "Empath", false, false, true) }
                },
                After = new
                {
                    HasOutOfDateBaselineTalents = false,
                    Talents = new[] { new CharacterTalentSummary(logic.TalentId, "Logic", false, false, true) },
                    Version = before.Version + 1
                }
            },
            new { Before = before, After = updated.Value },
            strict: false);
    }

    [Fact]
    public async Task SavingPickedTalentsInTheShownOrderChangesNothing()
    {
        var logic = await CreateTalentAsync("Logic");
        var empath = await CreateTalentAsync("Empath");
        var vulcan = await CreateEntryAsync(Species, "Vulcan");
        var character = await CreateCharacterAsync(species: "Vulcan");
        await SaveSkillsAsync(character, [logic.TalentId, empath.TalentId], []);
        await Categories.UpdateEntryAsync(Species, vulcan.EntryId, vulcan.Version,
            new CharacterCategoryDefinition("Vulcan", null, empath.TalentId), TestContext.Current.CancellationToken);
        var updated = await CharacterSkills.SaveCharacterSkillsAsync(character.CharacterId, (await SkillsOfAsync(character)).Version,
            new CharacterSkillsDefinition([logic.TalentId, empath.TalentId], [], UpdateBaselineTalents: true),
            TestContext.Current.CancellationToken);
        var shownPicks = updated.Value!.Talents.Where(talent => talent.IsPicked).Select(talent => talent.TalentId).ToArray();

        var saved = await CharacterSkills.SaveCharacterSkillsAsync(character.CharacterId, updated.Value.Version,
            new CharacterSkillsDefinition(shownPicks, []), TestContext.Current.CancellationToken);

        Assert.Equal(updated.Value.Version, saved.Value!.Version);
    }

    [Fact]
    public async Task NewPicksFollowTheTalentsAlreadyPicked()
    {
        var logic = await CreateTalentAsync("Logic");
        var focus = await CreateTalentAsync("Focus");
        var calm = await CreateTalentAsync("Calm");
        var character = await CreateCharacterAsync();
        await SaveSkillsAsync(character, [logic.TalentId, focus.TalentId], []);

        var result = await SaveSkillsAsync(character, [calm.TalentId, focus.TalentId, logic.TalentId], []);

        Assert.Equal(
            [logic.TalentId, focus.TalentId, calm.TalentId],
            result.Value!.Talents.Select(talent => talent.TalentId));
    }

    [Fact]
    public async Task EntryThatStopsGivingABaselineTalentShowsAnOutOfDateRow()
    {
        var empath = await CreateTalentAsync("Empath");
        var vulcan = await CreateEntryAsync(Species, "Vulcan", baselineTalentId: empath.TalentId);
        var character = await CreateCharacterAsync(species: "Vulcan");
        await Categories.UpdateEntryAsync(Species, vulcan.EntryId, vulcan.Version,
            new CharacterCategoryDefinition("Vulcan", null, null), TestContext.Current.CancellationToken);

        Assert.Equal(
            [new CharacterBaselineSummary(Species, "Vulcan", empath.TalentId, "Empath", null, null)],
            (await SkillsOfAsync(character)).BaselineTalents);
    }

    [Fact]
    public async Task UpdatingBaselineTalentsIsRefusedWhileASkillIsBoughtThroughTheOldOne()
    {
        var empath = await CreateTalentAsync("Empath");
        var vulcan = await CreateEntryAsync(Species, "Vulcan", baselineTalentId: empath.TalentId);
        var sensing = await CreateSkillAsync("Sensing", [empath.TalentId]);
        var character = await CreateCharacterAsync(species: "Vulcan");
        await SaveSkillsAsync(character, [], [new SkillPurchase(sensing.SkillId, empath.TalentId, 1, null)]);
        await Categories.UpdateEntryAsync(Species, vulcan.EntryId, vulcan.Version,
            new CharacterCategoryDefinition("Vulcan", null, null), TestContext.Current.CancellationToken);

        var current = await SkillsOfAsync(character);
        var result = await CharacterSkills.SaveCharacterSkillsAsync(character.CharacterId, current.Version,
            new CharacterSkillsDefinition([], [new SkillPurchase(sensing.SkillId, empath.TalentId, 1, null)], UpdateBaselineTalents: true),
            TestContext.Current.CancellationToken);

        Assert.Equivalent((RosterOutcome.BaselineTalentInUse, (IReadOnlyList<string>?)["Sensing"]), (result.Outcome, result.AffectedNames));
    }

    [Fact]
    public async Task ChangingSpeciesIsRefusedWhileASkillIsBoughtThroughItsBaselineTalent()
    {
        var empath = await CreateTalentAsync("Empath");
        await CreateEntryAsync(Species, "Vulcan", baselineTalentId: empath.TalentId);
        var sensing = await CreateSkillAsync("Sensing", [empath.TalentId]);
        var character = await CreateCharacterAsync(species: "Vulcan");
        await SaveSkillsAsync(character, [], [new SkillPurchase(sensing.SkillId, empath.TalentId, 1, null)]);
        character = await ReloadAsync(character);

        var result = await Characters.UpdateCharacterAsync(character.CharacterId, character.Version,
            CharacterDefinitions.From(character) with { Species = "Human" }, TestContext.Current.CancellationToken);

        Assert.Equivalent(
            (RosterOutcome.BaselineTalentInUse, (IReadOnlyList<string>?)["Sensing"], 0),
            (result.Outcome, result.AffectedNames,
                (await Categories.GetEntriesAsync(Species, true, TestContext.Current.CancellationToken)).Count(e => e.Name == "Human")));
    }

    [Fact]
    public async Task ChangingSpeciesIsRefusedWhileAPickedTalentRequiresIt()
    {
        var vulcan = await CreateEntryAsync(Species, "Vulcan");
        var meld = await CreateTalentAsync("Mind meld", speciesIds: [vulcan.EntryId]);
        var character = await CreateCharacterAsync(species: "Vulcan");
        await SaveSkillsAsync(character, [meld.TalentId], []);
        character = await ReloadAsync(character);

        var result = await Characters.UpdateCharacterAsync(character.CharacterId, character.Version,
            CharacterDefinitions.From(character) with { Species = null }, TestContext.Current.CancellationToken);

        Assert.Equivalent((RosterOutcome.TalentPrerequisitesLost, (IReadOnlyList<string>?)["Mind meld"]), (result.Outcome, result.AffectedNames));
    }

    [Fact]
    public async Task TalentWhosePrerequisitesAreNotMetCannotBePicked()
    {
        var vulcan = await CreateEntryAsync(Species, "Vulcan");
        var logic = await CreateTalentAsync("Logic");
        var meld = await CreateTalentAsync("Mind meld", speciesIds: [vulcan.EntryId], groups: [[logic.TalentId]]);
        var character = await CreateCharacterAsync(species: "Vulcan");

        var result = await SaveSkillsAsync(character, [meld.TalentId], []);

        Assert.Equivalent((RosterOutcome.TalentPrerequisitesNotMet, (IReadOnlyList<string>?)["Mind meld"]), (result.Outcome, result.AffectedNames));
    }

    [Fact]
    public async Task BaselineTalentMeetsATalentPrerequisite()
    {
        var logic = await CreateTalentAsync("Logic");
        await CreateEntryAsync(Species, "Vulcan", baselineTalentId: logic.TalentId);
        var meld = await CreateTalentAsync("Mind meld", groups: [[logic.TalentId]]);
        var character = await CreateCharacterAsync(species: "Vulcan");

        var result = await SaveSkillsAsync(character, [meld.TalentId], []);

        Assert.Equal(RosterOutcome.Succeeded, result.Outcome);
    }

    [Fact]
    public async Task TalentNeededByAnotherPickedTalentCannotBeRemoved()
    {
        var logic = await CreateTalentAsync("Logic");
        var meld = await CreateTalentAsync("Mind meld", groups: [[logic.TalentId]]);
        var character = await CreateCharacterAsync();
        await SaveSkillsAsync(character, [logic.TalentId, meld.TalentId], []);

        var result = await SaveSkillsAsync(await ReloadAsync(character), [meld.TalentId], []);

        Assert.Equivalent((RosterOutcome.RequiredByOtherTalents, (IReadOnlyList<string>?)["Mind meld"]), (result.Outcome, result.AffectedNames));
    }

    [Fact]
    public async Task CharacterTypeLimitReplacesTheSpeciesLimit()
    {
        await CreateEntryAsync(Species, "Vulcan", talentLimit: 1);
        await CreateEntryAsync(CharacterType, "Pilot", talentLimit: 2);
        var first = await CreateTalentAsync("Logic");
        var second = await CreateTalentAsync("Focus");
        var character = await CreateCharacterAsync(species: "Vulcan", characterType: "Pilot");

        var result = await SaveSkillsAsync(character, [first.TalentId, second.TalentId], []);

        Assert.Equal((RosterOutcome.Succeeded, (int?)2), (result.Outcome, result.Value!.TalentLimit));
    }

    [Fact]
    public async Task PickingPastTheLimitIsRefusedNamingTheNewTalents()
    {
        await CreateEntryAsync(Species, "Vulcan", talentLimit: 1);
        var first = await CreateTalentAsync("Logic");
        var second = await CreateTalentAsync("Focus");
        var character = await CreateCharacterAsync(species: "Vulcan");

        var result = await SaveSkillsAsync(character, [first.TalentId, second.TalentId], []);

        Assert.Equivalent((RosterOutcome.TalentLimitExceeded, (IReadOnlyList<string>?)["Focus", "Logic"]), (result.Outcome, result.AffectedNames));
    }

    [Fact]
    public async Task ExtraTalentSkillRaisesTheLimit()
    {
        await CreateEntryAsync(Species, "Vulcan", talentLimit: 1);
        var first = await CreateTalentAsync("Logic");
        var second = await CreateTalentAsync("Focus");
        var training = await CreateSkillAsync("Training", [first.TalentId], [GameFlag.GivesExtraTalent]);
        var character = await CreateCharacterAsync(species: "Vulcan");
        await SaveSkillsAsync(character, [first.TalentId], [new SkillPurchase(training.SkillId, first.TalentId, 1, null)]);

        var result = await SaveSkillsAsync(await ReloadAsync(character), [first.TalentId, second.TalentId],
            [new SkillPurchase(training.SkillId, first.TalentId, 1, null)]);

        Assert.Equivalent(
            new { TalentLimit = (int?)1, ExtraTalents = 1, CountedTalents = 2, IsOverTalentLimit = false },
            result.Value,
            strict: false);
    }

    [Fact]
    public async Task LosingAnExtraTalentWhileOverTheLimitIsRefusedNamingTheSkill()
    {
        await CreateEntryAsync(Species, "Vulcan", talentLimit: 1);
        var first = await CreateTalentAsync("Logic");
        var second = await CreateTalentAsync("Focus");
        var training = await CreateSkillAsync("Training", [first.TalentId], [GameFlag.GivesExtraTalent]);
        var character = await CreateCharacterAsync(species: "Vulcan");
        await SaveSkillsAsync(character, [first.TalentId, second.TalentId], [new SkillPurchase(training.SkillId, first.TalentId, 1, null)]);

        var result = await SaveSkillsAsync(await ReloadAsync(character), [first.TalentId, second.TalentId], []);

        Assert.Equivalent((RosterOutcome.TalentLimitExceeded, (IReadOnlyList<string>?)["Training"]), (result.Outcome, result.AffectedNames));
    }

    [Fact]
    public async Task LoweredLimitKeepsTheTalentsAndOnlyBlocksNewPicks()
    {
        var vulcan = await CreateEntryAsync(Species, "Vulcan", talentLimit: 2);
        var first = await CreateTalentAsync("Logic");
        var second = await CreateTalentAsync("Focus");
        var third = await CreateTalentAsync("Calm");
        var character = await CreateCharacterAsync(species: "Vulcan");
        await SaveSkillsAsync(character, [first.TalentId, second.TalentId], []);
        await Categories.UpdateEntryAsync(Species, vulcan.EntryId, vulcan.Version, new CharacterCategoryDefinition("Vulcan", 1, null),
            TestContext.Current.CancellationToken);
        character = await ReloadAsync(character);

        var outcomes = new[]
        {
            (await SaveSkillsAsync(character, [second.TalentId, third.TalentId], [])).Outcome,
            (await SaveSkillsAsync(character, [first.TalentId], [])).Outcome
        };

        Assert.Equal([RosterOutcome.TalentLimitExceeded, RosterOutcome.Succeeded], outcomes);
    }

    [Fact]
    public async Task SummaryReportsACharacterOverItsLimit()
    {
        var vulcan = await CreateEntryAsync(Species, "Vulcan", talentLimit: 2);
        var first = await CreateTalentAsync("Logic");
        var second = await CreateTalentAsync("Focus");
        var character = await CreateCharacterAsync(species: "Vulcan");
        await SaveSkillsAsync(character, [first.TalentId, second.TalentId], []);
        await Categories.UpdateEntryAsync(Species, vulcan.EntryId, vulcan.Version, new CharacterCategoryDefinition("Vulcan", 1, null),
            TestContext.Current.CancellationToken);

        Assert.True((await SkillsOfAsync(character)).IsOverTalentLimit);
    }

    private async Task<CharacterSkillsResult> SaveSkillsAsync(
        CharacterSummary character,
        IReadOnlyList<Guid> talentIds,
        IReadOnlyList<SkillPurchase> purchases)
    {
        var current = await SkillsOfAsync(character);
        return await CharacterSkills.SaveCharacterSkillsAsync(character.CharacterId, current.Version,
            new CharacterSkillsDefinition(talentIds, purchases), TestContext.Current.CancellationToken);
    }

    private async Task<CharacterSkillsSummary> SkillsOfAsync(CharacterSummary character) =>
        (await CharacterSkills.GetCharacterSkillsAsync(character.CharacterId, TestContext.Current.CancellationToken))!;

    private async Task<CharacterSummary> ReloadAsync(CharacterSummary character) =>
        (await Characters.GetCharacterAsync(character.CharacterId, TestContext.Current.CancellationToken))!;

    private async Task<CharacterSummary> CreateCharacterAsync(string? species = null, string? characterType = null)
    {
        var player = await CreatePlayerAsync();
        var result = await Characters.CreateCharacterAsync(player.PlayerId,
            CharacterDefinitions.Named("Kira") with { ExperiencePoints = 100, Species = species, CharacterType = characterType },
            TestContext.Current.CancellationToken);
        return result.Value ?? throw new InvalidOperationException(result.Outcome.ToString());
    }

    private async Task<PlayerSummary> CreatePlayerAsync() =>
        (await Players.CreatePlayerAsync(new PlayerDefinition("Ann", null, null, null, PlayerType.Player),
            TestContext.Current.CancellationToken)).Value!;

    private async Task<CharacterCategorySummary> CreateEntryAsync(
        CharacterCategoryList list,
        string name,
        int? talentLimit = null,
        Guid? baselineTalentId = null) =>
        (await Categories.CreateEntryAsync(list, new CharacterCategoryDefinition(name, talentLimit, baselineTalentId),
            TestContext.Current.CancellationToken)).Value!;

    private async Task<TalentSummary> CreateTalentAsync(
        string name,
        IReadOnlyList<Guid>? speciesIds = null,
        IReadOnlyList<IReadOnlyList<Guid>>? groups = null) =>
        (await Talents.CreateTalentAsync(new TalentDefinition(name, null, speciesIds ?? [], [], groups ?? []),
            TestContext.Current.CancellationToken)).Value!;

    private async Task<SkillSummary> CreateSkillAsync(string name, IReadOnlyList<Guid> talentIds, IReadOnlyList<GameFlag>? flags = null) =>
        (await Skills.CreateSkillAsync(new SkillDefinition(name, null, 1, false, false, talentIds, flags ?? [], [], [], []),
            TestContext.Current.CancellationToken)).Value!;
}
