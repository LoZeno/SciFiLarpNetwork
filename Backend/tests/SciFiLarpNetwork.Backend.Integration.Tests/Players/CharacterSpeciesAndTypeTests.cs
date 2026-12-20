using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.CharacterCategories;
using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Application.Players.Refusals;
using SciFiLarpNetwork.Backend.Application.Skills;
using SciFiLarpNetwork.Backend.Domain.CharacterCategories;
using SciFiLarpNetwork.Backend.Domain.CharacterSkills;
using SciFiLarpNetwork.Backend.Domain.Events.CharacterEvents;
using SciFiLarpNetwork.Backend.Domain.Players;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Players;

[Collection("Players database")]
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
    public async Task NewNamesCreateEntriesWithNoBaselinesAndNoLimit()
    {
        var character = await CreateCharacterAsync(species: " Vulcan ", characterType: "Pilot");

        Assert.Equivalent(
            new
            {
                Species = new CharacterCategorySummary(character.Species!.EntryId, Species, "Vulcan", null, null, null, false, [],
                    false, 1),
                CharacterType = new CharacterCategorySummary(character.CharacterType!.EntryId, CharacterType, "Pilot", null, null, null,
                    false, [], false, 1)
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
        var created = await factory.Clock.RaceAsync(
            () => Characters.CreateCharacterAsync(first.PlayerId,
                CharacterDefinitions.Named("Kira") with { Species = "Vulcan" }, TestContext.Current.CancellationToken),
            () => Characters.CreateCharacterAsync(second.PlayerId,
                CharacterDefinitions.Named("Odo") with { Species = "VULCAN" }, TestContext.Current.CancellationToken));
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
        RosterOutcome? odoOutcome = null;
        factory.NextCommit.ArmBeforeSaveOf<CharacterSpeciesChanged>(async () =>
            odoOutcome = (await Characters.UpdateCharacterAsync(odo.CharacterId, odo.Version,
                CharacterDefinitions.From(odo) with { Species = "VULCAN" }, CancellationToken.None)).Outcome);

        var kiraResult = await Characters.UpdateCharacterAsync(kira.CharacterId, kira.Version,
            CharacterDefinitions.From(kira) with { Species = "Vulcan" }, TestContext.Current.CancellationToken);

        Assert.Equal(
            (RosterOutcome.ConcurrentChange, RosterOutcome.Succeeded, 1),
            (kiraResult.Outcome, odoOutcome, (await Categories.GetEntriesAsync(Species, true, TestContext.Current.CancellationToken)).Count));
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
        await Categories.UpdateEntryAsync(list, entry.EntryId, entry.Version, CharacterCategoryDefinition.Named("Human"),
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

    [Theory]
    [InlineData(CharacterCategoryList.Species)]
    [InlineData(CharacterCategoryList.CharacterType)]
    public async Task ShownEntrySentWithAnotherEntrysNamePicksThatEntry(CharacterCategoryList list)
    {
        var character = await CreateCharacterAsync(species: "Vulcan", characterType: "Vulcan");
        var other = await CreateEntryAsync(list, "Klingon");

        var result = await UpdateNamingAsync(character, list, "Klingon");

        Assert.Equal(new CharacterCategoryReference(other.EntryId, "Klingon", false),
            list == Species ? result.Value!.Species : result.Value!.CharacterType);
    }

    [Theory]
    [InlineData(CharacterCategoryList.Species)]
    [InlineData(CharacterCategoryList.CharacterType)]
    public async Task ShownEntrySentWithANameItNeverHadCreatesThatEntry(CharacterCategoryList list)
    {
        var character = await CreateCharacterAsync(species: "Vulcan", characterType: "Vulcan");

        var result = await UpdateNamingAsync(character, list, "Romulan");

        Assert.Equal(("Romulan", 2),
            ((list == Species ? result.Value!.Species : result.Value!.CharacterType)!.Name,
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
    public async Task PickedCharacterTypeGivesItsBaselineTalentOutsideTheLimit()
    {
        var empath = await CreateTalentAsync("Empath");
        await CreateEntryAsync(CharacterType, "Counselor", talentLimit: 0, baselineTalentId: empath.TalentId);

        var character = await CreateCharacterAsync(characterType: "Counselor");

        Assert.Equivalent(
            new
            {
                TalentLimit = (int?)0,
                CountedTalents = 0,
                Talents = new[] { new CharacterTalentSummary(empath.TalentId, "Empath", false, false, true) },
                Baselines = new[]
                {
                    new CharacterBaselineSummary(CharacterType, "Counselor", empath.TalentId, "Empath", empath.TalentId, "Empath", [], [])
                }
            },
            await SkillsOfAsync(character),
            strict: false);
    }

    [Fact]
    public async Task PickedSpeciesGivesItsBaselineSkillsFree()
    {
        var logic = await CreateSkillAsync("Logic", [], cost: 10);
        var pinch = await CreateSkillAsync("Nerve pinch", [], cost: 10, isMultiPurchase: true);
        await CreateEntryAsync(Species, "Vulcan", baselineSkills: [new BaselineSkill(pinch.SkillId, 2), new BaselineSkill(logic.SkillId, 1)]);

        var character = await CreateCharacterAsync(species: "Vulcan");

        BaselineSkillSummary[] given =
        [
            new(logic.SkillId, "Logic", 1, false, false),
            new(pinch.SkillId, "Nerve pinch", 2, false, false)
        ];
        Assert.Equivalent(
            new
            {
                FreePoints = 100L,
                TalentLimit = (int?)null,
                Talents = Array.Empty<CharacterTalentSummary>(),
                BaselineSkills = given,
                Baselines = new[] { new CharacterBaselineSummary(Species, "Vulcan", null, null, null, null, given, given) },
                Skills = Array.Empty<CharacterSkillPurchaseSummary>()
            },
            await SkillsOfAsync(character),
            strict: false);
    }

    [Fact]
    public async Task BaselinesAreKeptAfterTheEntriesChangeUntilUpdated()
    {
        var empath = await CreateTalentAsync("Empath");
        var logic = await CreateTalentAsync("Logic");
        var calm = await CreateSkillAsync("Calm", []);
        var focus = await CreateSkillAsync("Focus", []);
        var vulcan = await CreateEntryAsync(Species, "Vulcan", baselineSkills: [new BaselineSkill(calm.SkillId, 1)]);
        var counselor = await CreateEntryAsync(CharacterType, "Counselor", baselineTalentId: empath.TalentId);
        var character = await CreateCharacterAsync(species: "Vulcan", characterType: "Counselor");
        await Categories.UpdateEntryAsync(Species, vulcan.EntryId, vulcan.Version,
            new CharacterCategoryDefinition("Vulcan", null, null, [new BaselineSkill(focus.SkillId, 1)]),
            TestContext.Current.CancellationToken);
        await Categories.UpdateEntryAsync(CharacterType, counselor.EntryId, counselor.Version,
            new CharacterCategoryDefinition("Counselor", null, logic.TalentId, []), TestContext.Current.CancellationToken);

        var before = await SkillsOfAsync(character);
        var updated = await CharacterSkills.SaveCharacterSkillsAsync(character.CharacterId, before.Version,
            new CharacterSkillsDefinition([], [], UpdateBaselines: true), TestContext.Current.CancellationToken);

        Assert.Equivalent(
            new
            {
                Before = new
                {
                    HasOutOfDateBaselines = true,
                    Talents = new[] { new CharacterTalentSummary(empath.TalentId, "Empath", false, false, true) },
                    BaselineSkills = new[] { new BaselineSkillSummary(calm.SkillId, "Calm", 1, false, false) }
                },
                After = new
                {
                    HasOutOfDateBaselines = false,
                    Talents = new[] { new CharacterTalentSummary(logic.TalentId, "Logic", false, false, true) },
                    BaselineSkills = new[] { new BaselineSkillSummary(focus.SkillId, "Focus", 1, false, false) },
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
        var counselor = await CreateEntryAsync(CharacterType, "Counselor");
        var character = await CreateCharacterAsync(characterType: "Counselor");
        await SaveSkillsAsync(character, [logic.TalentId, empath.TalentId], []);
        await Categories.UpdateEntryAsync(CharacterType, counselor.EntryId, counselor.Version,
            new CharacterCategoryDefinition("Counselor", null, empath.TalentId, []), TestContext.Current.CancellationToken);
        var updated = await CharacterSkills.SaveCharacterSkillsAsync(character.CharacterId, (await SkillsOfAsync(character)).Version,
            new CharacterSkillsDefinition([logic.TalentId, empath.TalentId], [], UpdateBaselines: true),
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
    public async Task EntriesThatStopGivingBaselinesShowOutOfDateRows()
    {
        var empath = await CreateTalentAsync("Empath");
        var calm = await CreateSkillAsync("Calm", []);
        var vulcan = await CreateEntryAsync(Species, "Vulcan", baselineSkills: [new BaselineSkill(calm.SkillId, 1)]);
        var counselor = await CreateEntryAsync(CharacterType, "Counselor", baselineTalentId: empath.TalentId);
        var character = await CreateCharacterAsync(species: "Vulcan", characterType: "Counselor");
        await Categories.UpdateEntryAsync(Species, vulcan.EntryId, vulcan.Version, CharacterCategoryDefinition.Named("Vulcan"),
            TestContext.Current.CancellationToken);
        await Categories.UpdateEntryAsync(CharacterType, counselor.EntryId, counselor.Version,
            CharacterCategoryDefinition.Named("Counselor"), TestContext.Current.CancellationToken);

        Assert.Equivalent(
            new[]
            {
                new CharacterBaselineSummary(Species, "Vulcan", null, null, null, null,
                    [new BaselineSkillSummary(calm.SkillId, "Calm", 1, false, false)], []),
                new CharacterBaselineSummary(CharacterType, "Counselor", empath.TalentId, "Empath", null, null, [], [])
            },
            (await SkillsOfAsync(character)).Baselines,
            strict: true);
    }

    [Fact]
    public async Task UpdatingBaselinesIsRefusedWhileASkillIsBoughtThroughTheOldBaselineTalent()
    {
        var empath = await CreateTalentAsync("Empath");
        var counselor = await CreateEntryAsync(CharacterType, "Counselor", baselineTalentId: empath.TalentId);
        var sensing = await CreateSkillAsync("Sensing", [empath.TalentId]);
        var character = await CreateCharacterAsync(characterType: "Counselor");
        await SaveSkillsAsync(character, [], [new SkillPurchase(sensing.SkillId, empath.TalentId, 1, null)]);
        await Categories.UpdateEntryAsync(CharacterType, counselor.EntryId, counselor.Version,
            CharacterCategoryDefinition.Named("Counselor"), TestContext.Current.CancellationToken);

        var current = await SkillsOfAsync(character);
        var result = await CharacterSkills.SaveCharacterSkillsAsync(character.CharacterId, current.Version,
            new CharacterSkillsDefinition([], [new SkillPurchase(sensing.SkillId, empath.TalentId, 1, null)], UpdateBaselines: true),
            TestContext.Current.CancellationToken);

        Assert.Equivalent((RosterOutcome.BaselineTalentInUse, (IReadOnlyList<string>?)["Sensing"]), (result.Outcome, result.AffectedNames));
    }

    [Fact]
    public async Task ChangingCharacterTypeIsRefusedWhileASkillIsBoughtThroughItsBaselineTalent()
    {
        var empath = await CreateTalentAsync("Empath");
        await CreateEntryAsync(CharacterType, "Counselor", baselineTalentId: empath.TalentId);
        var sensing = await CreateSkillAsync("Sensing", [empath.TalentId]);
        var character = await CreateCharacterAsync(characterType: "Counselor");
        await SaveSkillsAsync(character, [], [new SkillPurchase(sensing.SkillId, empath.TalentId, 1, null)]);
        character = await ReloadAsync(character);

        var result = await Characters.UpdateCharacterAsync(character.CharacterId, character.Version,
            CharacterDefinitions.From(character) with { CharacterType = "Pilot" }, TestContext.Current.CancellationToken);

        Assert.Equivalent(
            (RosterOutcome.BaselineTalentInUse, (IReadOnlyList<string>?)["Sensing"], 0),
            (result.Outcome, result.AffectedNames,
                (await Categories.GetEntriesAsync(CharacterType, true, TestContext.Current.CancellationToken)).Count(e => e.Name == "Pilot")));
    }

    [Fact]
    public async Task ChangingSpeciesIsRefusedWhileABoughtSkillNeedsALostBaselineSkill()
    {
        var logic = await CreateTalentAsync("Logic");
        var calm = await CreateSkillAsync("Calm", []);
        var meditation = await CreateSkillAsync("Meditation", [logic.TalentId], prerequisites: [[calm.SkillId]]);
        await CreateEntryAsync(Species, "Vulcan", baselineSkills: [new BaselineSkill(calm.SkillId, 1)]);
        var character = await CreateCharacterAsync(species: "Vulcan");
        await SaveSkillsAsync(character, [logic.TalentId], [new SkillPurchase(meditation.SkillId, logic.TalentId, 1, null)]);
        character = await ReloadAsync(character);

        var result = await Characters.UpdateCharacterAsync(character.CharacterId, character.Version,
            CharacterDefinitions.From(character) with { Species = "Human" }, TestContext.Current.CancellationToken);

        Assert.Equivalent((RosterOutcome.RequiredByOtherSkills, (IReadOnlyList<string>?)["Meditation"]), (result.Outcome, result.AffectedNames));
    }

    [Fact]
    public async Task ChangingSpeciesIsRefusedWhileABoughtSkillWouldBecomeABaselineSkill()
    {
        var logic = await CreateTalentAsync("Logic");
        var calm = await CreateSkillAsync("Calm", [logic.TalentId]);
        await CreateEntryAsync(Species, "Vulcan", baselineSkills: [new BaselineSkill(calm.SkillId, 1)]);
        var character = await CreateCharacterAsync();
        await SaveSkillsAsync(character, [logic.TalentId], [new SkillPurchase(calm.SkillId, logic.TalentId, 1, null)]);
        character = await ReloadAsync(character);

        var result = await Characters.UpdateCharacterAsync(character.CharacterId, character.Version,
            CharacterDefinitions.From(character) with { Species = "Vulcan" }, TestContext.Current.CancellationToken);

        Assert.Equivalent((RosterOutcome.BaselineSkillBought, (IReadOnlyList<string>?)["Calm"]), (result.Outcome, result.AffectedNames));
    }

    [Fact]
    public async Task BuyingABaselineSkillIsRefusedUnlessItIsMultiPurchase()
    {
        var logic = await CreateTalentAsync("Logic");
        var calm = await CreateSkillAsync("Calm", [logic.TalentId]);
        var pinch = await CreateSkillAsync("Nerve pinch", [logic.TalentId], isMultiPurchase: true);
        await CreateEntryAsync(Species, "Vulcan",
            baselineSkills: [new BaselineSkill(calm.SkillId, 1), new BaselineSkill(pinch.SkillId, 1)]);
        var character = await CreateCharacterAsync(species: "Vulcan");

        var refused = await SaveSkillsAsync(character, [logic.TalentId], [new SkillPurchase(calm.SkillId, logic.TalentId, 1, null)]);
        var accepted = await SaveSkillsAsync(character, [logic.TalentId], [new SkillPurchase(pinch.SkillId, logic.TalentId, 2, null)]);

        Assert.Equivalent(
            (RosterOutcome.BaselineSkillBought, (IReadOnlyList<string>?)["Calm"], RosterOutcome.Succeeded),
            (refused.Outcome, refused.AffectedNames, accepted.Outcome));
    }

    [Fact]
    public async Task BaselineSkillMeetsASkillPrerequisite()
    {
        var logic = await CreateTalentAsync("Logic");
        var calm = await CreateSkillAsync("Calm", []);
        var meditation = await CreateSkillAsync("Meditation", [logic.TalentId], prerequisites: [[calm.SkillId]]);
        await CreateEntryAsync(Species, "Vulcan", baselineSkills: [new BaselineSkill(calm.SkillId, 1)]);
        var character = await CreateCharacterAsync(species: "Vulcan");

        var result = await SaveSkillsAsync(character, [logic.TalentId], [new SkillPurchase(meditation.SkillId, logic.TalentId, 1, null)]);

        Assert.Equal(RosterOutcome.Succeeded, result.Outcome);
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
    public async Task RefusedTalentListsEveryKindOfUnmetRequirement()
    {
        var vulcan = await CreateEntryAsync(Species, "Vulcan");
        var monk = await CreateEntryAsync(CharacterType, "Monk");
        var logic = await CreateTalentAsync("Logic");
        var meld = (await Talents.CreateTalentAsync(
            new TalentDefinition("Mind meld", null, [vulcan.EntryId], [monk.EntryId], [[logic.TalentId]]),
            TestContext.Current.CancellationToken)).Value!;
        var character = await CreateCharacterAsync();

        var result = await SaveSkillsAsync(character, [meld.TalentId], []);

        Assert.Equivalent(
            new CharacterSkillsResult(RosterOutcome.TalentPrerequisitesNotMet, null,
            [
                new AffectedEntry(RefusalEntryKind.Talent, meld.TalentId, "Mind meld",
                [
                    new UnmetRequirement(RefusalEntryKind.Species, ["Vulcan"]),
                    new UnmetRequirement(RefusalEntryKind.CharacterType, ["Monk"]),
                    new UnmetRequirement(RefusalEntryKind.Talent, ["Logic"])
                ])
            ]),
            result,
            strict: true);
    }

    [Fact]
    public async Task BaselineTalentMeetsATalentPrerequisite()
    {
        var logic = await CreateTalentAsync("Logic");
        await CreateEntryAsync(CharacterType, "Scholar", baselineTalentId: logic.TalentId);
        var meld = await CreateTalentAsync("Mind meld", groups: [[logic.TalentId]]);
        var character = await CreateCharacterAsync(characterType: "Scholar");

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
    public async Task RefusedTalentRemovalLeavesOutPrerequisitesThatWereAlreadyUnmet()
    {
        var vulcan = await CreateEntryAsync(Species, "Vulcan");
        var logic = await CreateTalentAsync("Logic");
        var focus = await CreateTalentAsync("Focus");
        var meld = await CreateTalentAsync("Mind meld", groups: [[logic.TalentId]]);
        var character = await CreateCharacterAsync();
        await SaveSkillsAsync(character, [logic.TalentId, meld.TalentId], []);
        await Talents.UpdateTalentAsync(meld.TalentId, meld.Version,
            new TalentDefinition("Mind meld", null, [vulcan.EntryId], [], [[logic.TalentId], [focus.TalentId]]),
            TestContext.Current.CancellationToken);

        var result = await SaveSkillsAsync(await ReloadAsync(character), [meld.TalentId], []);

        Assert.Equivalent(
            new CharacterSkillsResult(RosterOutcome.RequiredByOtherTalents, null,
                [new AffectedEntry(RefusalEntryKind.Talent, meld.TalentId, "Mind meld", [new UnmetRequirement(RefusalEntryKind.Talent, ["Logic"])])]),
            result,
            strict: true);
    }

    [Fact]
    public async Task OnlyTheCharacterTypeSetsTheLimit()
    {
        await CreateEntryAsync(Species, "Vulcan");
        await CreateEntryAsync(CharacterType, "Pilot", talentLimit: 2);
        var character = await CreateCharacterAsync(species: "Vulcan", characterType: "Pilot");
        var withoutType = await CreateCharacterAsync(species: "Vulcan");

        Assert.Equal(
            ((int?)2, (int?)null),
            ((await SkillsOfAsync(character)).TalentLimit, (await SkillsOfAsync(withoutType)).TalentLimit));
    }

    [Fact]
    public async Task PickingPastTheLimitIsRefusedNamingTheNewTalents()
    {
        await CreateEntryAsync(CharacterType, "Pilot", talentLimit: 1);
        var first = await CreateTalentAsync("Logic");
        var second = await CreateTalentAsync("Focus");
        var character = await CreateCharacterAsync(characterType: "Pilot");

        var result = await SaveSkillsAsync(character, [first.TalentId, second.TalentId], []);

        Assert.Equivalent((RosterOutcome.TalentLimitExceeded, (IReadOnlyList<string>?)["Focus", "Logic"]), (result.Outcome, result.AffectedNames));
    }

    [Fact]
    public async Task ExtraTalentSkillRaisesTheLimit()
    {
        await CreateEntryAsync(CharacterType, "Pilot", talentLimit: 1);
        var first = await CreateTalentAsync("Logic");
        var second = await CreateTalentAsync("Focus");
        var training = await CreateSkillAsync("Training", [first.TalentId], [GameFlag.GivesExtraTalent]);
        var character = await CreateCharacterAsync(characterType: "Pilot");
        await SaveSkillsAsync(character, [first.TalentId], [new SkillPurchase(training.SkillId, first.TalentId, 1, null)]);

        var result = await SaveSkillsAsync(await ReloadAsync(character), [first.TalentId, second.TalentId],
            [new SkillPurchase(training.SkillId, first.TalentId, 1, null)]);

        Assert.Equivalent(
            new { TalentLimit = (int?)1, ExtraTalents = 1, CountedTalents = 2, IsOverTalentLimit = false },
            result.Value,
            strict: false);
    }

    [Fact]
    public async Task BaselineExtraTalentSkillRaisesTheLimitByItsCount()
    {
        var training = await CreateSkillAsync("Training", [], [GameFlag.GivesExtraTalent], isMultiPurchase: true);
        await CreateEntryAsync(Species, "Vulcan", baselineSkills: [new BaselineSkill(training.SkillId, 2)]);
        await CreateEntryAsync(CharacterType, "Pilot", talentLimit: 0);
        var first = await CreateTalentAsync("Logic");
        var second = await CreateTalentAsync("Focus");
        var character = await CreateCharacterAsync(species: "Vulcan", characterType: "Pilot");

        var result = await SaveSkillsAsync(character, [first.TalentId, second.TalentId], []);

        Assert.Equivalent(
            new { TalentLimit = (int?)0, ExtraTalents = 2, CountedTalents = 2, IsOverTalentLimit = false },
            result.Value,
            strict: false);
    }

    [Fact]
    public async Task LosingAnExtraTalentWhileOverTheLimitIsRefusedNamingTheSkill()
    {
        await CreateEntryAsync(CharacterType, "Pilot", talentLimit: 1);
        var first = await CreateTalentAsync("Logic");
        var second = await CreateTalentAsync("Focus");
        var training = await CreateSkillAsync("Training", [first.TalentId], [GameFlag.GivesExtraTalent]);
        var character = await CreateCharacterAsync(characterType: "Pilot");
        await SaveSkillsAsync(character, [first.TalentId, second.TalentId], [new SkillPurchase(training.SkillId, first.TalentId, 1, null)]);

        var result = await SaveSkillsAsync(await ReloadAsync(character), [first.TalentId, second.TalentId], []);

        Assert.Equivalent((RosterOutcome.TalentLimitExceeded, (IReadOnlyList<string>?)["Training"]), (result.Outcome, result.AffectedNames));
    }

    [Fact]
    public async Task LoweredLimitKeepsTheTalentsAndOnlyBlocksNewPicks()
    {
        var pilot = await CreateEntryAsync(CharacterType, "Pilot", talentLimit: 2);
        var first = await CreateTalentAsync("Logic");
        var second = await CreateTalentAsync("Focus");
        var third = await CreateTalentAsync("Calm");
        var character = await CreateCharacterAsync(characterType: "Pilot");
        await SaveSkillsAsync(character, [first.TalentId, second.TalentId], []);
        await Categories.UpdateEntryAsync(CharacterType, pilot.EntryId, pilot.Version,
            new CharacterCategoryDefinition("Pilot", 1, null, []), TestContext.Current.CancellationToken);
        character = await ReloadAsync(character);

        var outcomes = new[]
        {
            (await SaveSkillsAsync(character, [second.TalentId, third.TalentId], [])).Outcome,
            (await SaveSkillsAsync(character, [first.TalentId], [])).Outcome
        };

        Assert.Equal([RosterOutcome.TalentLimitExceeded, RosterOutcome.Succeeded], outcomes);
    }

    [Fact]
    public async Task SummaryNamesTheSpeciesAndCharacterTypeTalentsCanRequire()
    {
        var vulcan = await CreateEntryAsync(Species, "Vulcan");
        var pilot = await CreateEntryAsync(CharacterType, "Pilot");
        var character = await CreateCharacterAsync(species: "Vulcan", characterType: "Pilot");

        var skills = await SkillsOfAsync(character);

        Assert.Equal(((Guid?)vulcan.EntryId, (Guid?)pilot.EntryId), (skills.SpeciesId, skills.CharacterTypeId));
    }

    [Fact]
    public async Task SummaryReportsACharacterOverItsLimit()
    {
        var pilot = await CreateEntryAsync(CharacterType, "Pilot", talentLimit: 2);
        var first = await CreateTalentAsync("Logic");
        var second = await CreateTalentAsync("Focus");
        var character = await CreateCharacterAsync(characterType: "Pilot");
        await SaveSkillsAsync(character, [first.TalentId, second.TalentId], []);
        await Categories.UpdateEntryAsync(CharacterType, pilot.EntryId, pilot.Version,
            new CharacterCategoryDefinition("Pilot", 1, null, []), TestContext.Current.CancellationToken);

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

    /// <summary>Sends the entries shown for the character, as a Siren client echoing the hidden fields does, with a
    /// different name typed in one list.</summary>
    private Task<RosterResult<CharacterSummary>> UpdateNamingAsync(CharacterSummary character, CharacterCategoryList list, string name) =>
        Characters.UpdateCharacterAsync(character.CharacterId, character.Version,
            CharacterDefinitions.From(character) with
            {
                Species = list == Species ? name : character.Species!.Name,
                CharacterType = list == Species ? character.CharacterType!.Name : name,
                SpeciesEntryId = character.Species!.EntryId,
                CharacterTypeEntryId = character.CharacterType!.EntryId
            },
            TestContext.Current.CancellationToken);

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
        Guid? baselineTalentId = null,
        IReadOnlyList<BaselineSkill>? baselineSkills = null)
    {
        var result = await Categories.CreateEntryAsync(list,
            new CharacterCategoryDefinition(name, talentLimit, baselineTalentId, baselineSkills ?? []),
            TestContext.Current.CancellationToken);
        return result.Value ?? throw new InvalidOperationException(result.Outcome.ToString());
    }

    private async Task<TalentSummary> CreateTalentAsync(
        string name,
        IReadOnlyList<Guid>? speciesIds = null,
        IReadOnlyList<IReadOnlyList<Guid>>? groups = null) =>
        (await Talents.CreateTalentAsync(new TalentDefinition(name, null, speciesIds ?? [], [], groups ?? []),
            TestContext.Current.CancellationToken)).Value!;

    private async Task<SkillSummary> CreateSkillAsync(
        string name,
        IReadOnlyList<Guid> talentIds,
        IReadOnlyList<GameFlag>? flags = null,
        int cost = 1,
        bool isMultiPurchase = false,
        IReadOnlyList<IReadOnlyList<Guid>>? prerequisites = null) =>
        (await Skills.CreateSkillAsync(
            new SkillDefinition(name, null, cost, isMultiPurchase, false, talentIds, flags ?? [], [], [], prerequisites ?? []),
            TestContext.Current.CancellationToken)).Value!;
}
