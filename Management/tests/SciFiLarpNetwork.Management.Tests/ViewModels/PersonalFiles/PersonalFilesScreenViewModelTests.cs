using System.Globalization;
using System.Net;
using NSubstitute;
using SciFiLarpNetwork.Management.Api;
using SciFiLarpNetwork.Management.Localization;
using SciFiLarpNetwork.Management.Settings;
using SciFiLarpNetwork.Management.Tests.TestDoubles;
using SciFiLarpNetwork.Management.Tests.ViewModels.CardTemplates;
using SciFiLarpNetwork.Management.Tests.ViewModels.LarpEvents;
using SciFiLarpNetwork.Management.Tests.ViewModels.Messages;
using SciFiLarpNetwork.Management.Tests.ViewModels.Networks;
using SciFiLarpNetwork.Management.Tests.ViewModels.News;
using SciFiLarpNetwork.Management.Tests.ViewModels.Players;
using SciFiLarpNetwork.Management.Tests.ViewModels.Skills;
using SciFiLarpNetwork.Management.ViewModels;
using SciFiLarpNetwork.Management.ViewModels.ContentBodies.Preview;
using SciFiLarpNetwork.Management.ViewModels.ContentTrees;
using SciFiLarpNetwork.Management.ViewModels.PersonalFiles;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.PersonalFiles;

public sealed class PersonalFilesScreenViewModelTests
{
    [Fact]
    public async Task ConnectOffersThePersonalFilesScreen()
    {
        var viewModel = CreateMainWindow(new FakePlayerApi());

        await viewModel.ConnectCommand.ExecuteAsync();

        Assert.Contains(new NavigationItem("Personal files", FakePlayerApi.CharactersHref, NavigationScreen.PersonalFiles),
            viewModel.NavigationItems);
    }

    [Fact]
    public async Task SelectingThePersonalFilesEntryOpensTheScreen()
    {
        var viewModel = CreateMainWindow(new FakePlayerApi());
        await viewModel.ConnectCommand.ExecuteAsync();

        viewModel.SelectedNavigationItem = viewModel.NavigationItems.Single(item => item.Screen == NavigationScreen.PersonalFiles);

        Assert.True(viewModel.IsPersonalFilesOpen);
    }

    [Fact]
    public async Task ScreenAsksForACharacterFirst()
    {
        var personalFiles = await OpenedAsync(new FakeStorageApi());

        Assert.Equal("Find a character to see their personal files.", personalFiles.CharacterPlaceholder);
    }

    [Fact]
    public async Task FoundCharactersShowTheirNumberNameAndPlayer()
    {
        var api = new FakeStorageApi();
        api.AddCharacter("Kiran");
        var personalFiles = await OpenedAsync(api);

        await SearchAsync(personalFiles, "Kir");

        Assert.Equal(["#1 Kira — Ann", "#2 Kiran — Ann"], personalFiles.FoundCharacters.Select(character => character.DisplayName));
    }

    [Fact]
    public async Task SeveralFoundCharactersWaitForAChoice()
    {
        var api = new FakeStorageApi();
        api.AddCharacter("Kiran");
        var personalFiles = await OpenedAsync(api);

        await SearchAsync(personalFiles, "Kir");

        Assert.Equal("Find a character to see their personal files.", personalFiles.CharacterPlaceholder);
    }

    [Fact]
    public async Task SearchSendsTheTypedTextTrimmed()
    {
        var api = new FakeStorageApi();
        var personalFiles = await OpenedAsync(api);

        await SearchAsync(personalFiles, "  #3f2a@core  ");

        Assert.Equal(["#3f2a@core"], api.Searches);
    }

    [Fact]
    public async Task SearchWithoutMatchSaysSo()
    {
        var personalFiles = await OpenedAsync(new FakeStorageApi());

        await SearchAsync(personalFiles, "Zed");

        Assert.Equal("No results found.", personalFiles.SearchMessage);
    }

    [Fact]
    public async Task SearchLeavesArchivedCharactersOutByDefault()
    {
        var api = new FakeStorageApi();
        api.AddCharacter("Kiran", isArchived: true);
        var personalFiles = await OpenedAsync(api);

        await SearchAsync(personalFiles, "Kir");

        Assert.Equal(["#1 Kira — Ann"], personalFiles.FoundCharacters.Select(character => character.DisplayName));
    }

    [Fact]
    public async Task ShowArchivedFindsArchivedCharactersTagged()
    {
        var api = new FakeStorageApi();
        api.AddCharacter("Kiran", isArchived: true);
        var personalFiles = await OpenedAsync(api);
        personalFiles.ShowArchivedCharacters = true;

        await SearchAsync(personalFiles, "Kir");

        Assert.Equal(["#1 Kira — Ann", "#2 Kiran — Ann (Archived)"],
            personalFiles.FoundCharacters.Select(character => character.DisplayName));
    }

    [Fact]
    public async Task ShowArchivedRepeatsTheLastSearch()
    {
        var api = new FakeStorageApi();
        api.AddCharacter("Kiran", isArchived: true);
        var personalFiles = await OpenedAsync(api);
        await SearchAsync(personalFiles, "Kir");

        personalFiles.ShowArchivedCharacters = true;
        await IdleAsync(personalFiles);

        Assert.Equal(["#1 Kira — Ann", "#2 Kiran — Ann (Archived)"],
            personalFiles.FoundCharacters.Select(character => character.DisplayName));
    }

    [Fact]
    public async Task ShowArchivedBeforeAnySearchSendsNothing()
    {
        var api = new FakeStorageApi();
        var personalFiles = await OpenedAsync(api);

        personalFiles.ShowArchivedCharacters = true;
        await IdleAsync(personalFiles);

        Assert.Empty(api.Searches);
    }

    [Fact]
    public async Task ShowArchivedLabelIsTranslated()
    {
        var personalFiles = await OpenedAsync(new FakeStorageApi());

        Assert.Equal("Show archived", personalFiles.ShowArchivedCharactersLabel);
    }

    [Fact]
    public async Task LateAnswerForThePreviousSearchIsIgnored()
    {
        var api = new FakeStorageApi();
        api.AddCharacter("Kiran", isArchived: true);
        var personalFiles = await OpenedAsync(api);
        await SearchAsync(personalFiles, "Kir");
        var archivedAnswer = api.Hold($"{FakeStorageApi.CharactersHref}?search=Kir&includeArchived=true");
        personalFiles.ShowArchivedCharacters = true;
        personalFiles.ShowArchivedCharacters = false;
        await IdleAsync(personalFiles);

        archivedAnswer.SetResult();
        await IdleAsync(personalFiles);

        Assert.Equal(["#1 Kira — Ann"], personalFiles.FoundCharacters.Select(character => character.DisplayName));
    }

    [Fact]
    public async Task LateAnswerForThePreviousCharacterIsIgnored()
    {
        var api = new FakeStorageApi();
        var kiran = api.AddCharacter("Kiran");
        api.AddStorage("Core");
        api.AddStorage("Frontier", owner: kiran);
        var personalFiles = await OpenedAsync(api);
        await SearchAsync(personalFiles, "Kir");
        var kiraAnswer = api.Hold(FakeStorageApi.CharacterHref(api.Kira.Id));
        personalFiles.SelectedCharacter = personalFiles.FoundCharacters[0];
        await ChooseCharacterAsync(personalFiles, "#2");

        kiraAnswer.SetResult();
        await IdleAsync(personalFiles);

        Assert.Equal(["Frontier · Not used yet"], personalFiles.Storages.Select(storage => storage.DisplayName));
    }

    [Fact]
    public async Task LateTreeOfThePreviousStorageIsIgnored()
    {
        var api = new FakeStorageApi();
        var core = api.AddStorage("Core");
        core.AddFile("Core memo");
        api.AddStorage("Frontier").AddFile("Frontier memo");
        var personalFiles = await LoadedAsync(api);
        var coreAnswer = api.Hold(FakeStorageApi.StorageHref(core));
        personalFiles.SelectedStorage = personalFiles.Storages.Single(storage => storage.DisplayName.StartsWith("Core", StringComparison.Ordinal));
        await ChooseAsync(personalFiles, "Frontier");

        coreAnswer.SetResult();
        await IdleAsync(personalFiles);

        Assert.Equal(["Frontier memo"], personalFiles.TreeRoots.Select(node => node.Entry.Name));
    }

    [Fact]
    public async Task LateTextOfThePreviousFileIsIgnored()
    {
        var api = new FakeStorageApi();
        var storage = api.AddStorage("Core");
        var alpha = storage.AddFile("Alpha", body: "First.");
        storage.AddFile("Bravo", body: "Second.");
        var personalFiles = await LoadedAsync(api);
        var alphaAnswer = api.Hold(FakeStorageApi.FileHref(storage, alpha));
        personalFiles.SelectedNode = personalFiles.TreeRoots.Single(node => node.Entry.Name == "Alpha");
        await SelectAsync(personalFiles, "Bravo");

        alphaAnswer.SetResult();
        await IdleAsync(personalFiles);

        Assert.Equal(("Bravo", true), (personalFiles.NodeName, personalFiles.HasNodePreview));
    }

    [Theory]
    [InlineData("en", "Only the first 50 matches are shown. Type more of the name, or the number.")]
    [InlineData("it", "Sono mostrati solo i primi 50 risultati. Scrivere una parte più lunga del nome, o il numero.")]
    public async Task SearchWithMoreThanOnePageOfMatchesSaysSo(string locale, string expected)
    {
        var api = new FakeStorageApi();
        foreach (var number in Enumerable.Range(1, 50))
        {
            api.AddCharacter($"Crew {number}");
        }

        var personalFiles = await OpenedAsync(api, locale);

        await SearchAsync(personalFiles, "r");

        Assert.Equal(expected, personalFiles.SearchMessage);
    }

    [Fact]
    public async Task ChoosingACharacterShowsItsStorages()
    {
        var api = new FakeStorageApi();
        api.AddStorage("Core");
        api.AddStorage("Dock", owner: api.AddCharacter("Kiran"));
        var personalFiles = await OpenedAsync(api);
        await SearchAsync(personalFiles, "Kir");

        await ChooseCharacterAsync(personalFiles, "#2 Kiran");

        Assert.Equal(["Dock · Not used yet"], personalFiles.Storages.Select(storage => storage.DisplayName));
    }

    [Fact]
    public async Task ChoosingAnotherCharacterShowsNoneOfTheFirstOnesTree()
    {
        var api = new FakeStorageApi();
        api.AddStorage("Core").AddFile("Memo");
        var kiran = api.AddCharacter("Kiran");
        api.AddStorage("Dock", owner: kiran);
        api.AddStorage("Crew", owner: kiran);
        var personalFiles = await OpenedAsync(api);
        await SearchAsync(personalFiles, "Kir");
        await ChooseCharacterAsync(personalFiles, "#1 Kira");

        await ChooseCharacterAsync(personalFiles, "#2 Kiran");

        Assert.Equal((false, false), (personalFiles.HasStorage, personalFiles.HasTree));
    }

    [Fact]
    public async Task NewSearchWithoutTheChosenCharacterForgetsIt()
    {
        var api = new FakeStorageApi();
        api.AddStorage("Core").AddFile("Memo");
        var personalFiles = await LoadedAsync(api);

        await SearchAsync(personalFiles, "Zed");

        Assert.Equal((null, false, false), (personalFiles.SelectedCharacter, personalFiles.HasStorages, personalFiles.HasTree));
    }

    [Fact]
    public async Task StoragesAreListedByNetworkWithClosedOnesMarked()
    {
        var api = new FakeStorageApi();
        api.AddStorage("Core");
        api.AddStorage("Crew", isOpen: false);

        var personalFiles = await LoadedAsync(api);

        Assert.Equal(["Core · Not used yet", "Crew (closed) · Not used yet"], personalFiles.Storages.Select(storage => storage.DisplayName));
    }

    [Fact]
    public async Task UsedStorageShowsItsLabel()
    {
        var api = new FakeStorageApi();
        var storageId = Guid.Parse("3f2a0c1e-7b4d-4e8a-9c21-5d6e7f809a1b");
        api.AddStorage("Core", storageId: storageId);

        var personalFiles = await LoadedAsync(api);

        Assert.Equal("Core · #3f2a0c1e-7b4d-4e8a-9c21-5d6e7f809a1b@core", personalFiles.Storages[0].DisplayName);
    }

    [Fact]
    public async Task OnlyStorageCannotBeChangedButStaysInSight()
    {
        var api = new FakeStorageApi();
        api.AddStorage("Core");

        var personalFiles = await LoadedAsync(api);

        Assert.Equal((true, false), (personalFiles.HasStorages, personalFiles.CanChooseStorage));
    }

    [Fact]
    public async Task SeveralStoragesCanBeChosen()
    {
        var api = new FakeStorageApi();
        api.AddStorage("Core");
        api.AddStorage("Crew");

        var personalFiles = await LoadedAsync(api);

        Assert.True(personalFiles.CanChooseStorage);
    }

    [Fact]
    public async Task OneStorageAloneIsChosenAtOnce()
    {
        var api = new FakeStorageApi();
        api.AddStorage("Core").AddFile("Memo");

        var personalFiles = await LoadedAsync(api);

        Assert.Equal(["Memo"], Names(personalFiles.TreeRoots));
    }

    [Fact]
    public async Task SeveralStoragesWaitForAChoice()
    {
        var api = new FakeStorageApi();
        api.AddStorage("Core");
        api.AddStorage("Crew");

        var personalFiles = await LoadedAsync(api);

        Assert.Equal("Choose a Storage to see its folders and files.", personalFiles.StoragePlaceholder);
    }

    [Fact]
    public async Task ChoosingAStorageHidesTheChoiceHint()
    {
        var api = new FakeStorageApi();
        api.AddStorage("Core");
        api.AddStorage("Crew");
        var personalFiles = await LoadedAsync(api);
        var changed = new List<string?>();
        personalFiles.PropertyChanged += (_, args) => changed.Add(args.PropertyName);

        await ChooseAsync(personalFiles, "Crew");

        Assert.Contains(nameof(PersonalFilesScreenViewModel.HasStoragePlaceholder), changed);
    }

    [Fact]
    public async Task ChoosingAStorageShowsItsTree()
    {
        var api = new FakeStorageApi();
        api.AddStorage("Core").AddFile("Memo");
        api.AddStorage("Crew").AddFile("Orders");
        var personalFiles = await LoadedAsync(api);

        await ChooseAsync(personalFiles, "Crew");

        Assert.Equal(["Orders"], Names(personalFiles.TreeRoots));
    }

    [Fact]
    public async Task ChoosingAnotherStorageClearsTheSelectedFile()
    {
        var api = new FakeStorageApi();
        api.AddStorage("Core").AddFile("Memo");
        api.AddStorage("Crew").AddFile("Orders");
        var personalFiles = await LoadedAsync(api);
        await ChooseAsync(personalFiles, "Core");
        await SelectAsync(personalFiles, "Memo");

        await ChooseAsync(personalFiles, "Crew");

        Assert.Equal((false, false), (personalFiles.HasNode, personalFiles.HasNodePreview));
    }

    [Fact]
    public async Task CharacterWithoutStoragesSaysSo()
    {
        var personalFiles = await LoadedAsync(new FakeStorageApi());

        Assert.Equal("This character has no Storage.", personalFiles.StoragesPlaceholder);
    }

    [Fact]
    public async Task EmptyStorageSaysSo()
    {
        var api = new FakeStorageApi();
        api.AddStorage("Core");

        var personalFiles = await LoadedAsync(api);

        Assert.Equal("This Storage has no folders or files.", personalFiles.TreePlaceholder);
    }

    [Fact]
    public async Task FoldersComeFirstAndOpenToShowWhatTheyHold()
    {
        var api = new FakeStorageApi();
        var storage = api.AddStorage("Core");
        storage.AddFile("Alpha");
        var notes = storage.AddFolder("Notes");
        storage.AddFile("Inside", notes);
        var personalFiles = await LoadedAsync(api);

        personalFiles.TreeRoots[0].IsExpanded = true;

        Assert.Equal(["Notes", "Alpha", "Inside"],
            [.. Names(personalFiles.TreeRoots), .. Names(personalFiles.TreeRoots[0].Children)]);
    }

    [Fact]
    public async Task FoldersOpenedStayOpenAfterAReload()
    {
        var api = new FakeStorageApi();
        var storage = api.AddStorage("Core");
        storage.AddFile("Inside", storage.AddFolder("Notes"));
        var personalFiles = await LoadedAsync(api);
        personalFiles.TreeRoots[0].IsExpanded = true;

        await personalFiles.ReloadCommand.ExecuteAsync();

        Assert.True(personalFiles.TreeRoots[0].IsExpanded);
    }

    [Fact]
    public async Task ClosingAFolderIsKeptAfterAReload()
    {
        var api = new FakeStorageApi();
        var storage = api.AddStorage("Core");
        storage.AddFile("Inside", storage.AddFolder("Notes"));
        var personalFiles = await LoadedAsync(api);
        personalFiles.TreeRoots[0].IsExpanded = true;
        personalFiles.TreeRoots[0].IsExpanded = false;

        await personalFiles.ReloadCommand.ExecuteAsync();

        Assert.False(personalFiles.TreeRoots[0].IsExpanded);
    }

    [Fact]
    public async Task TreeIsSortedByNameAtFirst()
    {
        var personalFiles = await LoadedAsync(TwoFilesApi());

        Assert.Equal(["Alpha", "Bravo"], Names(personalFiles.TreeRoots));
    }

    [Fact]
    public async Task TreeCanBeSortedByCreation()
    {
        var personalFiles = await LoadedAsync(TwoFilesApi());

        personalFiles.SelectedSort = personalFiles.SortChoices.Single(choice => choice.Sort == ContentTreeSort.CreatedAt);

        Assert.Equal(["Bravo", "Alpha"], Names(personalFiles.TreeRoots));
    }

    [Fact]
    public async Task LevelIsShownOnlyWhenItIsNotZero()
    {
        var api = new FakeStorageApi();
        var storage = api.AddStorage("Core");
        storage.AddFile("Open");
        storage.AddFile("Sealed", encryptionLevel: 2);

        var personalFiles = await LoadedAsync(api);

        Assert.Equal(["Open", "Sealed (level 2) [own hack]"], personalFiles.TreeRoots.Select(node => node.DisplayName));
    }

    [Fact]
    public async Task ItemInsideAGateIsNoGate()
    {
        var api = new FakeStorageApi();
        var storage = api.AddStorage("Core");
        var vault = storage.AddFolder("Vault", encryptionLevel: 3);
        storage.AddFile("Plans", vault, encryptionLevel: 3, inheritedLevel: 3);
        var personalFiles = await LoadedAsync(api);

        personalFiles.TreeRoots[0].IsExpanded = true;

        Assert.Equal("Plans (level 3)", personalFiles.TreeRoots[0].Children[0].DisplayName);
    }

    [Theory]
    [InlineData("en", "Encryption history", "Level 2 by #7 Vex, ", "Level 1 by Unknown character, ")]
    [InlineData("it", "Cronologia delle cifrature", "Livello 2 da #7 Vex, ", "Livello 1 da Personaggio sconosciuto, ")]
    public async Task SelectedFileShowsItsEncryptionsNewestFirst(string locale, string heading, string newest, string oldest)
    {
        var api = new FakeStorageApi();
        api.AddStorage("Core").AddFile("Sealed", encryptionLevel: 2).Encryptions.AddRange(
        [
            new FakeStorageEncryption(7, "Vex", 2, DateTimeOffset.UnixEpoch.AddHours(1)),
            new FakeStorageEncryption(null, null, 1, DateTimeOffset.UnixEpoch)
        ]);
        var personalFiles = await LoadedAsync(api);
        await SelectAsync(personalFiles, "Sealed");

        personalFiles.Locale = locale;

        Assert.Equal(
            [heading, newest + Local(DateTimeOffset.UnixEpoch.AddHours(1)), oldest + Local(DateTimeOffset.UnixEpoch)],
            [personalFiles.EncryptionHistoryHeading, .. personalFiles.NodeEncryptions]);
    }

    [Fact]
    public async Task SelectedFolderShowsItsEncryptions()
    {
        var api = new FakeStorageApi();
        api.AddStorage("Core").AddFolder("Vault", encryptionLevel: 3).Encryptions.Add(
            new FakeStorageEncryption(7, "Vex", 3, DateTimeOffset.UnixEpoch));
        var personalFiles = await LoadedAsync(api);

        await SelectAsync(personalFiles, "Vault");

        Assert.Equal([$"Level 3 by #7 Vex, {Local(DateTimeOffset.UnixEpoch)}"], personalFiles.NodeEncryptions);
    }

    [Fact]
    public async Task ItemNeverEncryptedShowsNoHistory()
    {
        var api = new FakeStorageApi();
        api.AddStorage("Core").AddFile("Memo");
        var personalFiles = await LoadedAsync(api);

        await SelectAsync(personalFiles, "Memo");

        Assert.False(personalFiles.HasNodeEncryptions);
    }

    [Fact]
    public async Task SelectingAFolderShowsItsLevelAndGate()
    {
        var api = new FakeStorageApi();
        api.AddStorage("Core").AddFolder("Vault", encryptionLevel: 3);
        var personalFiles = await LoadedAsync(api);

        await SelectAsync(personalFiles, "Vault");

        Assert.Equal(("Vault", "Encryption level 3; what is above it opens at level 0.", true),
            (personalFiles.NodeName, personalFiles.NodeLevelText, personalFiles.IsNodeGate));
    }

    [Fact]
    public async Task SelectingAFileShowsWhenItWasCreatedAndLastChanged()
    {
        var api = new FakeStorageApi();
        var created = new DateTimeOffset(2026, 12, 1, 9, 30, 0, TimeSpan.Zero);
        var changed = new DateTimeOffset(2026, 12, 20, 18, 5, 0, TimeSpan.Zero);
        api.AddStorage("Core").AddFile("Memo", createdAtUtc: created, changedAtUtc: changed);
        var personalFiles = await LoadedAsync(api);

        await SelectAsync(personalFiles, "Memo");

        Assert.Equal(($"Created: {Local(created)}", $"Last changed: {Local(changed)}"),
            (personalFiles.NodeCreatedText, personalFiles.NodeChangedText));
    }

    [Fact]
    public async Task SelectingAFolderShowsWhenItWasLastChanged()
    {
        var api = new FakeStorageApi();
        var changed = new DateTimeOffset(2026, 12, 20, 18, 5, 0, TimeSpan.Zero);
        api.AddStorage("Core").AddFolder("Notes", changedAtUtc: changed);
        var personalFiles = await LoadedAsync(api);

        await SelectAsync(personalFiles, "Notes");

        Assert.Equal($"Last changed: {Local(changed)}", personalFiles.NodeChangedText);
    }

    [Fact]
    public async Task SelectingAFolderShowsNoBody()
    {
        var api = new FakeStorageApi();
        api.AddStorage("Core").AddFolder("Notes");
        var personalFiles = await LoadedAsync(api);

        await SelectAsync(personalFiles, "Notes");

        Assert.False(personalFiles.HasNodePreview);
    }

    [Fact]
    public async Task SelectingAFileShowsItsBody()
    {
        var api = new FakeStorageApi();
        api.AddStorage("Core").AddFile("Memo", body: "Hold **position**.");
        var personalFiles = await LoadedAsync(api);

        await SelectAsync(personalFiles, "Memo");

        Assert.Equal("Hold position.", PreviewText(personalFiles));
    }

    [Fact]
    public async Task FileShowsItsPicturesFromTheLibrary()
    {
        var api = new FakeStorageApi();
        var mediaId = Guid.NewGuid();
        api.AddStorage("Core").AddFile("Map", body: $"![Dock map](media:{mediaId:D})", mediaIds: mediaId);
        var personalFiles = await LoadedAsync(api);

        await SelectAsync(personalFiles, "Map");

        Assert.Equal([1, 2, 3], Assert.IsType<ContentPreviewPicture>(Assert.Single(personalFiles.NodePreview)).Content);
    }

    [Fact]
    public async Task VeryLongBodyIsShownWhole()
    {
        var api = new FakeStorageApi();
        var body = new string('x', 20_000);
        api.AddStorage("Core").AddFile("Long", body: body);
        var personalFiles = await LoadedAsync(api);

        await SelectAsync(personalFiles, "Long");

        Assert.Equal(body, PreviewText(personalFiles));
    }

    [Fact]
    public async Task FileGoneSinceTheTreeLoadedSaysItIsNotFound()
    {
        var api = new FakeStorageApi();
        var storage = api.AddStorage("Core");
        var memo = storage.AddFile("Memo");
        var personalFiles = await LoadedAsync(api);
        api.GetFailures[FakeStorageApi.FileHref(storage, memo)] = new ManagementApiException("errors.notFound", HttpStatusCode.NotFound);

        await SelectAsync(personalFiles, "Memo");

        Assert.Equal(("The requested information could not be found.", false), (personalFiles.StatusMessage, personalFiles.HasNodePreview));
    }

    [Fact]
    public async Task FailedLoadShowsTheErrorAndNoStorages()
    {
        var api = new FakeStorageApi();
        api.GetFailures[FakeStorageApi.StoragesHref] = new HttpRequestException("offline");

        var personalFiles = await LoadedAsync(api);

        Assert.Equal(("The network service is unavailable", false),
            (personalFiles.StatusMessage, personalFiles.HasStoragesPlaceholder));
    }

    [Theory]
    [InlineData(FakeStorageApi.KiraHref)]
    [InlineData(FakeStorageApi.StoragesHref)]
    public async Task ReloadIsOfferedAfterAFailedLoad(string failedHref)
    {
        var api = new FakeStorageApi();
        api.AddStorage("Core").AddFile("Memo");
        api.GetFailures[failedHref] = new HttpRequestException("offline");

        var personalFiles = await LoadedAsync(api);

        Assert.Equal((true, true), (personalFiles.HasCharacter, personalFiles.ReloadCommand.CanExecute(null)));
    }

    [Theory]
    [InlineData(FakeStorageApi.KiraHref)]
    [InlineData(FakeStorageApi.StoragesHref)]
    [InlineData("tree")]
    public async Task ReloadAfterAFailedLoadShowsTheTree(string failedHref)
    {
        var api = new FakeStorageApi();
        var core = api.AddStorage("Core");
        core.AddFile("Memo");
        var href = failedHref == "tree" ? FakeStorageApi.StorageHref(core) : failedHref;
        api.GetFailures[href] = new HttpRequestException("offline");
        var personalFiles = await LoadedAsync(api);
        api.GetFailures.Remove(href);

        await personalFiles.ReloadCommand.ExecuteAsync();

        Assert.Equal(["Memo"], personalFiles.TreeRoots.Select(node => node.Entry.Name));
    }

    [Fact]
    public async Task NoCharacterChosenOffersNoReload()
    {
        var personalFiles = await OpenedAsync(new FakeStorageApi());

        Assert.Equal((false, false), (personalFiles.HasCharacter, personalFiles.ReloadCommand.CanExecute(null)));
    }

    [Fact]
    public async Task SearchThatLosesTheChosenCharacterHidesReload()
    {
        var api = new FakeStorageApi();
        api.AddStorage("Core");
        var personalFiles = await LoadedAsync(api);
        var changed = new List<string?>();
        personalFiles.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        await SearchAsync(personalFiles, "Nobody");

        Assert.Contains(nameof(PersonalFilesScreenViewModel.HasCharacter), changed);
    }

    [Fact]
    public async Task FailedTreeLoadShowsNoTreeOfTheStorageChosenBefore()
    {
        var api = new FakeStorageApi();
        api.AddStorage("Core").AddFile("Memo");
        var crew = api.AddStorage("Crew");
        crew.AddFile("Orders");
        var personalFiles = await LoadedAsync(api);
        await ChooseAsync(personalFiles, "Core");
        api.GetFailures[FakeStorageApi.StorageHref(crew)] = new HttpRequestException("offline");

        await ChooseAsync(personalFiles, "Crew");

        Assert.Equal((false, false), (personalFiles.HasStorage, personalFiles.HasTree));
    }

    [Fact]
    public async Task ItalianLabelsAreUsed()
    {
        var api = new FakeStorageApi();
        api.AddStorage("Core", isOpen: false);

        var personalFiles = await LoadedAsync(api, "it");

        Assert.Equal(("File personali", "Core (chiuso) · Non ancora usato", "Questo Archivio non ha cartelle né file."),
            (personalFiles.Title, personalFiles.Storages[0].DisplayName, personalFiles.TreePlaceholder));
    }

    [Fact]
    public async Task ChangingTheLanguageTranslatesTheClosedTag()
    {
        var api = new FakeStorageApi();
        api.AddStorage("Core", isOpen: false);
        var personalFiles = await LoadedAsync(api);

        personalFiles.Locale = "it";

        Assert.Equal("Core (chiuso) · Non ancora usato", personalFiles.Storages[0].DisplayName);
    }

    [Fact]
    public async Task ViewOnlyReads()
    {
        var api = new FakeStorageApi();
        var storage = api.AddStorage("Core");
        storage.AddFile("Memo");
        var personalFiles = await LoadedAsync(api);
        await SelectAsync(personalFiles, "Memo");
        await personalFiles.ReloadCommand.ExecuteAsync();

        Assert.Equal(
            [nameof(IManagementApiClient.GetResourceAsync)],
            api.Client.ReceivedCalls().Select(call => call.GetMethodInfo().Name).Distinct());
    }

    private static FakeStorageApi TwoFilesApi()
    {
        var api = new FakeStorageApi();
        var storage = api.AddStorage("Core");
        storage.AddFile("Bravo", createdAtUtc: DateTimeOffset.UnixEpoch);
        storage.AddFile("Alpha", createdAtUtc: DateTimeOffset.UnixEpoch.AddDays(1));
        return api;
    }

    [Fact]
    public async Task StorageShowsItsLevel()
    {
        var api = new FakeStorageApi();
        api.AddStorage("Core").SetLevel(3);

        var personalFiles = await LoadedAsync(api);

        Assert.Equal(3, personalFiles.StorageLevel);
    }

    [Fact]
    public async Task ReaderSeesTheLevelAsText()
    {
        var api = new FakeStorageApi { IsAdministrator = false };
        api.AddStorage("Core").SetLevel(3);

        var personalFiles = await LoadedAsync(api);

        Assert.Equal((true, "Protection level: 3"), (personalFiles.IsLevelReadOnly, personalFiles.StorageLevelText));
    }

    [Fact]
    public async Task ReaderCannotSetTheLevel()
    {
        var api = new FakeStorageApi { IsAdministrator = false };
        api.AddStorage("Core");

        var personalFiles = await LoadedAsync(api);

        Assert.False(personalFiles.SetLevelCommand.CanExecute(null));
    }

    [Theory]
    [InlineData(5)]
    [InlineData(1)]
    [InlineData(0)]
    public async Task LevelIsRaisedLoweredAndCleared(int level)
    {
        var api = new FakeStorageApi();
        var storage = api.AddStorage("Core");
        storage.SetLevel(3);
        var personalFiles = await LoadedAsync(api);

        await SetLevelAsync(personalFiles, level);

        Assert.Equal(level, storage.Level);
    }

    [Fact]
    public async Task SavedLevelIsConfirmed()
    {
        var api = new FakeStorageApi();
        api.AddStorage("Core");
        var personalFiles = await LoadedAsync(api);

        await SetLevelAsync(personalFiles, 2);

        Assert.Equal("Level saved.", personalFiles.StatusMessage);
    }

    [Fact]
    public async Task LevelOfAnUnusedStorageShowsItsNewLabel()
    {
        var api = new FakeStorageApi();
        var storage = api.AddStorage("Core");
        var personalFiles = await LoadedAsync(api);

        await SetLevelAsync(personalFiles, 2);

        Assert.Equal($"Core · #{storage.StorageId:D}@core", personalFiles.SelectedStorage!.DisplayName);
    }

    [Fact]
    public async Task LevelChangedMeanwhileIsNotOverwritten()
    {
        var api = new FakeStorageApi();
        var storage = api.AddStorage("Core");
        var personalFiles = await LoadedAsync(api);
        storage.SetLevel(4);

        await SetLevelAsync(personalFiles, 2);

        Assert.Equal(4, storage.Level);
    }

    [Fact]
    public async Task LevelChangedMeanwhileIsShownWithTheReason()
    {
        var api = new FakeStorageApi();
        var storage = api.AddStorage("Core");
        var personalFiles = await LoadedAsync(api);
        storage.SetLevel(4);

        await SetLevelAsync(personalFiles, 2);

        Assert.Equal((4m, "Someone else changed this item. Reload it and try again."),
            (personalFiles.StorageLevel, personalFiles.StatusMessage));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(-1.0)]
    [InlineData(1.5)]
    public async Task LevelThatIsNoWholeNumberOfZeroOrMoreIsNotSent(double? level)
    {
        var api = new FakeStorageApi();
        api.AddStorage("Core");
        var personalFiles = await LoadedAsync(api);

        await SetLevelAsync(personalFiles, (decimal?)level);

        Assert.Empty(api.LevelsSent);
    }

    [Fact]
    public async Task AnotherStorageShowsItsOwnLevel()
    {
        var api = new FakeStorageApi();
        api.AddStorage("Core").SetLevel(3);
        api.AddStorage("Rim").SetLevel(1);
        var personalFiles = await LoadedAsync(api);
        await ChooseAsync(personalFiles, "Core");

        await ChooseAsync(personalFiles, "Rim");

        Assert.Equal(1, personalFiles.StorageLevel);
    }

    private static async Task SetLevelAsync(PersonalFilesScreenViewModel personalFiles, decimal? level)
    {
        personalFiles.StorageLevel = level;
        await personalFiles.SetLevelCommand.ExecuteAsync();
        await IdleAsync(personalFiles);
    }

    private static async Task<PersonalFilesScreenViewModel> OpenedAsync(FakeStorageApi api, string locale = "en")
    {
        var personalFiles = new PersonalFilesScreenViewModel(api.Client, new JsonLocalizer(), "http://localhost/api", locale,
            FakeStorageApi.CharactersHref);
        await personalFiles.LoadAsync();
        return personalFiles;
    }

    /// <summary>The screen with Kira found, and so chosen at once.</summary>
    private static async Task<PersonalFilesScreenViewModel> LoadedAsync(FakeStorageApi api, string locale = "en")
    {
        var personalFiles = await OpenedAsync(api, locale);
        await SearchAsync(personalFiles, "Kira");
        return personalFiles;
    }

    private static async Task SearchAsync(PersonalFilesScreenViewModel personalFiles, string text)
    {
        personalFiles.SearchText = text;
        await personalFiles.FindCharactersCommand.ExecuteAsync();
        await IdleAsync(personalFiles);
    }

    private static async Task ChooseCharacterAsync(PersonalFilesScreenViewModel personalFiles, string prefix)
    {
        personalFiles.SelectedCharacter = personalFiles.FoundCharacters.Single(character => character.DisplayName.StartsWith(prefix, StringComparison.Ordinal));
        await IdleAsync(personalFiles);
    }

    private static string Local(DateTimeOffset value) => value.ToLocalTime().ToString("g", CultureInfo.CurrentCulture);

    private static MainWindowViewModel CreateMainWindow(FakePlayerApi api) =>
        new(api, new NullSettingsStore(), new JsonLocalizer(), new FakeCatalogDialogs(), new FakeNetworkDialogs(), new FakePlayerDialogs(),
            new FakeCardTemplateDialogs(), new FakeLarpEventDialogs(), new FakeMessageDialogs(), new FakeNewsDialogs(),
            new SciFiLarpNetwork.Management.Tests.ViewModels.Items.FakeItemDialogs(), new SciFiLarpNetwork.Management.Tests.ViewModels.Substances.FakeSubstanceDialogs(), new SciFiLarpNetwork.Management.Tests.ViewModels.Datapads.FakeDatapadDialogs(),
            new FakeConditionDialogs(), new FakeEventPrintDialogs(),
            new FakeAdministratorAccountDialogs(), new FakeDeviceDialogs(), new FakeGameSettingsDialogs(), new FakeWorkbenchProductDialogs(), new FakeHackingPlugDialogs(), new ManagementSettings());

    private static async Task ChooseAsync(PersonalFilesScreenViewModel personalFiles, string networkName)
    {
        personalFiles.SelectedStorage = personalFiles.Storages.Single(storage => storage.DisplayName.StartsWith(networkName, StringComparison.Ordinal));
        await IdleAsync(personalFiles);
    }

    private static async Task SelectAsync(PersonalFilesScreenViewModel personalFiles, string name)
    {
        personalFiles.SelectedNode = personalFiles.TreeRoots.Single(node => node.Entry.Name == name);
        await IdleAsync(personalFiles);
    }

    /// <summary>Waits for the loads that a choice starts in the background.</summary>
    private static async Task IdleAsync(PersonalFilesScreenViewModel personalFiles)
    {
        for (var attempt = 0; personalFiles.IsBusy && attempt < 100; attempt++)
        {
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        await Task.Yield();
    }

    private static string[] Names(IEnumerable<ContentTreeNode> nodes) => [.. nodes.Select(node => node.Entry.Name)];

    private static string PreviewText(PersonalFilesScreenViewModel personalFiles) =>
        string.Concat(personalFiles.NodePreview.OfType<Common.ContentMarkdown.Blocks.ContentTextBlock>()
            .SelectMany(block => block.Inlines).Select(inline => inline.Text));
}
