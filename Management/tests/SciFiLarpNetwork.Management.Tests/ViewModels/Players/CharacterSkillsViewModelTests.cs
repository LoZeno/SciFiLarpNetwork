using System.Net;
using System.Text.Json;
using SciFiLarpNetwork.Management.Api;
using SciFiLarpNetwork.Management.Api.Players.Refusals;
using SciFiLarpNetwork.Management.Localization;
using SciFiLarpNetwork.Management.Tests.ViewModels.Skills;
using SciFiLarpNetwork.Management.ViewModels.Players;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.Players;

public sealed class CharacterSkillsViewModelTests
{
    [Fact]
    public async Task WindowShowsTheCharactersTalentsSkillsAndFreePoints()
    {
        var (api, _) = CharacterWithFlying(experiencePoints: 30);

        var skills = await OpenSkillsAsync(api);

        Assert.Equal(
            new { Title = "Talents and skills of Kira", Talents = "Pilot", Skills = "Flying", FreePoints = "Free points: 20" },
            new
            {
                skills.Title,
                Talents = string.Join(',', skills.Talents.Select(talent => talent.Title)),
                Skills = string.Join(',', skills.Skills.Select(skill => skill.Title)),
                FreePoints = skills.FreePointsText
            });
    }

    [Fact]
    public async Task TalentsOnOfferLeaveOutArchivedAndOwnedTalents()
    {
        var (api, _) = CharacterWithFlying(experiencePoints: 30);
        api.AddTalent("Medic");
        api.AddTalent("Smuggler", isArchived: true);

        var skills = await OpenSkillsAsync(api);

        Assert.Equal(["Medic"], skills.AvailableTalents.Select(talent => talent.Title));
    }

    [Fact]
    public async Task SkillsOnOfferAreUnownedUnarchivedSkillsOfTheCharactersTalents()
    {
        var (api, _) = CharacterWithFlying(experiencePoints: 30);
        var pilot = api.Talents[0];
        api.AddSkill("Gunnery", 15, pilot);
        api.AddSkill("Old tricks", 1, pilot, isArchived: true);
        api.AddSkill("First aid", 5, api.AddTalent("Medic"));

        var skills = await OpenSkillsAsync(api);

        Assert.Equal(["Gunnery — Pilot (15 points)"], skills.AvailableSkills.Select(offer => offer.Title));
    }

    [Fact]
    public async Task SkillOnOfferMissesItsRequirementsUntilOneOfEachGroupIsAdded()
    {
        var (api, _) = CharacterWithFlying(experiencePoints: 30);
        var pilot = api.Talents[0];
        var hacking = api.AddSkill("Hacking I", 5, pilot);
        var spoofing = api.AddSkill("Spoofing", 5, pilot);
        api.AddSkill("Hacking II", 5, pilot).PrerequisiteGroups = [[api.Skills[0].Id], [hacking.Id, spoofing.Id]];
        var skills = await OpenSkillsAsync(api);
        var before = UnmetSkills(skills);

        skills.SelectedNewSkill = skills.AvailableSkills.Single(offer => offer.SkillId == hacking.Id);
        skills.AddSkillCommand.Execute(null);
        var added = UnmetSkills(skills);
        skills.Skills.Single(row => row.SkillId == hacking.Id).RemoveCommand.Execute(null);

        Assert.Equal(
            ("Hacking II — Pilot (5 points) (requirements not met)", "", "Hacking II — Pilot (5 points) (requirements not met)"),
            (before, added, UnmetSkills(skills)));
    }

    [Theory]
    [InlineData("en", "(requirements not met)")]
    [InlineData("it", "(requisiti non soddisfatti)")]
    public async Task OnlyTheOffersMissingTheirRequirementsSaySoAfterTheName(string locale, string tag)
    {
        var (api, _) = CharacterWithFlying(experiencePoints: 30);
        var medic = api.AddTalent("Medic");
        api.AddTalent("Surgeon").PrerequisiteGroups = [[medic.Id]];

        var skills = await OpenSkillsAsync(api, locale);

        Assert.Equal(["Medic", $"Surgeon {tag}"], skills.AvailableTalents.Select(talent => talent.Title));
    }

    [Fact]
    public async Task AddedTalentMissingItsRequirementsKeepsItsPlainName()
    {
        var (api, _) = CharacterWithFlying(experiencePoints: 30);
        api.AddTalent("Surgeon").SpeciesIds = [Guid.NewGuid()];
        var skills = await OpenSkillsAsync(api);

        skills.AddTalentCommand.Execute(null);

        Assert.Equal(["Pilot", "Surgeon"], skills.Talents.Select(talent => talent.Title));
    }

    [Fact]
    public async Task BaselineSkillsMeetTheRequirementsOfSkillsOnOffer()
    {
        var (api, kira) = CharacterWithFlying(experiencePoints: 30);
        var logic = api.AddSkill("Logic", 5, api.AddTalent("Vulcan"));
        api.AddSkill("Deduction", 5, api.Talents[0]).PrerequisiteGroups = [[logic.Id]];
        kira.Baselines = [new FakeBaseline("species", "Vulcan", null, null, [new FakeBaselineSkill(logic.Id, 1)], [new FakeBaselineSkill(logic.Id, 1)])];

        var skills = await OpenSkillsAsync(api);

        Assert.Equal(("Deduction — Pilot (5 points)", ""), (string.Join(',', skills.AvailableSkills.Select(offer => offer.Title)), UnmetSkills(skills)));
    }

    [Fact]
    public async Task TalentOnOfferMissesItsRequirementsUntilTheNeededTalentIsAdded()
    {
        var (api, _) = CharacterWithFlying(experiencePoints: 30);
        var medic = api.AddTalent("Medic");
        api.AddTalent("Surgeon").PrerequisiteGroups = [[api.Talents[0].Id], [medic.Id]];
        var skills = await OpenSkillsAsync(api);
        var before = UnmetTalents(skills);

        skills.SelectedNewTalent = skills.AvailableTalents.Single(talent => talent.TalentId == medic.Id);
        skills.AddTalentCommand.Execute(null);

        Assert.Equal(("Surgeon (requirements not met)", ""), (before, UnmetTalents(skills)));
    }

    [Theory]
    [InlineData(true, "Klingon only|Smuggler only")]
    [InlineData(false, "Klingon only|Officer only|Smuggler only|Vulcan only")]
    public async Task TalentsOnOfferAreCheckedAgainstTheSpeciesAndCharacterType(bool hasSpeciesAndType, string expected)
    {
        var (api, kira) = CharacterWithFlying(experiencePoints: 30);
        var vulcan = new FakeRosterCategory(Guid.NewGuid(), "Vulcan", false);
        var officer = new FakeRosterCategory(Guid.NewGuid(), "Officer", false);
        kira.Species = hasSpeciesAndType ? vulcan : null;
        kira.CharacterType = hasSpeciesAndType ? officer : null;
        api.AddTalent("Vulcan only").SpeciesIds = [vulcan.Id];
        api.AddTalent("Klingon only").SpeciesIds = [Guid.NewGuid()];
        api.AddTalent("Officer only").CharacterTypeIds = [officer.Id];
        api.AddTalent("Smuggler only").CharacterTypeIds = [Guid.NewGuid()];
        api.AddTalent("Anyone");

        var skills = await OpenSkillsAsync(api);

        Assert.Equal(string.Join(',', expected.Split('|').Select(name => $"{name} (requirements not met)")), UnmetTalents(skills));
    }

    [Fact]
    public async Task BuyingASkillLowersTheFreePoints()
    {
        var (api, _) = CharacterWithFlying(experiencePoints: 30);
        api.AddSkill("Gunnery", 15, api.Talents[0]);
        var skills = await OpenSkillsAsync(api);

        skills.AddSkillCommand.Execute(null);

        Assert.Equal(5, skills.FreePoints);
    }

    [Fact]
    public async Task RaisingPurchasesLowersTheFreePoints()
    {
        var api = new FakePlayerApi();
        var kira = api.AddCharacter(api.AddPlayer("Ann"), "Kira");
        kira.ExperiencePoints = 30;
        var medic = api.AddTalent("Medic");
        var stamina = api.AddSkill("Stamina", 5, medic, isMultiPurchase: true);
        kira.TalentIds = [medic.Id];
        kira.Purchases = [new FakePurchase(stamina.Id, medic.Id, 1, null)];
        var skills = await OpenSkillsAsync(api);

        skills.Skills[0].Count = "4";

        Assert.Equal(10, skills.FreePoints);
    }

    [Fact]
    public async Task SkillsBoughtOnlyOnceCannotChangeTheirPurchases()
    {
        var (api, _) = CharacterWithFlying(experiencePoints: 30);

        var skills = await OpenSkillsAsync(api);

        Assert.False(skills.Skills[0].CanChangeCount);
    }

    [Fact]
    public async Task NegativeFreePointsShowTheWarning()
    {
        var (api, _) = CharacterWithFlying(experiencePoints: 5);

        var skills = await OpenSkillsAsync(api);

        Assert.True(skills.HasNegativeFreePoints);
    }

    [Fact]
    public async Task TalentCannotBeAddedBeyondTheLimit()
    {
        var api = new FakePlayerApi();
        var kira = api.AddCharacter(api.AddPlayer("Ann"), "Kira");
        kira.TalentIds = [.. Enumerable.Range(1, 5).Select(number => api.AddTalent($"Talent {number}").Id)];
        api.AddTalent("One more");

        var skills = await OpenSkillsAsync(api);

        Assert.False(skills.AddTalentCommand.CanExecute(null));
    }

    [Fact]
    public async Task TalentLimitFollowsTheServer()
    {
        var api = new FakePlayerApi { TalentLimit = 2 };
        var kira = api.AddCharacter(api.AddPlayer("Ann"), "Kira");
        kira.TalentIds = [api.AddTalent("Pilot").Id, api.AddTalent("Medic").Id];
        api.AddTalent("Smuggler");

        var skills = await OpenSkillsAsync(api);

        Assert.Equal(
            new { CanAdd = false, Limit = "Talents: 2 of 2", Extra = (string?)null, Over = false },
            new
            {
                CanAdd = skills.AddTalentCommand.CanExecute(null),
                Limit = skills.TalentLimitText,
                Extra = skills.ExtraTalentsText,
                Over = skills.IsOverTalentLimit
            });
    }

    [Fact]
    public async Task CharacterWithNoLimitCanAlwaysAddTalents()
    {
        var api = new FakePlayerApi { TalentLimit = null };
        var kira = api.AddCharacter(api.AddPlayer("Ann"), "Kira");
        kira.TalentIds = [.. Enumerable.Range(1, 8).Select(number => api.AddTalent($"Talent {number}").Id)];
        api.AddTalent("One more");

        var skills = await OpenSkillsAsync(api);

        Assert.Equal(("Talents: 8 (no limit)", true), (skills.TalentLimitText, skills.AddTalentCommand.CanExecute(null)));
    }

    [Theory]
    [InlineData("1", "Talents: 1 of 1", "Includes 1 extra talent from skills", false)]
    [InlineData("2", "Talents: 1 of 2", "Includes 2 extra talents from skills", true)]
    public async Task SkillsThatGiveExtraTalentsRaiseTheLimitAsPurchasesChange(
        string purchases,
        string limitText,
        string extraText,
        bool canAdd)
    {
        var api = new FakePlayerApi { TalentLimit = 0 };
        var kira = api.AddCharacter(api.AddPlayer("Ann"), "Kira");
        kira.ExperiencePoints = 30;
        var pilot = api.AddTalent("Pilot");
        var aces = api.AddSkill("Ace", 1, pilot, isMultiPurchase: true, givesExtraTalent: true);
        kira.TalentIds = [pilot.Id];
        kira.Purchases = [new FakePurchase(aces.Id, pilot.Id, 3, null)];
        api.AddTalent("Medic");
        var skills = await OpenSkillsAsync(api);

        skills.Skills[0].Count = purchases;

        Assert.Equal(
            (limitText, extraText, canAdd),
            (skills.TalentLimitText, skills.ExtraTalentsText, skills.AddTalentCommand.CanExecute(null)));
    }

    [Fact]
    public async Task CharacterOverItsLimitShowsTheWarningAndCannotPickTalents()
    {
        var api = new FakePlayerApi { TalentLimit = 1 };
        var kira = api.AddCharacter(api.AddPlayer("Ann"), "Kira");
        kira.TalentIds = [api.AddTalent("Pilot").Id, api.AddTalent("Medic").Id];
        api.AddTalent("Smuggler");

        var skills = await OpenSkillsAsync(api);

        Assert.Equal(
            new
            {
                Over = true,
                Warning = "This character has more talents than its limit. Remove talents before picking new ones.",
                CanAdd = false
            },
            new { Over = skills.IsOverTalentLimit, Warning = skills.OverTalentLimitText, CanAdd = skills.AddTalentCommand.CanExecute(null) });
    }

    [Fact]
    public async Task BaselineTalentsAreMarkedNotRemovableAndOutsideTheLimit()
    {
        var api = new FakePlayerApi { TalentLimit = 1 };
        var kira = api.AddCharacter(api.AddPlayer("Ann"), "Kira");
        var pilot = api.AddTalent("Pilot");
        var empath = api.AddTalent("Empath");
        kira.TalentIds = [pilot.Id, empath.Id];
        kira.Baselines = [new FakeBaseline("characterType", "Counselor", empath.Id, empath.Id)];

        var skills = await OpenSkillsAsync(api);

        var baseline = skills.Talents.Single(talent => talent.TalentId == empath.Id);
        Assert.Equal(
            new { Titles = "Empath (Baseline),Pilot", CanRemove = false, Limit = "Talents: 1 of 1", Over = false, OutOfDate = false },
            new
            {
                Titles = string.Join(',', skills.Talents.Select(talent => talent.Title)),
                CanRemove = baseline.CanRemove || baseline.RemoveCommand.CanExecute(null),
                Limit = skills.TalentLimitText,
                Over = skills.IsOverTalentLimit,
                OutOfDate = skills.HasOutOfDateBaselines
            });
    }

    [Fact]
    public async Task SkillsCanBeBoughtThroughABaselineTalent()
    {
        var api = new FakePlayerApi();
        var kira = api.AddCharacter(api.AddPlayer("Ann"), "Kira");
        var empath = api.AddTalent("Empath");
        api.AddSkill("Mind meld", 5, empath);
        kira.Baselines = [new FakeBaseline("characterType", "Counselor", empath.Id, empath.Id)];

        var skills = await OpenSkillsAsync(api);

        Assert.Equal(["Mind meld — Empath (5 points)"], skills.AvailableSkills.Select(offer => offer.Title));
    }

    [Fact]
    public async Task SaveSendsOnlyPickedTalents()
    {
        var api = new FakePlayerApi();
        var kira = api.AddCharacter(api.AddPlayer("Ann"), "Kira");
        var pilot = api.AddTalent("Pilot");
        var empath = api.AddTalent("Empath");
        kira.TalentIds = [pilot.Id];
        kira.Baselines = [new FakeBaseline("characterType", "Diplomat", empath.Id, empath.Id)];
        var skills = await OpenSkillsAsync(api);

        await skills.SaveCommand.ExecuteAsync();

        Assert.Equal(
            $$"""{"version":1,"talentIds":["{{pilot.Id}}"],"skills":[],"updateBaselines":false}""",
            api.Submissions.Single().Body);
    }

    [Fact]
    public async Task OutOfDateBaselinesAreListedOnePerSource()
    {
        var api = new FakePlayerApi();
        var kira = api.AddCharacter(api.AddPlayer("Ann"), "Kira");
        var pilot = api.AddTalent("Pilot");
        var logic = api.AddSkill("Logic", 5, pilot);
        var pinch = api.AddSkill("Nerve pinch", 5, pilot, isMultiPurchase: true);
        kira.Baselines =
        [
            new FakeBaseline("species", "Vulcan", null, null, [new FakeBaselineSkill(logic.Id, 1)],
                [new FakeBaselineSkill(logic.Id, 1), new FakeBaselineSkill(pinch.Id, 2)]),
            new FakeBaseline("characterType", "Pilot", pilot.Id, null)
        ];

        var skills = await OpenSkillsAsync(api);

        Assert.Equal(
            new { Rows = "Species now gives: Logic, Nerve pinch ×2|Character type now gives no baseline talent", CanUpdate = true },
            new
            {
                Rows = string.Join('|', skills.OutOfDateBaselines),
                CanUpdate = skills.UpdateBaselinesCommand.CanExecute(null)
            });
    }

    [Fact]
    public async Task SpeciesThatStopsGivingSkillsShowsTheNoneRow()
    {
        var api = new FakePlayerApi();
        var kira = api.AddCharacter(api.AddPlayer("Ann"), "Kira");
        var logic = api.AddSkill("Logic", 5, api.AddTalent("Pilot"));
        kira.Baselines = [new FakeBaseline("species", "Vulcan", null, null, [new FakeBaselineSkill(logic.Id, 1)], [])];

        var skills = await OpenSkillsAsync(api);

        Assert.Equal(["Species now gives no baseline skills"], skills.OutOfDateBaselines);
    }

    [Fact]
    public async Task BaselineSkillsAreListedFreeUnderTheSpeciesName()
    {
        var api = new FakePlayerApi();
        var kira = api.AddCharacter(api.AddPlayer("Ann"), "Kira");
        kira.ExperiencePoints = 30;
        var pilot = api.AddTalent("Pilot");
        var logic = api.AddSkill("Logic", 5, pilot);
        var pinch = api.AddSkill("Nerve pinch", 5, pilot, isMultiPurchase: true);
        var given = new FakeBaselineSkill[] { new(logic.Id, 1), new(pinch.Id, 2) };
        kira.Baselines = [new FakeBaseline("species", "Vulcan", null, null, given, given)];

        var skills = await OpenSkillsAsync(api);

        Assert.Equal(
            new { Label = "Baseline skills from Vulcan", Given = "Logic (Baseline)|Nerve pinch ×2 (Baseline)", Free = "Free points: 30", Bought = 0 },
            new
            {
                Label = skills.BaselineSkillsLabel,
                Given = string.Join('|', skills.BaselineSkills),
                Free = skills.FreePointsText,
                Bought = skills.Skills.Count
            });
    }

    [Fact]
    public async Task OnlyMultiPurchaseBaselineSkillsAreOfferedToBuy()
    {
        var api = new FakePlayerApi();
        var kira = api.AddCharacter(api.AddPlayer("Ann"), "Kira");
        var pilot = api.AddTalent("Pilot");
        kira.TalentIds = [pilot.Id];
        var logic = api.AddSkill("Logic", 5, pilot);
        var pinch = api.AddSkill("Nerve pinch", 5, pilot, isMultiPurchase: true);
        var given = new FakeBaselineSkill[] { new(logic.Id, 1), new(pinch.Id, 1) };
        kira.Baselines = [new FakeBaseline("species", "Vulcan", null, null, given, given)];

        var skills = await OpenSkillsAsync(api);

        Assert.Equal(["Nerve pinch — Pilot (5 points)"], skills.AvailableSkills.Select(offer => offer.Title));
    }

    [Fact]
    public async Task BaselineExtraTalentSkillsRaiseTheLimitByTheirCount()
    {
        var api = new FakePlayerApi { TalentLimit = 1 };
        var kira = api.AddCharacter(api.AddPlayer("Ann"), "Kira");
        var training = api.AddSkill("Training", 5, api.AddTalent("Pilot"), isMultiPurchase: true, givesExtraTalent: true);
        var given = new FakeBaselineSkill[] { new(training.Id, 2) };
        kira.Baselines = [new FakeBaseline("species", "Vulcan", null, null, given, given)];

        var skills = await OpenSkillsAsync(api);

        Assert.Equal((2, "Talents: 0 of 3"), (skills.ExtraTalents, skills.TalentLimitText));
    }

    [Fact]
    public async Task UpdateBaselinesChangesOnlyTheListsUntilSaved()
    {
        var api = new FakePlayerApi();
        var kira = api.AddCharacter(api.AddPlayer("Ann"), "Kira");
        var empath = api.AddTalent("Empath");
        var telepathy = api.AddTalent("Telepathy");
        var pilot = api.AddTalent("Pilot");
        var logic = api.AddSkill("Logic", 5, pilot);
        var calm = api.AddSkill("Calm", 5, pilot);
        kira.TalentIds = [pilot.Id];
        kira.Baselines =
        [
            new FakeBaseline("species", "Vulcan", null, null, [new FakeBaselineSkill(logic.Id, 1)], [new FakeBaselineSkill(calm.Id, 1)]),
            new FakeBaseline("characterType", "Counselor", empath.Id, telepathy.Id)
        ];
        var skills = await OpenSkillsAsync(api);

        skills.UpdateBaselinesCommand.Execute(null);
        var before = new
        {
            Titles = string.Join(',', skills.Talents.Select(talent => talent.Title)),
            Given = string.Join(',', skills.BaselineSkills),
            Rows = skills.OutOfDateBaselines.Count,
            Sent = api.Submissions.Count
        };
        await skills.SaveCommand.ExecuteAsync();

        Assert.Equal(
            new
            {
                Before = new { Titles = "Telepathy (Baseline),Pilot", Given = "Calm (Baseline)", Rows = 0, Sent = 0 },
                Body = (string?)$$"""{"version":1,"talentIds":["{{pilot.Id}}"],"skills":[],"updateBaselines":true}""",
                After = "Telepathy (Baseline),Pilot",
                OutOfDate = false
            },
            new
            {
                Before = before,
                Body = api.Submissions.Single().Body,
                After = string.Join(',', skills.Talents.Select(talent => talent.Title)),
                OutOfDate = skills.HasOutOfDateBaselines
            });
    }

    [Fact]
    public async Task PickedTalentThatBecomesTheBaselineTalentStaysPicked()
    {
        var api = new FakePlayerApi();
        var kira = api.AddCharacter(api.AddPlayer("Ann"), "Kira");
        var pilot = api.AddTalent("Pilot");
        kira.TalentIds = [pilot.Id];
        kira.Baselines = [new FakeBaseline("characterType", "Ace", null, pilot.Id)];
        var skills = await OpenSkillsAsync(api);

        skills.UpdateBaselinesCommand.Execute(null);
        await skills.SaveCommand.ExecuteAsync();

        Assert.Equal(
            $$"""{"version":1,"talentIds":["{{pilot.Id}}"],"skills":[],"updateBaselines":true}""",
            api.Submissions.Single().Body);
    }

    [Fact]
    public async Task SkillBoughtThroughALostBaselineTalentKeepsItUntilMoved()
    {
        var api = new FakePlayerApi();
        var kira = api.AddCharacter(api.AddPlayer("Ann"), "Kira");
        kira.ExperiencePoints = 30;
        var empath = api.AddTalent("Empath");
        var meld = api.AddSkill("Mind meld", 5, empath);
        kira.Baselines = [new FakeBaseline("characterType", "Counselor", empath.Id, null)];
        kira.Purchases = [new FakePurchase(meld.Id, empath.Id, 1, null)];
        var skills = await OpenSkillsAsync(api);

        skills.UpdateBaselinesCommand.Execute(null);

        Assert.Equal(
            new { Talents = 0, BoughtThrough = (Guid?)empath.Id },
            new { Talents = skills.Talents.Count, BoughtThrough = skills.Skills[0].SelectedTalent?.TalentId });
    }

    [Fact]
    public async Task ItalianWindowShowsTheLimitBaselineTagAndOutOfDateRows()
    {
        var api = new FakePlayerApi { TalentLimit = 3 };
        var kira = api.AddCharacter(api.AddPlayer("Ann"), "Kira");
        var empath = api.AddTalent("Empatia");
        var telepathy = api.AddTalent("Telepatia");
        var logic = api.AddSkill("Logica", 5, empath, isMultiPurchase: true);
        kira.Baselines =
        [
            new FakeBaseline("species", "Vulcaniani", null, null, [new FakeBaselineSkill(logic.Id, 2)], [new FakeBaselineSkill(logic.Id, 3)]),
            new FakeBaseline("characterType", "Consigliere", empath.Id, telepathy.Id)
        ];

        var skills = await OpenSkillsAsync(api, "it");

        Assert.Equal(
            new
            {
                Limit = "Attitudini: 0 su 3",
                Talents = "Empatia (Di base)",
                Given = "Abilità di base da Vulcaniani: Logica ×2 (Di base)",
                Rows = "La specie ora dà: Logica ×3|Il tipo di personaggio ora dà: Telepatia",
                Update = "Aggiorna attitudini e abilità di base"
            },
            new
            {
                Limit = skills.TalentLimitText,
                Talents = string.Join(',', skills.Talents.Select(talent => talent.Title)),
                Given = $"{skills.BaselineSkillsLabel}: {string.Join(',', skills.BaselineSkills)}",
                Rows = string.Join('|', skills.OutOfDateBaselines),
                Update = skills.UpdateBaselinesLabel
            });
    }

    [Fact]
    public async Task TalentWithASkillBoughtThroughItCannotBeRemoved()
    {
        var (api, _) = CharacterWithFlying(experiencePoints: 30);

        var skills = await OpenSkillsAsync(api);

        Assert.False(skills.Talents[0].RemoveCommand.CanExecute(null));
    }

    [Fact]
    public async Task RemovingTheSkillLetsItsTalentBeRemoved()
    {
        var (api, _) = CharacterWithFlying(experiencePoints: 30);
        var skills = await OpenSkillsAsync(api);

        skills.Skills[0].RemoveCommand.Execute(null);

        Assert.True(skills.Talents[0].RemoveCommand.CanExecute(null));
    }

    [Fact]
    public async Task SaveSendsBothListsWithTheCharacterVersion()
    {
        var (api, _) = CharacterWithFlying(experiencePoints: 30);
        var pilot = api.Talents[0];
        var flying = api.Skills[0];
        var medic = api.AddTalent("Medic");
        var skills = await OpenSkillsAsync(api);
        skills.SelectedNewTalent = skills.AvailableTalents.Single(talent => talent.TalentId == medic.Id);
        skills.AddTalentCommand.Execute(null);
        skills.Skills[0].Specifics = "Shuttles";

        await skills.SaveCommand.ExecuteAsync();

        Assert.Equal(
            new Submission("save-character-skills",
                $$"""{"version":1,"talentIds":["{{pilot.Id}}","{{medic.Id}}"],"skills":[{"skillId":"{{flying.Id}}","talentId":"{{pilot.Id}}","count":1,"specifics":"Shuttles"}],"updateBaselines":false}"""),
            api.Submissions.Single());
    }

    [Fact]
    public async Task InvalidPurchasesShowTheErrorAndSendNothing()
    {
        var (api, _) = CharacterWithFlying(experiencePoints: 30);
        var skills = await OpenSkillsAsync(api);
        skills.Skills[0].Count = "0";

        await skills.SaveCommand.ExecuteAsync();

        Assert.Equal(
            new { Sent = 0, Error = (string?)"Enter purchases as a whole number from 1 to 999." },
            new { Sent = api.Submissions.Count, Error = skills.StatusMessage });
    }

    [Fact]
    public async Task SaveErrorAboutSkillsNamesThem()
    {
        var (api, _) = CharacterWithFlying(experiencePoints: 30);
        api.SubmitFailures["save-character-skills"] = new ManagementApiException("errors.requiredByOtherSkills", HttpStatusCode.Conflict,
            new Dictionary<string, IReadOnlyList<string>> { ["affected"] = ["Aces", "Stunts"] });
        var skills = await OpenSkillsAsync(api);

        await skills.SaveCommand.ExecuteAsync();

        Assert.Equal(
            new
            {
                Error = (string?)new JsonLocalizer().TranslateApiError("errors.requiredByOtherSkills", "en"),
                Names = (string?)"Affected: Aces, Stunts"
            },
            new { Error = skills.StatusMessage, Names = skills.AffectedNames });
    }

    [Theory]
    [InlineData("en", "Aces — requirements not met: skill Flying or Gunnery; skill Stunts",
        "Mind meld — requirements not met: species Vulcan; character type Monk; talent Logic")]
    [InlineData("it", "Aces — requisiti non soddisfatti: abilità Flying o Gunnery; abilità Stunts",
        "Mind meld — requisiti non soddisfatti: specie Vulcan; tipo di personaggio Monk; attitudine Logic")]
    public async Task RefusedSaveListsTheRequirementsEachEntryMisses(string locale, string skillLine, string talentLine)
    {
        var (api, _) = CharacterWithFlying(experiencePoints: 30);
        api.SubmitFailures["save-character-skills"] = Refusal(
            new AffectedEntry(Guid.NewGuid(), "Aces",
                [new UnmetRequirement("skill", ["Flying", "Gunnery"]), new UnmetRequirement("skill", ["Stunts"])]),
            new AffectedEntry(Guid.NewGuid(), "Mind meld",
            [
                new UnmetRequirement("species", ["Vulcan"]),
                new UnmetRequirement("characterType", ["Monk"]),
                new UnmetRequirement("talent", ["Logic"])
            ]));
        var skills = await OpenSkillsAsync(api, locale);

        await skills.SaveCommand.ExecuteAsync();

        Assert.Equal(string.Join(Environment.NewLine, skillLine, talentLine), skills.AffectedNames);
    }

    [Fact]
    public async Task RefusedSaveMarksOnlyTheAffectedSkills()
    {
        var (api, kira) = CharacterWithFlying(experiencePoints: 30);
        var pilot = api.Talents[0];
        var aces = api.AddSkill("Aces", 5, pilot);
        kira.Purchases = [.. kira.Purchases, new FakePurchase(aces.Id, pilot.Id, 1, null)];
        api.SubmitFailures["save-character-skills"] = Refusal(new AffectedEntry(aces.Id, "Aces", []));
        var skills = await OpenSkillsAsync(api);

        await skills.SaveCommand.ExecuteAsync();

        Assert.Equal(["Aces"], skills.Skills.Where(skill => skill.IsAffected).Select(skill => skill.Title));
    }

    [Fact]
    public async Task RefusedSaveMarksOnlyTheAffectedTalents()
    {
        var (api, kira) = CharacterWithFlying(experiencePoints: 30);
        var medic = api.AddTalent("Medic");
        kira.TalentIds = [.. kira.TalentIds, medic.Id];
        api.SubmitFailures["save-character-skills"] = Refusal(new AffectedEntry(medic.Id, "Medic", []));
        var skills = await OpenSkillsAsync(api);

        await skills.SaveCommand.ExecuteAsync();

        Assert.Equal(["Medic"], skills.Talents.Where(talent => talent.IsAffected).Select(talent => talent.Title));
    }

    [Fact]
    public async Task SavingAgainClearsTheMarks()
    {
        var (api, _) = CharacterWithFlying(experiencePoints: 30);
        api.SubmitFailures["save-character-skills"] = Refusal(new AffectedEntry(api.Skills[0].Id, "Flying", []));
        var skills = await OpenSkillsAsync(api);
        await skills.SaveCommand.ExecuteAsync();
        skills.Skills[0].Count = "0";

        await skills.SaveCommand.ExecuteAsync();

        Assert.DoesNotContain(skills.Skills, skill => skill.IsAffected);
    }

    [Fact]
    public async Task NewCharacterDialogCannotOpenTalentsAndSkills()
    {
        var api = new FakePlayerApi();
        api.AddPlayer("Ann");
        var dialogs = new FakePlayerDialogs();
        var roster = await LoadedRosterAsync(api, dialogs);
        roster.SelectedPlayer = roster.Players[0];

        await roster.NewCharacterCommand.ExecuteAsync();

        Assert.False(dialogs.LastCharacterEditor!.CanManageSkills);
    }

    [Fact]
    public async Task CharacterEditAfterSavingSkillsUsesTheNewVersion()
    {
        var (api, _) = CharacterWithFlying(experiencePoints: 30);
        var dialogs = new FakePlayerDialogs
        {
            OnCharacterEditor = async editor =>
            {
                await editor.ManageSkillsCommand.ExecuteAsync();
                editor.Name = "Kira Nerys";
                await editor.SaveCommand.ExecuteAsync();
            },
            OnCharacterSkills = skills => skills.SaveCommand.ExecuteAsync()
        };
        var roster = await LoadedRosterAsync(api, dialogs);
        roster.SelectedPlayer = roster.Players[0];
        roster.SelectedCharacter = roster.Characters[0];

        await roster.EditCharacterCommand.ExecuteAsync();

        var update = JsonDocument.Parse(api.Submissions.Single(submission => submission.ActionName == "update-character").Body!).RootElement;
        Assert.Equal(2L, update.GetProperty("version").GetInt64());
    }

    private static string UnmetSkills(CharacterSkillsViewModel skills) =>
        string.Join(',', skills.AvailableSkills.Where(offer => offer.MissesRequirements).Select(offer => offer.Title));

    private static string UnmetTalents(CharacterSkillsViewModel skills) =>
        string.Join(',', skills.AvailableTalents.Where(talent => talent.MissesRequirements).Select(talent => talent.Title));

    private static ManagementApiException Refusal(params AffectedEntry[] entries) =>
        new("errors.prerequisitesNotMet", HttpStatusCode.Conflict, affectedEntries: entries);

    private static (FakePlayerApi Api, FakeCharacter Kira) CharacterWithFlying(int experiencePoints)
    {
        var api = new FakePlayerApi();
        var kira = api.AddCharacter(api.AddPlayer("Ann"), "Kira");
        kira.ExperiencePoints = experiencePoints;
        var pilot = api.AddTalent("Pilot");
        var flying = api.AddSkill("Flying", 10, pilot);
        kira.TalentIds = [pilot.Id];
        kira.Purchases = [new FakePurchase(flying.Id, pilot.Id, 1, null)];
        return (api, kira);
    }

    /// <summary>Opens the talents and skills window from the first character's dialog, the way an administrator does.</summary>
    private static async Task<CharacterSkillsViewModel> OpenSkillsAsync(FakePlayerApi api, string locale = "en")
    {
        var dialogs = new FakePlayerDialogs { OnCharacterEditor = editor => editor.ManageSkillsCommand.ExecuteAsync() };
        var roster = await LoadedRosterAsync(api, dialogs, locale);
        roster.SelectedPlayer = roster.Players[0];
        roster.SelectedCharacter = roster.Characters[0];
        await roster.EditCharacterCommand.ExecuteAsync();
        return dialogs.LastCharacterSkills!;
    }

    private static async Task<PlayerRosterViewModel> LoadedRosterAsync(FakePlayerApi api, FakePlayerDialogs dialogs, string locale = "en")
    {
        var roster = new PlayerRosterViewModel(api, new JsonLocalizer(), dialogs, "http://localhost/api", locale, FakePlayerApi.PlayersHref);
        await roster.LoadAsync();
        return roster;
    }
}
