using System.Globalization;
using System.Net;
using System.Text.Json;
using SciFiLarpNetwork.Management.Api;
using SciFiLarpNetwork.Management.Localization;
using SciFiLarpNetwork.Management.ViewModels.ContentTrees;
using SciFiLarpNetwork.Management.ViewModels.Datapads;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.Datapads;

public sealed class DatapadScreenViewModelTests
{
    [Fact]
    public async Task LoadListsDatapadsWithTheirAccessCode()
    {
        var api = new FakeDatapadApi();
        api.AddDatapad("Captain's log").AccessCode = "BRIDGE01";

        var screen = await LoadedScreenAsync(api);

        Assert.Equal(["Captain's log — BRIDGE01"], screen.Datapads.Select(datapad => datapad.DisplayName));
    }

    [Fact]
    public async Task ShowingArchivedDatapadsTagsThem()
    {
        var api = new FakeDatapadApi();
        api.AddDatapad("Old pad", isArchived: true).AccessCode = "OLD1";
        var screen = await LoadedScreenAsync(api);

        screen.ShowArchived = true;

        Assert.Equal(["Old pad (Archived) — OLD1"], screen.Datapads.Select(datapad => datapad.DisplayName));
    }

    [Fact]
    public async Task SearchListsOnlyMatchingDatapads()
    {
        var api = new FakeDatapadApi();
        api.AddDatapad("Captain's log");
        api.AddDatapad("Engine notes");
        var screen = await LoadedScreenAsync(api);

        screen.Search = "engine";
        await screen.SearchCommand.ExecuteAsync();

        Assert.Equal(["Engine notes"], screen.Datapads.Select(datapad => datapad.Name));
    }

    [Fact]
    public async Task SelectingADatapadShowsItsTreeWithFoldersFirstByName()
    {
        var api = new FakeDatapadApi();
        var datapad = api.AddDatapad("Captain's log");
        api.AddFile(datapad, "Alpha");
        var logs = api.AddFolder(datapad, "Logs");
        api.AddFolder(datapad, "Crew");
        api.AddFile(datapad, "Entry", logs);
        var screen = await LoadedScreenAsync(api);

        Select(screen, screen.Datapads[0]);

        Assert.Equal(["Crew (level 0)", "Logs (level 0)", "Alpha (level 0)"], screen.TreeRoots.Select(node => node.DisplayName));
        Assert.Equal(["Entry (level 0)"], screen.TreeRoots[1].Children.Select(node => node.DisplayName));
    }

    [Fact]
    public async Task SortingByCreationOrdersEachFolderByWhenItsItemsWereAdded()
    {
        var api = new FakeDatapadApi();
        var datapad = api.AddDatapad("Captain's log");
        api.AddFile(datapad, "Zulu");
        api.AddFolder(datapad, "Logs");
        api.AddFile(datapad, "Alpha");
        api.AddFolder(datapad, "Crew");
        var screen = await LoadedScreenAsync(api);
        Select(screen, screen.Datapads[0]);

        screen.SelectedSort = screen.SortChoices.Single(choice => choice.Sort == ContentTreeSort.CreatedAt);

        Assert.Equal(["Logs", "Crew", "Zulu", "Alpha"], screen.TreeRoots.Select(node => node.Entry.Name));
    }

    [Fact]
    public async Task OpenFoldersStayOpenAfterAChange()
    {
        var api = new FakeDatapadApi();
        var datapad = api.AddDatapad("Captain's log");
        var logs = api.AddFolder(datapad, "Logs");
        api.AddFolder(datapad, "Crew");
        api.AddFile(datapad, "Entry", logs);
        var dialogs = new FakeDatapadDialogs
        {
            OnFileEditor = async editor =>
            {
                editor.Name = "Orders";
                editor.PlaceIn(null);
                await editor.SaveCommand.ExecuteAsync();
            }
        };
        var screen = await LoadedScreenAsync(api, dialogs);
        Select(screen, screen.Datapads[0]);
        Node(screen, "Logs").IsExpanded = true;

        await screen.AddFileCommand.ExecuteAsync();

        Assert.Equal((true, false), (Node(screen, "Logs").IsExpanded, Node(screen, "Crew").IsExpanded));
    }

    [Fact]
    public async Task SelectingAFileShowsItsTextAndLevels()
    {
        var api = new FakeDatapadApi();
        var datapad = api.AddDatapad("Captain's log", hackingDifficulty: 2);
        api.AddFile(datapad, "Secret", body: "# Orders\n\nHold position.", encryptionLevel: 5);
        var screen = await LoadedScreenAsync(api);
        Select(screen, screen.Datapads[0]);

        screen.SelectedNode = Node(screen, "Secret");

        Assert.True(screen.HasNodePreview);
        Assert.NotEmpty(screen.NodePreview);
        Assert.Equal(("Encryption level 5; the folders above open at level 2.", true, "Secret (level 5) [own hack]"),
            (screen.NodeLevelText, screen.IsNodeGate, screen.SelectedNode!.DisplayName));
    }

    [Fact]
    public async Task NewDatapadWithABlankCodeIsSentOnceWithTheSameIdentifierAfterAFailure()
    {
        var api = new FakeDatapadApi();
        api.SubmitFailures["create-datapad"] = new HttpRequestException("offline");
        var dialogs = new FakeDatapadDialogs
        {
            OnDatapadEditor = async editor =>
            {
                editor.Name = "Captain's log";
                editor.HackingDifficulty = 3;
                await editor.SaveCommand.ExecuteAsync();
                await editor.SaveCommand.ExecuteAsync();
            }
        };
        var screen = await LoadedScreenAsync(api, dialogs);

        await screen.NewCommand.ExecuteAsync();

        var sent = api.Submissions.Where(submission => submission.ActionName == "create-datapad")
            .Select(submission => JsonDocument.Parse(submission.Body!).RootElement.GetProperty("datapadId").GetGuid())
            .ToArray();
        Assert.Equal(2, sent.Length);
        Assert.Equal(sent[0], sent[1]);
        Assert.Equal(("Captain's log", "CHOSEN42", 3), (api.Datapads.Single().Name, api.Datapads.Single().AccessCode,
            api.Datapads.Single().HackingDifficulty));
        Assert.Equal(api.Datapads.Single().Id, screen.SelectedDatapad?.DatapadId);
    }

    [Fact]
    public async Task EditingAfterSomeoneElseSavedKeepsTheTypedValuesAndSavesOnTheLatestVersion()
    {
        var api = new FakeDatapadApi();
        var datapad = api.AddDatapad("Captain's log");
        var localizer = new JsonLocalizer();
        string? firstError = null;
        var dialogs = new FakeDatapadDialogs
        {
            OnDatapadEditor = async editor =>
            {
                editor.Name = "Bridge log";
                api.BeforeSubmit["update-datapad"] = () =>
                {
                    datapad.Name = "Someone else's name";
                    datapad.Version++;
                };
                await editor.SaveCommand.ExecuteAsync();
                firstError = editor.ErrorMessage;
                await editor.SaveCommand.ExecuteAsync();
            }
        };
        var screen = await LoadedScreenAsync(api, dialogs);
        Select(screen, screen.Datapads[0]);

        await screen.EditCommand.ExecuteAsync();

        Assert.Equal(localizer.TranslateApiError("errors.concurrentChange", "en"), firstError);
        Assert.Equal(("Bridge log", true), (datapad.Name, dialogs.LastDatapadEditor!.IsSaved));
    }

    [Fact]
    public async Task AddedFolderGoesIntoTheSelectedFolderAndIsShownSelected()
    {
        var api = new FakeDatapadApi();
        var datapad = api.AddDatapad("Captain's log");
        var logs = api.AddFolder(datapad, "Logs");
        Guid? offeredParent = null;
        var dialogs = new FakeDatapadDialogs
        {
            OnFolderEditor = async editor =>
            {
                offeredParent = editor.Parent?.FolderId;
                editor.Name = "Deep";
                editor.EncryptionLevel = 4;
                await editor.SaveCommand.ExecuteAsync();
            }
        };
        var screen = await LoadedScreenAsync(api, dialogs);
        Select(screen, screen.Datapads[0]);
        screen.SelectedNode = Node(screen, "Logs");

        await screen.AddFolderCommand.ExecuteAsync();

        Assert.Equal(logs.Id, offeredParent);
        Assert.Equal((logs.Id, 4), (datapad.Folders.Single(folder => folder.Name == "Deep").ParentId,
            datapad.Folders.Single(folder => folder.Name == "Deep").EncryptionLevel));
        Assert.Equal(("Deep", true), (screen.SelectedNode?.Entry.Name, Node(screen, "Logs").IsExpanded));
    }

    [Fact]
    public async Task AFolderCannotBeMovedIntoItselfOrAFolderInsideIt()
    {
        var api = new FakeDatapadApi();
        var datapad = api.AddDatapad("Captain's log");
        var logs = api.AddFolder(datapad, "Logs");
        var old = api.AddFolder(datapad, "Old", logs);
        api.AddFolder(datapad, "Older", old);
        var crew = api.AddFolder(datapad, "Crew");
        api.AddFolder(datapad, "Medical", crew);
        var dialogs = new FakeDatapadDialogs();
        var screen = await LoadedScreenAsync(api, dialogs);
        Select(screen, screen.Datapads[0]);
        screen.SelectedNode = Node(screen, "Old");

        await screen.EditNodeCommand.ExecuteAsync();

        Assert.Equal(["(Top of the datapad)", "Crew", "Crew / Medical", "Logs"],
            dialogs.LastFolderEditor!.Parents.Select(parent => parent.DisplayName));
        Assert.Equal(logs.Id, dialogs.LastFolderEditor.Parent?.FolderId);
    }

    [Fact]
    public async Task MovingAFileSendsItsNewFolderTextAndVersion()
    {
        var api = new FakeDatapadApi();
        var datapad = api.AddDatapad("Captain's log");
        var crew = api.AddFolder(datapad, "Crew");
        var file = api.AddFile(datapad, "Roster", body: "Old text");
        string? loadedBody = null;
        var dialogs = new FakeDatapadDialogs
        {
            OnFileEditor = async editor =>
            {
                loadedBody = editor.BodyEditor.Body;
                editor.BodyEditor.Body = "New text";
                editor.PlaceIn(crew.Id);
                await editor.SaveCommand.ExecuteAsync();
            }
        };
        var screen = await LoadedScreenAsync(api, dialogs);
        Select(screen, screen.Datapads[0]);
        screen.SelectedNode = Node(screen, "Roster");

        await screen.EditNodeCommand.ExecuteAsync();

        Assert.Equal(("Roster", "Old text"), (dialogs.LastFileEditor!.Name, loadedBody));
        Assert.Equal((crew.Id, "New text", 2L), (file.ParentId, file.Body, file.Version));
        Assert.Equal(("Roster", true), (screen.SelectedNode?.Entry.Name, Node(screen, "Crew").IsExpanded));
    }

    [Fact]
    public async Task SavingAFileWaitsForAToolbarPress()
    {
        var api = new FakeDatapadApi();
        var file = api.AddFile(api.AddDatapad("Captain's log"), "Roster", body: "Kira");
        var dialogs = new FakeDatapadDialogs
        {
            OnFileEditor = editor =>
            {
                editor.BodyEditor.SelectionEnd = 4;
                return Task.WhenAll(editor.BodyEditor.BoldCommand.ExecuteAsync(), editor.SaveCommand.ExecuteAsync());
            }
        };
        var screen = await LoadedScreenAsync(api, dialogs);
        Select(screen, screen.Datapads[0]);
        screen.SelectedNode = Node(screen, "Roster");

        await screen.EditNodeCommand.ExecuteAsync();

        Assert.Equal("**Kira**", file.Body);
    }

    [Fact]
    public async Task EditingAFileSomeoneElseMovedIntoANewFolderKeepsItThere()
    {
        var api = new FakeDatapadApi();
        var datapad = api.AddDatapad("Captain's log");
        var file = api.AddFile(datapad, "Roster", body: "Old text");
        var dialogs = new FakeDatapadDialogs
        {
            OnFileEditor = async editor =>
            {
                editor.BodyEditor.Body = "New text";
                await editor.SaveCommand.ExecuteAsync();
            }
        };
        var screen = await LoadedScreenAsync(api, dialogs);
        Select(screen, screen.Datapads[0]);
        screen.SelectedNode = Node(screen, "Roster");
        var crew = api.AddFolder(datapad, "Crew");
        file.ParentId = crew.Id;
        file.Version++;

        await screen.EditNodeCommand.ExecuteAsync();

        Assert.Equal((crew.Id, "New text"), (file.ParentId, file.Body));
    }

    [Fact]
    public async Task AFractionalEncryptionLevelIsRefusedWithoutSendingAnything()
    {
        var api = new FakeDatapadApi();
        api.AddDatapad("Captain's log");
        var dialogs = new FakeDatapadDialogs
        {
            OnFolderEditor = async editor =>
            {
                editor.Name = "Logs";
                editor.EncryptionLevel = 1.5m;
                await editor.SaveCommand.ExecuteAsync();
            }
        };
        var screen = await LoadedScreenAsync(api, dialogs);
        Select(screen, screen.Datapads[0]);

        await screen.AddFolderCommand.ExecuteAsync();

        Assert.Equal(new JsonLocalizer().Translate("errors.invalidEncryptionLevel", "en"), dialogs.LastFolderEditor!.ErrorMessage);
        Assert.DoesNotContain(api.Submissions, submission => submission.ActionName == "add-datapad-folder");
    }

    [Fact]
    public async Task AFileWithoutTitleOrTextNamesBothMissingValues()
    {
        var api = new FakeDatapadApi();
        api.AddDatapad("Captain's log");
        var dialogs = new FakeDatapadDialogs { OnFileEditor = editor => editor.SaveCommand.ExecuteAsync() };
        var screen = await LoadedScreenAsync(api, dialogs);
        Select(screen, screen.Datapads[0]);
        var localizer = new JsonLocalizer();

        await screen.AddFileCommand.ExecuteAsync();

        Assert.Equal(
            $"{localizer.Translate("errors.invalidDatapadFileTitle", "en")}\n{localizer.Translate("errors.invalidDatapadFileBody", "en")}",
            dialogs.LastFileEditor!.ErrorMessage);
    }

    [Fact]
    public async Task AFileWithoutTitleOrTextIsNotSent()
    {
        var api = new FakeDatapadApi();
        api.AddDatapad("Captain's log");
        var dialogs = new FakeDatapadDialogs { OnFileEditor = editor => editor.SaveCommand.ExecuteAsync() };
        var screen = await LoadedScreenAsync(api, dialogs);
        Select(screen, screen.Datapads[0]);

        await screen.AddFileCommand.ExecuteAsync();

        Assert.DoesNotContain(api.Submissions, submission => submission.ActionName == "add-datapad-file");
    }

    [Fact]
    public async Task RemovingAFolderThatIsNotEmptyShowsWhy()
    {
        var api = new FakeDatapadApi();
        var datapad = api.AddDatapad("Captain's log");
        api.AddFile(datapad, "Entry", api.AddFolder(datapad, "Logs"));
        var screen = await LoadedScreenAsync(api);
        Select(screen, screen.Datapads[0]);
        screen.SelectedNode = Node(screen, "Logs");

        await screen.RemoveNodeCommand.ExecuteAsync();

        Assert.Equal(new JsonLocalizer().Translate("errors.datapadFolderNotEmpty", "en"), screen.StatusMessage);
        Assert.Single(datapad.Folders);
    }

    [Fact]
    public async Task RemovingAFileAsksFirstAndSendsItsVersion()
    {
        var api = new FakeDatapadApi();
        var datapad = api.AddDatapad("Captain's log");
        api.AddFile(datapad, "Entry").Version = 3;
        var dialogs = new FakeDatapadDialogs();
        var screen = await LoadedScreenAsync(api, dialogs);
        Select(screen, screen.Datapads[0]);
        screen.SelectedNode = Node(screen, "Entry");

        await screen.RemoveNodeCommand.ExecuteAsync();

        Assert.Contains("Entry", dialogs.LastConfirmation!.Message, StringComparison.Ordinal);
        Assert.Equal("{\"version\":3}", api.Submissions.Single(submission => submission.ActionName == "remove-datapad-file").Body);
        Assert.Empty(datapad.Files);
        Assert.Null(screen.SelectedNode);
    }

    [Fact]
    public async Task DecliningTheConfirmationRemovesNothing()
    {
        var api = new FakeDatapadApi();
        var datapad = api.AddDatapad("Captain's log");
        api.AddFolder(datapad, "Logs");
        var dialogs = new FakeDatapadDialogs { ConfirmResult = false };
        var screen = await LoadedScreenAsync(api, dialogs);
        Select(screen, screen.Datapads[0]);
        screen.SelectedNode = Node(screen, "Logs");

        await screen.RemoveNodeCommand.ExecuteAsync();

        Assert.Single(datapad.Folders);
    }

    [Theory]
    [InlineData("en", "1", "Print 1 new card? The card is a new copy with its own QR code.")]
    [InlineData("en", "2", "Print 2 new cards? Each card is a new copy with its own QR code.")]
    [InlineData("it", "1", "Stampare 1 nuovo cartellino? Il cartellino è una nuova copia con il proprio codice QR.")]
    [InlineData("it", "2", "Stampare 2 nuovi cartellini? Ogni cartellino è una nuova copia con il proprio codice QR.")]
    public async Task PrintConfirmationFitsTheCardCount(string locale, string copies, string expected)
    {
        var api = new FakeDatapadApi();
        api.AddDatapad("Captain's log");
        var dialogs = new FakeDatapadDialogs();
        var screen = await LoadedScreenAsync(api, dialogs, locale);
        Select(screen, screen.Datapads[0]);
        screen.CopiesPerDatapadText = copies;

        await screen.PrintCommand.ExecuteAsync();

        Assert.Equal(expected, dialogs.LastConfirmation!.Message);
    }

    [Fact]
    public async Task PrintIsReportedEvenWhenTheReloadFails()
    {
        var api = new FakeDatapadApi();
        api.AddDatapad("Captain's log");
        var screen = await LoadedScreenAsync(api, new FakeDatapadDialogs());
        Select(screen, screen.Datapads[0]);
        api.LoadFailure = new HttpRequestException("offline");

        await screen.PrintCommand.ExecuteAsync();

        Assert.Equal(
            "The copies were made and their cards opened."
            + " The details could not be loaded again. Select another entry, then come back to this one.",
            screen.StatusMessage);
    }

    [Fact]
    public async Task PrintedCardsAreOpenedEvenWhenTheReloadFails()
    {
        var api = new FakeDatapadApi();
        api.AddDatapad("Captain's log");
        var dialogs = new FakeDatapadDialogs();
        var screen = await LoadedScreenAsync(api, dialogs);
        Select(screen, screen.Datapads[0]);
        api.LoadFailure = new HttpRequestException("offline");

        await screen.PrintCommand.ExecuteAsync();

        Assert.Single(dialogs.OpenedPdfs);
    }

    [Fact]
    public async Task PrintingAgainAfterNoAnswerResendsTheSamePrint()
    {
        var api = new FakeDatapadApi();
        api.AddDatapad("Captain's log");
        api.SubmitFailures["print-datapad-cards"] = new HttpRequestException("offline");
        var dialogs = new FakeDatapadDialogs();
        var screen = await LoadedScreenAsync(api, dialogs);
        Select(screen, screen.Datapads[0]);
        screen.CopiesPerDatapadText = "2";

        await screen.PrintCommand.ExecuteAsync();
        await screen.PrintCommand.ExecuteAsync();

        var printIds = api.Submissions.Where(submission => submission.ActionName == "print-datapad-cards")
            .Select(submission => JsonDocument.Parse(submission.Body!).RootElement.GetProperty("printId").GetGuid())
            .ToArray();
        Assert.Equal(2, printIds.Length);
        Assert.Equal(printIds[0], printIds[1]);
        Assert.Equal(["datapad-cards.pdf"], dialogs.OpenedPdfs.Select(pdf => pdf.FileName));
        Assert.Equal(2, screen.Copies.Count);
        Assert.Equal("The copies were made and their cards opened.", screen.StatusMessage);
    }

    [Fact]
    public async Task DeactivatingACopyAsksFirst()
    {
        var api = new FakeDatapadApi();
        var copy = api.AddCopy(api.AddDatapad("Captain's log"));
        var dialogs = new FakeDatapadDialogs();
        var screen = await LoadedScreenAsync(api, dialogs);
        Select(screen, screen.Datapads[0]);
        screen.SelectedCopy = screen.Copies.Single();

        await screen.ToggleCopyActiveCommand.ExecuteAsync();

        Assert.False(copy.IsActive);
        Assert.Contains(copy.Id.ToString("N"), dialogs.LastConfirmation!.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("en", "Only this card's QR code stops working. The access code printed on the card still opens the "
        + "datapad until you change the datapad's access code. Every other active card still opens it by QR code until "
        + "you deactivate that card too.")]
    [InlineData("it", "Smette di funzionare solo il codice QR di questo cartellino. Il codice di accesso stampato sul "
        + "cartellino apre ancora il datapad finché non cambi il codice di accesso del datapad. Ogni altro cartellino "
        + "attivo lo apre ancora con il codice QR finché non disattivi anche quello.")]
    public async Task DeactivatingACopySaysWhatStillOpensTheDatapad(string locale, string expected)
    {
        var api = new FakeDatapadApi();
        api.AddCopy(api.AddDatapad("Captain's log"));
        var dialogs = new FakeDatapadDialogs();
        var screen = await LoadedScreenAsync(api, dialogs, locale);
        Select(screen, screen.Datapads[0]);
        screen.SelectedCopy = screen.Copies.Single();

        await screen.ToggleCopyActiveCommand.ExecuteAsync();

        Assert.EndsWith(expected, dialogs.LastConfirmation!.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false, "Read-only")]
    [InlineData(true, "Read-write")]
    public async Task TheDetailsSayWhatPlayersCanDo(bool isReadWrite, string expected)
    {
        var api = new FakeDatapadApi();
        api.AddDatapad("Captain's log").IsReadWrite = isReadWrite;
        var screen = await LoadedScreenAsync(api);

        Select(screen, screen.Datapads[0]);

        Assert.Equal(expected, screen.DetailAccessText);
    }

    [Fact]
    public async Task ANewDatapadIsReadOnlyUnlessChosenOtherwise()
    {
        var api = new FakeDatapadApi();
        var screen = await LoadedScreenAsync(api, new FakeDatapadDialogs
        {
            OnDatapadEditor = editor =>
            {
                editor.Name = "Drive";
                return editor.SaveCommand.ExecuteAsync();
            }
        });

        await screen.NewCommand.ExecuteAsync();

        Assert.False(api.Datapads.Single().IsReadWrite);
    }

    [Fact]
    public async Task ChoosingReadWriteInTheDialogSavesIt()
    {
        var api = new FakeDatapadApi();
        var datapad = api.AddDatapad("Captain's log");
        var screen = await LoadedScreenAsync(api, new FakeDatapadDialogs
        {
            OnDatapadEditor = editor =>
            {
                editor.IsReadWrite = true;
                return editor.SaveCommand.ExecuteAsync();
            }
        });
        Select(screen, screen.Datapads[0]);

        await screen.EditCommand.ExecuteAsync();

        Assert.True(datapad.IsReadWrite);
    }

    [Fact]
    public async Task EditingAReadWriteDatapadKeepsItReadWrite()
    {
        var api = new FakeDatapadApi();
        var datapad = api.AddDatapad("Captain's log");
        datapad.IsReadWrite = true;
        var screen = await LoadedScreenAsync(api, new FakeDatapadDialogs { OnDatapadEditor = editor => editor.SaveCommand.ExecuteAsync() });
        Select(screen, screen.Datapads[0]);

        await screen.EditCommand.ExecuteAsync();

        Assert.True(datapad.IsReadWrite);
    }

    [Fact]
    public async Task DeletedItemsAreNotInTheTreeAtFirst()
    {
        var api = new FakeDatapadApi();
        api.AddDeletedFile(api.AddDatapad("Captain's log"), "Orders");
        var screen = await LoadedScreenAsync(api);

        Select(screen, screen.Datapads[0]);

        Assert.Empty(screen.TreeRoots);
    }

    [Theory]
    [InlineData("en", "Orders (level 0) — Deleted by Kira on ")]
    [InlineData("it", "Orders (livello 0) — Eliminato da Kira il ")]
    public async Task ShowDeletedAddsThemMarkedWithWhoAndWhen(string locale, string expected)
    {
        var api = new FakeDatapadApi();
        var datapad = api.AddDatapad("Captain's log");
        var deleted = api.AddDeletedFile(datapad, "Orders", api.AddFolder(datapad, "Logs"));
        var screen = await LoadedScreenAsync(api, locale: locale);
        Select(screen, screen.Datapads[0]);

        screen.ShowDeleted = true;

        Assert.Equal((true, expected + deleted.DeletedAtUtc.ToLocalTime().ToString("g", CultureInfo.CurrentCulture)),
            (screen.TreeRoots.Single().Children.Single().IsDeleted, screen.TreeRoots.Single().Children.Single().DisplayName));
    }

    [Fact]
    public async Task HidingDeletedItemsTakesThemOutOfTheTree()
    {
        var api = new FakeDatapadApi();
        api.AddDeletedFile(api.AddDatapad("Captain's log"), "Orders");
        var screen = await LoadedScreenAsync(api);
        Select(screen, screen.Datapads[0]);
        screen.ShowDeleted = true;

        screen.ShowDeleted = false;

        Assert.Empty(screen.TreeRoots);
    }

    [Fact]
    public async Task ADeletedItemCanBeRestoredButNotEditedOrRemoved()
    {
        var screen = await ScreenWithDeletedFileAsync(new FakeDatapadApi(), new FakeDatapadDialogs());

        Assert.Equal((true, false, false),
            (screen.RestoreNodeCommand.CanExecute(null), screen.EditNodeCommand.CanExecute(null), screen.RemoveNodeCommand.CanExecute(null)));
    }

    [Fact]
    public async Task ReadersSeeWhoDeletedAnItemButCannotRestoreIt()
    {
        var screen = await ScreenWithDeletedFileAsync(new FakeDatapadApi { CanWrite = false }, new FakeDatapadDialogs());

        Assert.Equal((true, false, false), (screen.IsNodeDeleted, screen.CanRestoreNode, screen.RestoreNodeCommand.CanExecute(null)));
    }

    [Fact]
    public async Task RestoringBringsTheItemBackAndSelectsIt()
    {
        var api = new FakeDatapadApi();
        var screen = await ScreenWithDeletedFileAsync(api, new FakeDatapadDialogs());

        await screen.RestoreNodeCommand.ExecuteAsync();

        Assert.Equal(("Orders", false, "“Orders” is back."), (screen.SelectedNode?.Entry.Name, screen.IsNodeDeleted, screen.StatusMessage));
    }

    [Fact]
    public async Task RestoringAsksWithoutLevelsWhenTheProtectionStays()
    {
        var dialogs = new FakeDatapadDialogs();
        var screen = await ScreenWithDeletedFileAsync(new FakeDatapadApi(), dialogs, deletedLevel: 3, restoredLevel: 3);

        await screen.RestoreNodeCommand.ExecuteAsync();

        Assert.Equal("Restore “Orders”?", dialogs.LastConfirmation!.Message);
    }

    [Theory]
    [InlineData("en", "“Orders” was protected at level 6 when it was deleted. Restored now, it will be at level 2. Restore it?")]
    [InlineData("it", null)]
    public async Task RestoringALessProtectedItemShowsBothLevels(string locale, string? expected)
    {
        var dialogs = new FakeDatapadDialogs();
        var screen = await ScreenWithDeletedFileAsync(new FakeDatapadApi(), dialogs, deletedLevel: 6, restoredLevel: 2, locale);

        await screen.RestoreNodeCommand.ExecuteAsync();

        Assert.Equal(
            expected ?? string.Format(CultureInfo.CurrentCulture, new JsonLocalizer().Translate("datapads.restoreLowersLevel", "it"), "Orders", 6, 2),
            dialogs.LastConfirmation!.Message);
    }

    [Fact]
    public async Task NothingIsRestoredWhenTheQuestionIsRefused()
    {
        var api = new FakeDatapadApi();
        var screen = await ScreenWithDeletedFileAsync(api, new FakeDatapadDialogs { ConfirmResult = false }, deletedLevel: 6, restoredLevel: 2);

        await screen.RestoreNodeCommand.ExecuteAsync();

        Assert.DoesNotContain(api.Submissions, submission => submission.ActionName == "restore-datapad-item");
    }

    [Fact]
    public async Task ALevelThatDropsBeforeTheRestoreIsAskedAboutAgain()
    {
        var api = new FakeDatapadApi();
        var dialogs = new FakeDatapadDialogs();
        var screen = await ScreenWithDeletedFileAsync(api, dialogs, deletedLevel: 6, restoredLevel: 6);
        api.BeforeSubmit["restore-datapad-item"] = () => api.Datapads[0].Deleted[0].RestoredEffectiveLevel = 1;

        await screen.RestoreNodeCommand.ExecuteAsync();

        Assert.Contains("it will be at level 1", dialogs.LastConfirmation!.Message, StringComparison.Ordinal);
        Assert.Empty(api.Datapads[0].Deleted);
    }

    [Fact]
    public async Task AnItemSomeoneElseRestoredIsShownAsItIsNow()
    {
        var api = new FakeDatapadApi();
        var screen = await ScreenWithDeletedFileAsync(api, new FakeDatapadDialogs());
        api.Datapads[0].Deleted.Clear();

        await screen.RestoreNodeCommand.ExecuteAsync();

        Assert.Equal((0, new JsonLocalizer().Translate("errors.concurrentChange", "en")), (screen.TreeRoots.Count, screen.StatusMessage));
    }

    [Fact]
    public async Task RestoringIntoAFullDatapadSaysWhyItFailed()
    {
        var api = new FakeDatapadApi();
        var screen = await ScreenWithDeletedFileAsync(api, new FakeDatapadDialogs());
        api.SubmitFailures["restore-datapad-item"] = new ManagementApiException("errors.tooManyDatapadItems", HttpStatusCode.Conflict);

        await screen.RestoreNodeCommand.ExecuteAsync();

        Assert.Equal(new JsonLocalizer().Translate("errors.tooManyDatapadItems", "en"), screen.StatusMessage);
    }

    [Fact]
    public async Task ReadersCanBrowseButNotChange()
    {
        var api = new FakeDatapadApi { CanWrite = false };
        var datapad = api.AddDatapad("Captain's log");
        api.AddFolder(datapad, "Logs");
        var screen = await LoadedScreenAsync(api);
        Select(screen, screen.Datapads[0]);
        screen.SelectedNode = Node(screen, "Logs");

        Assert.Equal((false, false, false, false, false, false, true),
            (screen.CanWrite, screen.NewCommand.CanExecute(null), screen.EditCommand.CanExecute(null),
                screen.AddFolderCommand.CanExecute(null), screen.EditNodeCommand.CanExecute(null),
                screen.PrintCommand.CanExecute(null), screen.PreviewCommand.CanExecute(null)));
    }

    [Fact]
    public async Task ItalianLabelsNameTheScreen()
    {
        var screen = await LoadedScreenAsync(new FakeDatapadApi(), locale: "it");

        Assert.Equal(("Cartelle e file", "Aggiungi cartella", "Per nome"),
            (screen.TreeHeading, screen.AddFolderLabel, screen.SortChoices[0].DisplayName));
    }

    private static async Task<DatapadScreenViewModel> ScreenWithDeletedFileAsync(FakeDatapadApi api, FakeDatapadDialogs dialogs,
        int deletedLevel = 0, int restoredLevel = 0, string locale = "en")
    {
        api.AddDeletedFile(api.AddDatapad("Captain's log"), "Orders", deletedLevel: deletedLevel, restoredLevel: restoredLevel);
        var screen = await LoadedScreenAsync(api, dialogs, locale);
        Select(screen, screen.Datapads[0]);
        screen.ShowDeleted = true;
        screen.SelectedNode = Node(screen, "Orders");
        return screen;
    }

    private static async Task<DatapadScreenViewModel> LoadedScreenAsync(FakeDatapadApi api, FakeDatapadDialogs? dialogs = null,
        string locale = "en")
    {
        var screen = new DatapadScreenViewModel(api, new JsonLocalizer(), dialogs ?? new FakeDatapadDialogs(),
            "http://localhost:5000/api", locale, FakeDatapadApi.DatapadsHref);
        await screen.LoadAsync();
        return screen;
    }

    /// <summary>Clicks one row, as the list does: it becomes the shown datapad and the only one to print.</summary>
    private static void Select(DatapadScreenViewModel screen, DatapadListItem datapad)
    {
        screen.SelectedDatapad = datapad;
        screen.SelectedDatapads.Add(datapad);
    }

    private static ContentTreeNode Node(DatapadScreenViewModel screen, string name)
    {
        var pending = new Stack<ContentTreeNode>(screen.TreeRoots);
        while (pending.TryPop(out var node))
        {
            if (node.Entry.Name == name)
            {
                return node;
            }

            foreach (var child in node.Children)
            {
                pending.Push(child);
            }
        }

        throw new InvalidOperationException($"The tree shows no item named {name}.");
    }
}
