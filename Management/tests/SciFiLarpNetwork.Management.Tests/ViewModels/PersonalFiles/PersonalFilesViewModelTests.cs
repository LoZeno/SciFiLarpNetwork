using System.Net;
using NSubstitute;
using SciFiLarpNetwork.Management.Api;
using SciFiLarpNetwork.Management.Localization;
using SciFiLarpNetwork.Management.ViewModels.ContentBodies.Preview;
using SciFiLarpNetwork.Management.ViewModels.ContentTrees;
using SciFiLarpNetwork.Management.ViewModels.PersonalFiles;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.PersonalFiles;

public sealed class PersonalFilesViewModelTests
{
    [Fact]
    public async Task TitleNamesTheCharacter()
    {
        var personalFiles = await LoadedAsync(new FakeStorageApi());

        Assert.Equal("Personal files of Kira", personalFiles.Title);
    }

    [Fact]
    public async Task StoragesAreListedByNetworkWithClosedOnesMarked()
    {
        var api = new FakeStorageApi();
        api.AddStorage("Core");
        api.AddStorage("Crew", isOpen: false);

        var personalFiles = await LoadedAsync(api);

        Assert.Equal(["Core", "Crew (closed)"], personalFiles.Storages.Select(storage => storage.DisplayName));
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

        Assert.Contains(nameof(PersonalFilesViewModel.HasStoragePlaceholder), changed);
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

    [Fact]
    public async Task SelectingAFolderShowsItsLevelAndGate()
    {
        var api = new FakeStorageApi();
        api.AddStorage("Core").AddFolder("Vault", encryptionLevel: 3);
        var personalFiles = await LoadedAsync(api);

        await SelectAsync(personalFiles, "Vault");

        Assert.Equal(("Vault", "Encryption level 3; the folders above open at level 0.", true),
            (personalFiles.NodeName, personalFiles.NodeLevelText, personalFiles.IsNodeGate));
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

        Assert.Equal(("File personali di Kira", "Core (chiuso)", "Questo Archivio non ha cartelle né file."),
            (personalFiles.Title, personalFiles.Storages[0].DisplayName, personalFiles.TreePlaceholder));
    }

    [Fact]
    public async Task ChangingTheLanguageTranslatesTheClosedTag()
    {
        var api = new FakeStorageApi();
        api.AddStorage("Core", isOpen: false);
        var personalFiles = await LoadedAsync(api);

        personalFiles.Locale = "it";

        Assert.Equal("Core (chiuso)", personalFiles.Storages[0].DisplayName);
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

    private static async Task<PersonalFilesViewModel> LoadedAsync(FakeStorageApi api, string locale = "en")
    {
        var personalFiles = new PersonalFilesViewModel(api.Client, new JsonLocalizer(), "http://localhost/api", locale,
            FakeStorageApi.StoragesHref, "Kira");
        await personalFiles.LoadAsync();
        return personalFiles;
    }

    private static async Task ChooseAsync(PersonalFilesViewModel personalFiles, string networkName)
    {
        personalFiles.SelectedStorage = personalFiles.Storages.Single(storage => storage.DisplayName.StartsWith(networkName, StringComparison.Ordinal));
        await IdleAsync(personalFiles);
    }

    private static async Task SelectAsync(PersonalFilesViewModel personalFiles, string name)
    {
        personalFiles.SelectedNode = personalFiles.TreeRoots.Single(node => node.Entry.Name == name);
        await IdleAsync(personalFiles);
    }

    /// <summary>Waits for the loads that a choice starts in the background.</summary>
    private static async Task IdleAsync(PersonalFilesViewModel personalFiles)
    {
        for (var attempt = 0; personalFiles.IsBusy && attempt < 100; attempt++)
        {
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        await Task.Yield();
    }

    private static string[] Names(IEnumerable<ContentTreeNode> nodes) => [.. nodes.Select(node => node.Entry.Name)];

    private static string PreviewText(PersonalFilesViewModel personalFiles) =>
        string.Concat(personalFiles.NodePreview.OfType<Common.ContentMarkdown.Blocks.ContentTextBlock>()
            .SelectMany(block => block.Inlines).Select(inline => inline.Text));
}
