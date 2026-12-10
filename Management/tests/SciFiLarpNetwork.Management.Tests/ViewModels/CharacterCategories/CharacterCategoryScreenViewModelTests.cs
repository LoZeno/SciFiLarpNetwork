using SciFiLarpNetwork.Management.Localization;
using SciFiLarpNetwork.Management.Tests.ViewModels.Skills;
using SciFiLarpNetwork.Management.ViewModels.CharacterCategories;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.CharacterCategories;

public sealed class CharacterCategoryScreenViewModelTests
{
    [Fact]
    public async Task LoadShowsBothListsWithTheirBaselines()
    {
        var api = new FakeCatalogApi();
        var empath = api.AddTalent("Empath");
        var logic = api.AddSkill("Logic");
        var pinch = api.AddSkill("Nerve pinch");
        pinch.IsMultiPurchase = true;
        api.AddSpecies("Vulcan").BaselineSkills = [(pinch.Id, 2), (logic.Id, 1)];
        api.AddSpecies("Human");
        api.AddSpecies("Romulan", isArchived: true);
        var counselor = api.AddCharacterType("Counselor");
        counselor.TalentLimit = 3;
        counselor.BaselineTalentId = empath.Id;
        api.AddCharacterType("Pilot");

        var screen = await LoadAsync(api);

        Assert.Equal(
            new
            {
                Species = "Human: No baseline skills;Vulcan: Baseline skills: Logic, Nerve pinch ×2",
                CharacterTypes = "Counselor: Talent limit: 3 · Baseline talent: Empath;Pilot: No talent limit",
                CanWrite = true
            },
            new
            {
                Species = string.Join(';', screen.Species.Entries.Select(entry => $"{entry.DisplayName}: {entry.Details}")),
                CharacterTypes = string.Join(';', screen.CharacterTypes.Entries.Select(entry => $"{entry.DisplayName}: {entry.Details}")),
                screen.CanWrite
            });
    }

    [Fact]
    public async Task ShowArchivedListsArchivedEntriesOfThatListOnly()
    {
        var api = new FakeCatalogApi();
        api.AddSpecies("Romulan", isArchived: true);
        api.AddCharacterType("Smuggler", isArchived: true);
        var screen = await LoadAsync(api);

        screen.Species.ShowArchived = true;

        Assert.Equal(
            new { Species = "Romulan (Archived)", CharacterTypes = "" },
            new
            {
                Species = string.Join(',', screen.Species.Entries.Select(entry => entry.DisplayName)),
                CharacterTypes = string.Join(',', screen.CharacterTypes.Entries.Select(entry => entry.DisplayName))
            });
    }

    [Fact]
    public async Task ReaderSeesTheListsWithoutChangeCommands()
    {
        var api = new FakeCatalogApi { CanWrite = false };
        api.AddSpecies("Vulcan");
        var screen = await LoadAsync(api);
        screen.Species.SelectedEntry = screen.Species.Entries.Single();

        Assert.Equal(
            new { CanWrite = false, CanCreate = false, CanEdit = false, Entries = 1 },
            new
            {
                screen.Species.CanWrite,
                CanCreate = screen.Species.NewCommand.CanExecute(null),
                CanEdit = screen.Species.EditCommand.CanExecute(null),
                Entries = screen.Species.Entries.Count
            });
    }

    [Fact]
    public async Task EachDialogShowsOnlyItsListsFields()
    {
        var dialogs = new FakeCatalogDialogs { OnCharacterCategoryEditor = _ => Task.CompletedTask };
        var screen = await LoadAsync(new FakeCatalogApi(), dialogs);

        await screen.Species.NewCommand.ExecuteAsync();
        var species = dialogs.LastCharacterCategoryEditor!;
        await screen.CharacterTypes.NewCommand.ExecuteAsync();
        var characterType = dialogs.LastCharacterCategoryEditor!;

        Assert.Equal(
            (true, false, false, true),
            (species.IsSpecies, species.IsCharacterType, characterType.IsSpecies, characterType.IsCharacterType));
    }

    [Fact]
    public async Task NewSpeciesSendsItsNameAndBaselineSkills()
    {
        var api = new FakeCatalogApi();
        var logic = api.AddSkill("Logic");
        var pinch = api.AddSkill("Nerve pinch");
        pinch.IsMultiPurchase = true;
        api.AddSkill("Old ways").IsArchived = true;
        var dialogs = new FakeCatalogDialogs
        {
            OnCharacterCategoryEditor = editor =>
            {
                editor.Name = "Vulcan";
                editor.SelectedNewSkill = editor.AvailableSkills.Single(choice => choice.Name == "Nerve pinch");
                editor.AddBaselineSkillCommand.Execute(null);
                editor.BaselineSkills[0].Count = 2;
                editor.SelectedNewSkill = editor.AvailableSkills.Single(choice => choice.Name == "Logic");
                editor.AddBaselineSkillCommand.Execute(null);
                return editor.SaveCommand.ExecuteAsync();
            }
        };
        var screen = await LoadAsync(api, dialogs);

        await screen.Species.NewCommand.ExecuteAsync();

        var editor = dialogs.LastCharacterCategoryEditor!;
        Assert.Equal(
            new
            {
                Submission = new Submission("create-species",
                    $$"""{"name":"Vulcan","baselineSkills":[{"skillId":"{{pinch.Id:D}}","count":2},{"skillId":"{{logic.Id:D}}","count":1}]}"""),
                Available = "",
                CountEditable = "True,False",
                Entries = "Vulcan"
            },
            new
            {
                Submission = api.Submissions.Single(),
                Available = string.Join(',', editor.AvailableSkills.Select(choice => choice.DisplayName)),
                CountEditable = string.Join(',', editor.BaselineSkills.Select(row => row.CanChangeCount)),
                Entries = string.Join(',', screen.Species.Entries.Select(entry => entry.Name))
            });
    }

    [Theory]
    [InlineData(0)]
    [InlineData(100)]
    [InlineData(1.5)]
    public async Task BaselineSkillCountOutsideTheRangeIsRejectedBeforeSaving(double count)
    {
        var api = new FakeCatalogApi();
        api.AddSkill("Nerve pinch").IsMultiPurchase = true;
        var dialogs = new FakeCatalogDialogs
        {
            OnCharacterCategoryEditor = editor =>
            {
                editor.AddBaselineSkillCommand.Execute(null);
                editor.BaselineSkills[0].Count = (decimal)count;
                return SaveAs(editor, "Vulcan");
            }
        };
        var screen = await LoadAsync(api, dialogs);

        await screen.Species.NewCommand.ExecuteAsync();

        Assert.Equal(
            new
            {
                Error = (string?)"Each baseline skill appears once, with a count of 1, or from 1 to 99 for a skill that can be bought more than once.",
                Submissions = 0
            },
            new { Error = dialogs.LastCharacterCategoryEditor!.ErrorMessage, Submissions = api.Submissions.Count });
    }

    [Fact]
    public async Task RemovingABaselineSkillOffersItAgain()
    {
        var api = new FakeCatalogApi();
        api.AddSkill("Logic");
        var dialogs = new FakeCatalogDialogs
        {
            OnCharacterCategoryEditor = editor =>
            {
                editor.AddBaselineSkillCommand.Execute(null);
                editor.BaselineSkills[0].RemoveCommand.Execute(null);
                return Task.CompletedTask;
            }
        };
        var screen = await LoadAsync(api, dialogs);

        await screen.Species.NewCommand.ExecuteAsync();

        var editor = dialogs.LastCharacterCategoryEditor!;
        Assert.Equal(
            (0, "Logic", true, "No baseline skills."),
            (editor.BaselineSkills.Count, string.Join(',', editor.AvailableSkills.Select(choice => choice.Name)),
                editor.HasNoBaselineSkills, editor.NoBaselineSkillsText));
    }

    [Fact]
    public async Task EditSpeciesStartsFromTheSavedSkillsAndKeepsAnArchivedOne()
    {
        var api = new FakeCatalogApi();
        var oldWays = api.AddSkill("Old ways");
        oldWays.IsArchived = true;
        api.AddSkill("Lore").IsArchived = true;
        var logic = api.AddSkill("Logic");
        var vulcan = api.AddSpecies("Vulcan");
        vulcan.BaselineSkills = [(oldWays.Id, 1)];
        vulcan.Version = 4;
        var dialogs = new FakeCatalogDialogs { OnCharacterCategoryEditor = editor => SaveAs(editor, "Vulcans") };
        var screen = await LoadAsync(api, dialogs);
        screen.Species.SelectedEntry = screen.Species.Entries.Single();

        await screen.Species.EditCommand.ExecuteAsync();

        var editor = dialogs.LastCharacterCategoryEditor!;
        Assert.Equal(
            new
            {
                Title = "Edit species",
                Rows = "Old ways (Archived)",
                Available = "Logic",
                Submission = new Submission("update-species",
                    $$"""{"version":4,"name":"Vulcans","baselineSkills":[{"skillId":"{{oldWays.Id:D}}","count":1}]}""")
            },
            new
            {
                editor.Title,
                Rows = string.Join(',', editor.BaselineSkills.Select(row => row.Title)),
                Available = string.Join(',', editor.AvailableSkills.Select(choice => choice.DisplayName)),
                Submission = api.Submissions.Single()
            });
        Assert.Equal(logic.Id, editor.AvailableSkills.Single().SkillId);
    }

    [Fact]
    public async Task EditSpeciesKeepsACountAboveOneAfterItsSkillLostMultiPurchase()
    {
        var api = new FakeCatalogApi();
        var pinch = api.AddSkill("Nerve pinch");
        var vulcan = api.AddSpecies("Vulcan");
        vulcan.BaselineSkills = [(pinch.Id, 2)];
        vulcan.Version = 4;
        var dialogs = new FakeCatalogDialogs { OnCharacterCategoryEditor = editor => SaveAs(editor, "Vulcans") };
        var screen = await LoadAsync(api, dialogs);
        screen.Species.SelectedEntry = screen.Species.Entries.Single();

        await screen.Species.EditCommand.ExecuteAsync();

        Assert.Equal(
            new Submission("update-species",
                $$"""{"version":4,"name":"Vulcans","baselineSkills":[{"skillId":"{{pinch.Id:D}}","count":2}]}"""),
            api.Submissions.Single());
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(3, false)]
    public async Task ACountKeptAfterItsSkillLostMultiPurchaseCanOnlyBeLowered(int count, bool saved)
    {
        var api = new FakeCatalogApi();
        var pinch = api.AddSkill("Nerve pinch");
        api.AddSpecies("Vulcan").BaselineSkills = [(pinch.Id, 2)];
        var dialogs = new FakeCatalogDialogs
        {
            OnCharacterCategoryEditor = editor =>
            {
                editor.BaselineSkills[0].Count = count;
                return SaveAs(editor, "Vulcan");
            }
        };
        var screen = await LoadAsync(api, dialogs);
        screen.Species.SelectedEntry = screen.Species.Entries.Single();

        await screen.Species.EditCommand.ExecuteAsync();

        Assert.Equal(
            new { CanChangeCount = true, Saved = saved },
            new { dialogs.LastCharacterCategoryEditor!.BaselineSkills[0].CanChangeCount, Saved = api.Submissions.Count == 1 });
    }

    [Fact]
    public async Task SavingAgainAfterAConflictKeepsABaselineSkillCreatedWhileTheDialogWasOpen()
    {
        var api = new FakeCatalogApi();
        var vulcan = api.AddSpecies("Vulcan");
        var dialogs = new FakeCatalogDialogs
        {
            OnCharacterCategoryEditor = async editor =>
            {
                vulcan.BaselineSkills = [(api.AddSkill("Mind meld").Id, 1)];
                vulcan.Version = 2;
                await SaveAs(editor, "Vulcan");
                await SaveAs(editor, "Vulcan");
            }
        };
        var screen = await LoadAsync(api, dialogs);
        screen.Species.SelectedEntry = screen.Species.Entries.Single();

        await screen.Species.EditCommand.ExecuteAsync();

        Assert.Equal([(api.Skills.Single().Id, 1)], vulcan.BaselineSkills);
    }

    [Fact]
    public async Task SavingAgainAfterAConflictKeepsABaselineTalentCreatedWhileTheDialogWasOpen()
    {
        var api = new FakeCatalogApi();
        var pilot = api.AddCharacterType("Pilot");
        var dialogs = new FakeCatalogDialogs
        {
            OnCharacterCategoryEditor = async editor =>
            {
                pilot.BaselineTalentId = api.AddTalent("Navigation").Id;
                pilot.Version = 2;
                await SaveAs(editor, "Pilot");
                await SaveAs(editor, "Pilot");
            }
        };
        var screen = await LoadAsync(api, dialogs);
        screen.CharacterTypes.SelectedEntry = screen.CharacterTypes.Entries.Single();

        await screen.CharacterTypes.EditCommand.ExecuteAsync();

        Assert.Equal(api.Talents.Single().Id, pilot.BaselineTalentId);
    }

    [Fact]
    public async Task NewCharacterTypeSendsItsNameLimitAndBaselineTalent()
    {
        var api = new FakeCatalogApi();
        var empath = api.AddTalent("Empath");
        api.AddTalent("Old ways", isArchived: true);
        var dialogs = new FakeCatalogDialogs
        {
            OnCharacterCategoryEditor = editor =>
            {
                editor.Name = "Counselor";
                editor.TalentLimit = 3;
                editor.SelectedBaselineTalent = editor.BaselineTalents.Single(choice => choice.Name == "Empath");
                return editor.SaveCommand.ExecuteAsync();
            }
        };
        var screen = await LoadAsync(api, dialogs);

        await screen.CharacterTypes.NewCommand.ExecuteAsync();

        Assert.Equal(
            new
            {
                Submission = new Submission("create-character-type",
                    $$"""{"name":"Counselor","talentLimit":3,"baselineTalentId":"{{empath.Id:D}}"}"""),
                Choices = "None,Empath",
                Entries = "Counselor",
                Status = (string?)"Action completed."
            },
            new
            {
                Submission = api.Submissions.Single(),
                Choices = string.Join(',', dialogs.LastCharacterCategoryEditor!.BaselineTalents.Select(choice => choice.DisplayName)),
                Entries = string.Join(',', screen.CharacterTypes.Entries.Select(entry => entry.Name)),
                Status = screen.StatusMessage
            });
    }

    [Fact]
    public async Task NewCharacterTypeWithNoLimitAndNoBaselineTalentSendsOnlyItsName()
    {
        var api = new FakeCatalogApi();
        var screen = await LoadAsync(api, new FakeCatalogDialogs { OnCharacterCategoryEditor = editor => SaveAs(editor, "Pilot") });

        await screen.CharacterTypes.NewCommand.ExecuteAsync();

        Assert.Equal(new Submission("create-character-type", """{"name":"Pilot"}"""), api.Submissions.Single());
    }

    [Theory]
    [InlineData(1.5)]
    [InlineData(100)]
    [InlineData(-1)]
    public async Task TalentLimitOutsideTheRangeIsRejectedBeforeSaving(double talentLimit)
    {
        var api = new FakeCatalogApi();
        var dialogs = new FakeCatalogDialogs
        {
            OnCharacterCategoryEditor = editor =>
            {
                editor.TalentLimit = (decimal)talentLimit;
                return SaveAs(editor, "Pilot");
            }
        };
        var screen = await LoadAsync(api, dialogs);

        await screen.CharacterTypes.NewCommand.ExecuteAsync();

        Assert.Equal(
            new { Error = (string?)"The talent limit is blank or a whole number from 0 to 99.", Submissions = 0 },
            new { Error = dialogs.LastCharacterCategoryEditor!.ErrorMessage, Submissions = api.Submissions.Count });
    }

    [Fact]
    public async Task EditCharacterTypeStartsFromTheSavedEntryAndKeepsAnArchivedBaselineTalent()
    {
        var api = new FakeCatalogApi();
        var oldWays = api.AddTalent("Old ways", isArchived: true);
        api.AddTalent("Lore", isArchived: true);
        api.AddTalent("Empath");
        var counselor = api.AddCharacterType("Counselor");
        counselor.TalentLimit = 2;
        counselor.BaselineTalentId = oldWays.Id;
        counselor.Version = 4;
        var dialogs = new FakeCatalogDialogs { OnCharacterCategoryEditor = editor => SaveAs(editor, "Counselors") };
        var screen = await LoadAsync(api, dialogs);
        screen.CharacterTypes.SelectedEntry = screen.CharacterTypes.Entries.Single();

        await screen.CharacterTypes.EditCommand.ExecuteAsync();

        var editor = dialogs.LastCharacterCategoryEditor!;
        Assert.Equal(
            new
            {
                Title = "Edit character type",
                Choices = "None,Old ways (Archived),Empath",
                Selected = "Old ways (Archived)",
                Warning = (string?)"The baseline talent \"Old ways\" is archived. You can keep it, but not choose it again.",
                Submission = new Submission("update-character-type",
                    $$"""{"version":4,"name":"Counselors","talentLimit":2,"baselineTalentId":"{{oldWays.Id:D}}"}""")
            },
            new
            {
                editor.Title,
                Choices = string.Join(',', editor.BaselineTalents.Select(choice => choice.DisplayName)),
                Selected = editor.SelectedBaselineTalent.DisplayName,
                Warning = editor.BaselineTalentWarning,
                Submission = api.Submissions.Single()
            });
    }

    [Fact]
    public async Task ChoosingNoneClearsTheBaselineTalent()
    {
        var api = new FakeCatalogApi();
        var empath = api.AddTalent("Empath");
        api.AddCharacterType("Pilot").BaselineTalentId = empath.Id;
        var dialogs = new FakeCatalogDialogs
        {
            OnCharacterCategoryEditor = editor =>
            {
                editor.SelectedBaselineTalent = editor.BaselineTalents[0];
                return editor.SaveCommand.ExecuteAsync();
            }
        };
        var screen = await LoadAsync(api, dialogs);
        screen.CharacterTypes.SelectedEntry = screen.CharacterTypes.Entries.Single();

        await screen.CharacterTypes.EditCommand.ExecuteAsync();

        Assert.Equal(new Submission("update-character-type", """{"version":1,"name":"Pilot"}"""), api.Submissions.Single());
    }

    [Fact]
    public async Task ArchivingAsksForConfirmationNamingTheEntry()
    {
        var api = new FakeCatalogApi();
        api.AddCharacterType("Pilot");
        var dialogs = new FakeCatalogDialogs();
        var screen = await LoadAsync(api, dialogs);
        screen.CharacterTypes.SelectedEntry = screen.CharacterTypes.Entries.Single();

        await screen.CharacterTypes.ToggleArchiveCommand.ExecuteAsync();

        Assert.Equal(
            new
            {
                Message = "Archive the character type \"Pilot\"? Characters keep it, but it can no longer be picked.",
                Action = "archive-character-type",
                Archived = true
            },
            new
            {
                dialogs.LastConfirmation!.Message,
                Action = api.Submissions.Single().ActionName,
                Archived = api.CharacterTypes.Single().IsArchived
            });
    }

    [Fact]
    public async Task DecliningTheConfirmationKeepsTheEntry()
    {
        var api = new FakeCatalogApi();
        api.AddSpecies("Vulcan");
        var screen = await LoadAsync(api, new FakeCatalogDialogs { ConfirmResult = false });
        screen.Species.SelectedEntry = screen.Species.Entries.Single();

        await screen.Species.ToggleArchiveCommand.ExecuteAsync();

        Assert.Empty(api.Submissions);
    }

    [Fact]
    public async Task UnarchivingOffersTheUnarchiveLabel()
    {
        var api = new FakeCatalogApi();
        api.AddSpecies("Romulan", isArchived: true);
        var screen = await LoadAsync(api);
        screen.Species.ShowArchived = true;

        screen.Species.SelectedEntry = screen.Species.Entries.Single();
        var label = screen.Species.ArchiveLabel;
        await screen.Species.ToggleArchiveCommand.ExecuteAsync();

        Assert.Equal(("Unarchive", "unarchive-species"), (label, api.Submissions.Single().ActionName));
    }

    [Fact]
    public async Task ItalianLabelsAgreeWithEachList()
    {
        var api = new FakeCatalogApi();
        api.AddSpecies("Romulani", isArchived: true);
        api.AddCharacterType("Contrabbandiere", isArchived: true);
        var screen = await LoadAsync(api, locale: "it");
        screen.Species.ShowArchived = true;
        screen.CharacterTypes.ShowArchived = true;

        Assert.Equal(
            new
            {
                Species = "Specie|Nuova|Mostra archiviate|Romulani (Archiviata)|Nessuna abilità di base",
                CharacterTypes = "Tipi di personaggio|Nuovo|Mostra archiviati|Contrabbandiere (Archiviato)"
            },
            new
            {
                Species = string.Join('|', screen.Species.Heading, screen.Species.NewLabel, screen.Species.ShowArchivedLabel,
                    screen.Species.Entries.Single().DisplayName, screen.Species.Entries.Single().Details),
                CharacterTypes = string.Join('|', screen.CharacterTypes.Heading, screen.CharacterTypes.NewLabel,
                    screen.CharacterTypes.ShowArchivedLabel, screen.CharacterTypes.Entries.Single().DisplayName)
            });
    }

    [Fact]
    public async Task EmptyListsShowThePlaceholder()
    {
        var screen = await LoadAsync(new FakeCatalogApi());

        Assert.Equal((true, "No results found."), (screen.CharacterTypes.HasPlaceholder, screen.CharacterTypes.Placeholder));
    }

    private static Task SaveAs(CharacterCategoryEditorViewModel editor, string name)
    {
        editor.Name = name;
        return editor.SaveCommand.ExecuteAsync();
    }

    private static async Task<CharacterCategoryScreenViewModel> LoadAsync(
        FakeCatalogApi api,
        FakeCatalogDialogs? dialogs = null,
        string locale = "en")
    {
        var screen = new CharacterCategoryScreenViewModel(api, new JsonLocalizer(), dialogs ?? new FakeCatalogDialogs(),
            "http://localhost:5000/api", locale, FakeCatalogApi.SpeciesHref);
        await screen.LoadAsync();
        return screen;
    }
}
