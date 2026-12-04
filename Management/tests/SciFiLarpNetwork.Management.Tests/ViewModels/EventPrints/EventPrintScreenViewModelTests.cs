using System.Globalization;
using System.Net;
using SciFiLarpNetwork.Management.Api;
using SciFiLarpNetwork.Management.Localization;
using SciFiLarpNetwork.Management.Tests.TestDoubles;
using SciFiLarpNetwork.Management.ViewModels.EventPrints;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.EventPrints;

public sealed class EventPrintScreenViewModelTests
{
    private const string Stamp = "20261204-131600";

    /// <summary>The stamp of the next reading of the clock, one minute after <see cref="Stamp"/>.</summary>
    private const string NextStamp = "20261204-131700";

    private const string Replaced =
        "Items: new copies were made. Deactivate the copies in these old files on the item, substance or datapad screen, then discard them:";

    [Fact]
    public async Task EventsAreListedWithoutArchivedOnes()
    {
        var api = new FakeEventPrintApi();
        api.AddEvent("Fort weekend");
        api.AddEvent("Old raid", isArchived: true);
        api.AddEvent("Moon base", status: "closed");

        var screen = await LoadedScreenAsync(api);

        Assert.Equal(["#1 Fort weekend · 2026-12-05 – 2026-12-06 (Open)", "#3 Moon base · 2026-12-05 – 2026-12-06 (Closed)"],
            screen.Events.Select(item => item.DisplayName));
    }

    [Fact]
    public async Task NextPageShowsTheFollowingEvents()
    {
        var api = new FakeEventPrintApi { PageSize = 1 };
        api.AddEvent("Fort weekend");
        api.AddEvent("Moon base");
        var screen = await LoadedScreenAsync(api);

        await screen.NextCommand.ExecuteAsync();

        Assert.Equal(["#2 Moon base · 2026-12-05 – 2026-12-06 (Open)"], screen.Events.Select(item => item.DisplayName));
    }

    [Fact]
    public async Task NoEventIsSelectedAtFirst()
    {
        var api = new FakeEventPrintApi();
        api.AddEvent("Fort weekend");

        var screen = await LoadedScreenAsync(api);

        Assert.Equal("Select an event to see its print list.", screen.EntriesPlaceholder);
    }

    [Fact]
    public async Task SelectedEventShowsTheFourGroupsWithTheirCounts()
    {
        var api = new FakeEventPrintApi();
        var larpEvent = api.AddEvent("Fort weekend");
        FakeEventPrintApi.Put(larpEvent, api.AddSubject("item", "Medkit"), 3);
        FakeEventPrintApi.Put(larpEvent, api.AddSubject("substance", "Root", role: "ingredient"), 2);
        var screen = await LoadedScreenAsync(api);

        await SelectEventAsync(screen, 0);

        Assert.Equal(
            [
                "Items · Entries: 1, cards: 3, files: 1", "Ingredients · Entries: 1, cards: 2, files: 1",
                "Substances · Entries: 0, cards: 0, files: 0", "Datapads · Entries: 0, cards: 0, files: 0"
            ],
            screen.Groups.Select(group => group.DisplayName));
    }

    [Fact]
    public async Task EntriesShowTheirTypeCopiesAndArchivedMark()
    {
        var api = new FakeEventPrintApi();
        var larpEvent = api.AddEvent("Fort weekend");
        var tools = api.AddType("item", "Tool");
        FakeEventPrintApi.Put(larpEvent, api.AddSubject("item", "Scanner", tools, isArchived: true), 1);
        FakeEventPrintApi.Put(larpEvent, api.AddSubject("item", "Medkit", tools), 3);
        var screen = await LoadedScreenAsync(api);

        await SelectEventAsync(screen, 0);

        Assert.Equal(["Medkit · Tool · Copies: 3", "Scanner · Tool · Copies: 1 (Archived, left out of prints)"],
            screen.Entries.Select(entry => entry.DisplayName));
    }

    [Fact]
    public async Task SelectingAGroupShowsItsEntries()
    {
        var api = new FakeEventPrintApi();
        var larpEvent = api.AddEvent("Fort weekend");
        FakeEventPrintApi.Put(larpEvent, api.AddSubject("item", "Medkit"), 3);
        FakeEventPrintApi.Put(larpEvent, api.AddSubject("datapad", "Log"), 2);
        var screen = await LoadedScreenAsync(api);
        await SelectEventAsync(screen, 0);

        screen.SelectedGroup = screen.Groups[3];

        Assert.Equal(["Log · AAA111 · Copies: 2"], screen.Entries.Select(entry => entry.DisplayName));
    }

    [Fact]
    public async Task EmptyGroupSaysSo()
    {
        var api = new FakeEventPrintApi();
        api.AddEvent("Fort weekend");
        var screen = await LoadedScreenAsync(api);

        await SelectEventAsync(screen, 0);

        Assert.Equal("This group is empty.", screen.EntriesPlaceholder);
    }

    [Fact]
    public async Task ReaderCanPreviewButNotChangeOrPrint()
    {
        var api = new FakeEventPrintApi { CanWrite = false };
        var larpEvent = api.AddEvent("Fort weekend");
        FakeEventPrintApi.Put(larpEvent, api.AddSubject("item", "Medkit"), 3);
        var screen = await LoadedScreenAsync(api);

        await SelectEventAsync(screen, 0);

        Assert.Equal((false, false, true), (screen.AddCommand.CanExecute(null), screen.PrintCommand.CanExecute(null),
            screen.PreviewCommand.CanExecute(null)));
    }

    [Fact]
    public async Task ClosedEventCanBePrintedButNotChanged()
    {
        var api = new FakeEventPrintApi();
        api.AddEvent("Fort weekend", status: "closed");
        var screen = await LoadedScreenAsync(api);

        await SelectEventAsync(screen, 0);

        Assert.Equal((false, true, "This event is closed: its print list can no longer change, but it can still be printed."),
            (screen.CanEdit, screen.PrintCommand.CanExecute(null), screen.ListNote));
    }

    [Fact]
    public async Task AddedSubjectIsShownAndSelected()
    {
        var api = new FakeEventPrintApi();
        api.AddEvent("Fort weekend");
        api.AddSubject("item", "Medkit");
        var dialogs = new FakeEventPrintDialogs { OnEntryEditor = editor => ChooseAsync(editor, 0, "med", 4) };
        var screen = await LoadedScreenAsync(api, dialogs);
        await SelectEventAsync(screen, 0);

        await screen.AddCommand.ExecuteAsync();

        Assert.Equal("Medkit · Copies: 4", screen.SelectedEntry?.DisplayName);
    }

    [Fact]
    public async Task AddedSubjectIsSentWithItsKindAndCopies()
    {
        var api = new FakeEventPrintApi();
        api.AddEvent("Fort weekend");
        var root = api.AddSubject("substance", "Root", role: "ingredient");
        var dialogs = new FakeEventPrintDialogs { OnEntryEditor = editor => ChooseAsync(editor, 1, "root", 2) };
        var screen = await LoadedScreenAsync(api, dialogs);
        await SelectEventAsync(screen, 0);

        await screen.AddCommand.ExecuteAsync();

        Assert.Equal(("set-print-entry", $$"""{"kind":"substance","subjectId":"{{root.Id:D}}","copies":2}"""), api.Submissions.Single());
    }

    [Fact]
    public async Task FailedAddStaysInTheDialogWithTheError()
    {
        var api = new FakeEventPrintApi();
        api.AddEvent("Fort weekend");
        api.AddSubject("item", "Medkit");
        api.SubmitFailures["set-print-entry"] = new ManagementApiException("errors.printListEventClosed", HttpStatusCode.Conflict);
        var dialogs = new FakeEventPrintDialogs { OnEntryEditor = editor => ChooseAsync(editor, 0, string.Empty, 1) };
        var screen = await LoadedScreenAsync(api, dialogs);
        await SelectEventAsync(screen, 0);

        await screen.AddCommand.ExecuteAsync();

        Assert.Equal("The event is closed. Reopen it to change its print list.", dialogs.LastEntryEditor?.ErrorMessage);
    }

    [Fact]
    public async Task AddDialogShowsTheCountOfASubjectAlreadyOnTheList()
    {
        var api = new FakeEventPrintApi();
        var larpEvent = api.AddEvent("Fort weekend");
        FakeEventPrintApi.Put(larpEvent, api.AddSubject("item", "Medkit"), 7);
        var dialogs = new FakeEventPrintDialogs
        {
            OnEntryEditor = async editor =>
            {
                editor.SelectedKind = editor.Kinds[0];
                await editor.SearchCommand.ExecuteAsync();
                editor.SelectedSubject = editor.Subjects[0];
            }
        };
        var screen = await LoadedScreenAsync(api, dialogs);
        await SelectEventAsync(screen, 0);

        await screen.AddCommand.ExecuteAsync();

        Assert.Equal((7m, "Already on the list. Copies: 7. Saving replaces the count."),
            (dialogs.LastEntryEditor!.Copies, dialogs.LastEntryEditor.CurrentCopiesText));
    }

    [Fact]
    public async Task ChangedCopiesReplaceTheCount()
    {
        var api = new FakeEventPrintApi();
        var larpEvent = api.AddEvent("Fort weekend");
        FakeEventPrintApi.Put(larpEvent, api.AddSubject("item", "Medkit"), 3);
        var dialogs = new FakeEventPrintDialogs
        {
            OnEntryEditor = async editor =>
            {
                editor.Copies = 9;
                await editor.SaveCommand.ExecuteAsync();
            }
        };
        var screen = await LoadedScreenAsync(api, dialogs);
        await SelectEventAsync(screen, 0);
        screen.SelectedEntry = screen.Entries[0];

        await screen.ChangeCopiesCommand.ExecuteAsync();

        Assert.Equal(["Medkit · Copies: 9"], screen.Entries.Select(entry => entry.DisplayName));
    }

    [Fact]
    public async Task ArchivedEntryCopiesCannotChange()
    {
        var api = new FakeEventPrintApi();
        var larpEvent = api.AddEvent("Fort weekend");
        FakeEventPrintApi.Put(larpEvent, api.AddSubject("item", "Medkit", isArchived: true), 3);
        var screen = await LoadedScreenAsync(api);
        await SelectEventAsync(screen, 0);

        screen.SelectedEntry = screen.Entries[0];

        Assert.False(screen.ChangeCopiesCommand.CanExecute(null));
    }

    [Fact]
    public async Task ConfirmedRemoveTakesTheEntryOffTheList()
    {
        var api = new FakeEventPrintApi();
        var larpEvent = api.AddEvent("Fort weekend");
        FakeEventPrintApi.Put(larpEvent, api.AddSubject("item", "Medkit"), 3);
        var screen = await LoadedScreenAsync(api);
        await SelectEventAsync(screen, 0);
        screen.SelectedEntry = screen.Entries[0];

        await screen.RemoveCommand.ExecuteAsync();

        Assert.Empty(screen.Entries);
    }

    [Fact]
    public async Task RemoveAsksWithTheEntryAndEventNames()
    {
        var api = new FakeEventPrintApi();
        var larpEvent = api.AddEvent("Fort weekend");
        FakeEventPrintApi.Put(larpEvent, api.AddSubject("item", "Medkit"), 3);
        var dialogs = new FakeEventPrintDialogs { ConfirmResult = false };
        var screen = await LoadedScreenAsync(api, dialogs);
        await SelectEventAsync(screen, 0);
        screen.SelectedEntry = screen.Entries[0];

        await screen.RemoveCommand.ExecuteAsync();

        Assert.Equal(("Remove “Medkit” from the print list of Fort weekend?", 0),
            (dialogs.Confirmations.Single().Message, api.Submissions.Count));
    }

    [Fact]
    public async Task PrintSavesOneFileForEachGroupThatHasCards()
    {
        var api = new FakeEventPrintApi();
        var larpEvent = api.AddEvent("Fort weekend");
        FakeEventPrintApi.Put(larpEvent, api.AddSubject("item", "Medkit"), 3);
        FakeEventPrintApi.Put(larpEvent, api.AddSubject("datapad", "Log"), 1);
        var dialogs = new FakeEventPrintDialogs();
        var screen = await LoadedScreenAsync(api, dialogs);
        await SelectEventAsync(screen, 0);

        await screen.PrintCommand.ExecuteAsync();

        Assert.Equal([$"Datapads-1-{Stamp}.pdf", $"Items-1-{Stamp}.pdf"], dialogs.Folder!.Files.Keys.Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task EveryGroupOfAPrintSharesOneRun()
    {
        var api = new FakeEventPrintApi();
        var larpEvent = api.AddEvent("Fort weekend");
        FakeEventPrintApi.Put(larpEvent, api.AddSubject("item", "Medkit"), 3);
        FakeEventPrintApi.Put(larpEvent, api.AddSubject("datapad", "Log"), 1);
        var dialogs = new FakeEventPrintDialogs();
        var screen = await LoadedScreenAsync(api, dialogs);
        await SelectEventAsync(screen, 0);

        await screen.PrintCommand.ExecuteAsync();

        Assert.Single(dialogs.Folder!.Files.Values.Select(file => file.Split('/')[2]).Distinct());
    }

    [Fact]
    public async Task GroupInSeveralPartsSavesNumberedFiles()
    {
        var api = new FakeEventPrintApi();
        var larpEvent = api.AddEvent("Fort weekend");
        foreach (var name in new[] { "A", "B", "C", "D", "E" })
        {
            FakeEventPrintApi.Put(larpEvent, api.AddSubject("item", name), 50);
        }

        var dialogs = new FakeEventPrintDialogs();
        var screen = await LoadedScreenAsync(api, dialogs);
        await SelectEventAsync(screen, 0);

        await screen.PrintCommand.ExecuteAsync();

        Assert.Equal([$"Items-1-{Stamp}-1.pdf", $"Items-1-{Stamp}-2.pdf"], dialogs.Folder!.Files.Keys.Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task PrintReportsEachGroupAndTheArchivedEntriesLeftOut()
    {
        var api = new FakeEventPrintApi();
        var larpEvent = api.AddEvent("Fort weekend");
        FakeEventPrintApi.Put(larpEvent, api.AddSubject("item", "Medkit"), 3);
        FakeEventPrintApi.Put(larpEvent, api.AddSubject("datapad", "Old log", isArchived: true), 1);
        var screen = await LoadedScreenAsync(api);
        await SelectEventAsync(screen, 0);

        await screen.PrintCommand.ExecuteAsync();

        Assert.Equal(
            [
                $"Items: saved Items-1-{Stamp}.pdf", "Ingredients: nothing to print", "Substances: nothing to print",
                "Datapads: nothing to print", "Datapads: left out because archived: Old log"
            ],
            screen.PrintResults);
    }

    [Fact]
    public async Task FailedGroupDoesNotStopTheOthers()
    {
        var api = new FakeEventPrintApi();
        var larpEvent = api.AddEvent("Fort weekend");
        FakeEventPrintApi.Put(larpEvent, api.AddSubject("item", "Medkit"), 3);
        FakeEventPrintApi.Put(larpEvent, api.AddSubject("datapad", "Log"), 1);
        api.PrintFailures["items"] = new Queue<Exception>([new HttpRequestException("Lost")]);
        var screen = await LoadedScreenAsync(api);
        await SelectEventAsync(screen, 0);

        await screen.PrintCommand.ExecuteAsync();

        Assert.Equal(
            [
                "Items: failed. The network service is unavailable",
                "Ingredients: nothing to print", "Substances: nothing to print", $"Datapads: saved Datapads-1-{Stamp}.pdf"
            ],
            screen.PrintResults);
    }

    [Fact]
    public async Task TimedOutGroupFailsWithoutStoppingTheOthersAndCanBeRetried()
    {
        var api = new FakeEventPrintApi();
        var larpEvent = api.AddEvent("Fort weekend");
        FakeEventPrintApi.Put(larpEvent, api.AddSubject("item", "Medkit"), 3);
        FakeEventPrintApi.Put(larpEvent, api.AddSubject("datapad", "Log"), 1);
        api.PrintFailures["items"] = new Queue<Exception>([new TaskCanceledException("Timed out")]);
        var screen = await LoadedScreenAsync(api);
        await SelectEventAsync(screen, 0);

        await screen.PrintCommand.ExecuteAsync();

        Assert.Equal(
            [
                "Items: failed. The network service is unavailable",
                "Ingredients: nothing to print", "Substances: nothing to print", $"Datapads: saved Datapads-1-{Stamp}.pdf", "Retry: True"
            ],
            [.. screen.PrintResults, $"Retry: {screen.CanRetry}"]);
    }

    [Fact]
    public async Task FileThatCannotBeSavedFailsItsGroup()
    {
        var api = new FakeEventPrintApi();
        var larpEvent = api.AddEvent("Fort weekend");
        FakeEventPrintApi.Put(larpEvent, api.AddSubject("item", "Medkit"), 3);
        var dialogs = new FakeEventPrintDialogs();
        dialogs.Folder!.Failures.Enqueue(new IOException("Disk full"));
        var screen = await LoadedScreenAsync(api, dialogs);
        await SelectEventAsync(screen, 0);

        await screen.PrintCommand.ExecuteAsync();

        Assert.Equal("Items: failed. The file could not be saved in the folder.", screen.PrintResults[0]);
    }

    [Fact]
    public async Task RetryPrintsOnlyTheFailedGroupsWithTheSameRun()
    {
        var api = new FakeEventPrintApi();
        var larpEvent = api.AddEvent("Fort weekend");
        FakeEventPrintApi.Put(larpEvent, api.AddSubject("item", "Medkit"), 3);
        FakeEventPrintApi.Put(larpEvent, api.AddSubject("datapad", "Log"), 1);
        api.PrintFailures["items"] = new Queue<Exception>([new HttpRequestException("Lost")]);
        var dialogs = new FakeEventPrintDialogs();
        var screen = await LoadedScreenAsync(api, dialogs);
        await SelectEventAsync(screen, 0);
        await screen.PrintCommand.ExecuteAsync();
        var runId = dialogs.Folder!.Files[$"Datapads-1-{Stamp}.pdf"].Split('/')[2];

        await screen.RetryCommand.ExecuteAsync();

        Assert.Equal(($"items/1/{runId}", 3), (dialogs.Folder.Files[$"Items-1-{Stamp}.pdf"], api.Downloads.Count));
    }

    [Fact]
    public async Task SuccessfulRetryIsNotOfferedAgain()
    {
        var api = new FakeEventPrintApi();
        var larpEvent = api.AddEvent("Fort weekend");
        FakeEventPrintApi.Put(larpEvent, api.AddSubject("item", "Medkit"), 3);
        api.PrintFailures["items"] = new Queue<Exception>([new HttpRequestException("Lost")]);
        var screen = await LoadedScreenAsync(api);
        await SelectEventAsync(screen, 0);
        await screen.PrintCommand.ExecuteAsync();

        await screen.RetryCommand.ExecuteAsync();

        Assert.False(screen.CanRetry);
    }

    [Fact]
    public async Task RetryIsNotOfferedForAnotherEvent()
    {
        var api = new FakeEventPrintApi();
        var larpEvent = api.AddEvent("Fort weekend");
        api.AddEvent("Moon base");
        FakeEventPrintApi.Put(larpEvent, api.AddSubject("item", "Medkit"), 3);
        api.PrintFailures["items"] = new Queue<Exception>([new HttpRequestException("Lost")]);
        var screen = await LoadedScreenAsync(api);
        await SelectEventAsync(screen, 0);
        await screen.PrintCommand.ExecuteAsync();

        await SelectEventAsync(screen, 1);

        Assert.Equal((false, false), (screen.CanRetry, screen.HasPrintResults));
    }

    [Fact]
    public async Task FailedRunOfAnEventSurvivesAPrintOfAnother()
    {
        var api = new FakeEventPrintApi();
        var fort = api.AddEvent("Fort weekend");
        var moon = api.AddEvent("Moon base");
        FakeEventPrintApi.Put(fort, api.AddSubject("item", "Medkit"), 3);
        FakeEventPrintApi.Put(moon, api.AddSubject("datapad", "Log"), 1);
        api.PrintFailures["items"] = new Queue<Exception>([new HttpRequestException("Lost")]);
        var screen = await LoadedScreenAsync(api);
        await SelectEventAsync(screen, 0);
        await screen.PrintCommand.ExecuteAsync();
        await SelectEventAsync(screen, 1);
        await screen.PrintCommand.ExecuteAsync();

        await SelectEventAsync(screen, 0);

        Assert.True(screen.CanRetry);
    }

    [Fact]
    public async Task PrintReloadsTheListBeforeItStarts()
    {
        var api = new FakeEventPrintApi();
        var larpEvent = api.AddEvent("Fort weekend");
        FakeEventPrintApi.Put(larpEvent, api.AddSubject("item", "Medkit"), 3);
        var dialogs = new FakeEventPrintDialogs();
        var screen = await LoadedScreenAsync(api, dialogs);
        await SelectEventAsync(screen, 0);
        FakeEventPrintApi.Put(larpEvent, api.AddSubject("datapad", "Log"), 1);

        await screen.PrintCommand.ExecuteAsync();

        Assert.Equal([$"Datapads-1-{Stamp}.pdf", $"Items-1-{Stamp}.pdf"], dialogs.Folder!.Files.Keys.Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task RetryPrintsAGroupChangedSinceTheRunStartedAsListedNowWithANewRun()
    {
        var api = new FakeEventPrintApi();
        var larpEvent = api.AddEvent("Fort weekend");
        FakeEventPrintApi.Put(larpEvent, api.AddSubject("item", "Medkit"), 3);
        FakeEventPrintApi.Put(larpEvent, api.AddSubject("datapad", "Log"), 1);
        api.PrintFailures["items"] = new Queue<Exception>([new HttpRequestException("Lost")]);
        var dialogs = new FakeEventPrintDialogs();
        var screen = await LoadedScreenAsync(api, dialogs);
        await SelectEventAsync(screen, 0);
        await screen.PrintCommand.ExecuteAsync();
        var runId = dialogs.Folder!.Files[$"Datapads-1-{Stamp}.pdf"].Split('/')[2];
        FakeEventPrintApi.Put(larpEvent, api.AddSubject("item", "Scanner"), 1);

        await screen.RetryCommand.ExecuteAsync();

        Assert.Equal(($"Items: saved Items-1-{NextStamp}.pdf", false),
            (screen.PrintResults[0], dialogs.Folder.Files[$"Items-1-{NextStamp}.pdf"].EndsWith(runId, StringComparison.Ordinal)));
    }

    [Fact]
    public async Task RetryOfAChangedGroupNamesItsOldFilesToDiscard()
    {
        var api = new FakeEventPrintApi();
        var larpEvent = api.AddEvent("Fort weekend");
        var last = PutFiveFullItems(api, larpEvent);
        var dialogs = new FakeEventPrintDialogs();
        var screen = await LoadedScreenAsync(api, dialogs);
        await SelectEventAsync(screen, 0);
        FailSecondSave(dialogs);
        await screen.PrintCommand.ExecuteAsync();
        larpEvent.Entries.Remove(("item", last.Id));

        await screen.RetryCommand.ExecuteAsync();

        Assert.Equal([$"Items: saved Items-1-{NextStamp}.pdf", $"{Replaced} Items-1-{Stamp}-1.pdf"], screen.PrintResults);
    }

    [Fact]
    public async Task FilesToDiscardAreShownAgainAfterAnotherEventIsSelected()
    {
        var api = new FakeEventPrintApi();
        var larpEvent = api.AddEvent("Fort weekend");
        api.AddEvent("Moon base");
        var last = PutFiveFullItems(api, larpEvent);
        var dialogs = new FakeEventPrintDialogs();
        var screen = await LoadedScreenAsync(api, dialogs);
        await SelectEventAsync(screen, 0);
        FailSecondSave(dialogs);
        await screen.PrintCommand.ExecuteAsync();
        larpEvent.Entries.Remove(("item", last.Id));
        await screen.RetryCommand.ExecuteAsync();
        await SelectEventAsync(screen, 1);

        await SelectEventAsync(screen, 0);

        Assert.Equal([$"Items: saved Items-1-{NextStamp}.pdf", $"{Replaced} Items-1-{Stamp}-1.pdf"], screen.PrintResults);
    }

    [Fact]
    public async Task RetryOfAChangedGroupSavesNothingOverItsOldFiles()
    {
        var api = new FakeEventPrintApi();
        var larpEvent = api.AddEvent("Fort weekend");
        var last = PutFiveFullItems(api, larpEvent);
        var dialogs = new FakeEventPrintDialogs();
        var screen = await LoadedScreenAsync(api, dialogs);
        await SelectEventAsync(screen, 0);
        FailSecondSave(dialogs);
        await screen.PrintCommand.ExecuteAsync();
        FakeEventPrintApi.Put(larpEvent, last, 49);

        await screen.RetryCommand.ExecuteAsync();

        Assert.Equal(
            [$"Items: saved Items-1-{NextStamp}-1.pdf, Items-1-{NextStamp}-2.pdf", $"{Replaced} Items-1-{Stamp}-1.pdf"],
            screen.PrintResults);
    }

    [Fact]
    public async Task NewPrintAfterAFailedRunNamesItsFilesToDiscard()
    {
        var api = new FakeEventPrintApi();
        var larpEvent = api.AddEvent("Fort weekend");
        PutFiveFullItems(api, larpEvent);
        var dialogs = new FakeEventPrintDialogs();
        var screen = await LoadedScreenAsync(api, dialogs);
        await SelectEventAsync(screen, 0);
        FailSecondSave(dialogs);
        await screen.PrintCommand.ExecuteAsync();

        await screen.PrintCommand.ExecuteAsync();

        Assert.Equal(
            [
                $"Items: saved Items-1-{NextStamp}-1.pdf, Items-1-{NextStamp}-2.pdf", $"{Replaced} Items-1-{Stamp}-1.pdf",
                "Ingredients: nothing to print", "Substances: nothing to print", "Datapads: nothing to print"
            ],
            screen.PrintResults);
    }

    [Fact]
    public async Task GroupChangedDuringAPrintPointsToRetry()
    {
        var api = new FakeEventPrintApi();
        var larpEvent = api.AddEvent("Fort weekend");
        FakeEventPrintApi.Put(larpEvent, api.AddSubject("item", "Medkit"), 3);
        var log = api.AddSubject("datapad", "Log");
        FakeEventPrintApi.Put(larpEvent, log, 1);
        var dialogs = new FakeEventPrintDialogs();
        var screen = await LoadedScreenAsync(api, dialogs);
        await SelectEventAsync(screen, 0);
        dialogs.Folder!.OnSave = _ => FakeEventPrintApi.Put(larpEvent, log, 2);

        await screen.PrintCommand.ExecuteAsync();

        Assert.Equal("Datapads: failed. The print list changed during the print. Use Retry failed groups.", screen.PrintResults[^1]);
    }

    [Fact]
    public async Task EventCannotChangeWhileAPrintRuns()
    {
        var api = new FakeEventPrintApi();
        var larpEvent = api.AddEvent("Fort weekend");
        api.AddEvent("Moon base");
        FakeEventPrintApi.Put(larpEvent, api.AddSubject("item", "Medkit"), 3);
        var dialogs = new FakeEventPrintDialogs();
        var screen = await LoadedScreenAsync(api, dialogs);
        await SelectEventAsync(screen, 0);
        dialogs.Folder!.OnSave = _ => screen.SelectedEvent = screen.Events[1];

        await screen.PrintCommand.ExecuteAsync();

        Assert.Equal(
            [
                "0", $"Items: saved Items-1-{Stamp}.pdf", "Ingredients: nothing to print", "Substances: nothing to print",
                "Datapads: nothing to print"
            ],
            [screen.Events.IndexOf(screen.SelectedEvent!).ToString(CultureInfo.InvariantCulture), .. screen.PrintResults]);
    }

    [Fact]
    public async Task PreviewOfAGroupChangedSinceItWasShownSaysSo()
    {
        var api = new FakeEventPrintApi();
        var larpEvent = api.AddEvent("Fort weekend");
        FakeEventPrintApi.Put(larpEvent, api.AddSubject("item", "Medkit"), 3);
        var screen = await LoadedScreenAsync(api);
        await SelectEventAsync(screen, 0);
        FakeEventPrintApi.Put(larpEvent, api.AddSubject("item", "Scanner"), 1);

        await screen.PreviewCommand.ExecuteAsync();

        Assert.Equal("The print list changed. Refresh it and try again.", screen.StatusMessage);
    }

    [Fact]
    public async Task CancelledFolderPrintsNothing()
    {
        var api = new FakeEventPrintApi();
        var larpEvent = api.AddEvent("Fort weekend");
        FakeEventPrintApi.Put(larpEvent, api.AddSubject("item", "Medkit"), 3);
        var screen = await LoadedScreenAsync(api, new FakeEventPrintDialogs { Folder = null });
        await SelectEventAsync(screen, 0);

        await screen.PrintCommand.ExecuteAsync();

        Assert.Empty(api.Downloads);
    }

    [Fact]
    public async Task ListWithNothingToPrintAsksForNoFolder()
    {
        var api = new FakeEventPrintApi();
        api.AddEvent("Fort weekend");
        var dialogs = new FakeEventPrintDialogs();
        var screen = await LoadedScreenAsync(api, dialogs);
        await SelectEventAsync(screen, 0);

        await screen.PrintCommand.ExecuteAsync();

        Assert.Equal((0, "The print list has nothing to print."), (dialogs.FolderRequests, screen.StatusMessage));
    }

    [Fact]
    public async Task PreviewOpensEachPartOfTheSelectedGroupWithoutARun()
    {
        var api = new FakeEventPrintApi();
        var larpEvent = api.AddEvent("Fort weekend");
        foreach (var name in new[] { "A", "B", "C", "D", "E" })
        {
            FakeEventPrintApi.Put(larpEvent, api.AddSubject("item", name), 50);
        }

        var dialogs = new FakeEventPrintDialogs();
        var screen = await LoadedScreenAsync(api, dialogs);
        await SelectEventAsync(screen, 0);

        await screen.PreviewCommand.ExecuteAsync();

        Assert.Equal(["Items-1-preview-1.pdf:items/1/preview", "Items-1-preview-2.pdf:items/2/preview"], dialogs.Previews);
    }

    [Fact]
    public async Task EmptyGroupCannotBePreviewed()
    {
        var api = new FakeEventPrintApi();
        api.AddEvent("Fort weekend");
        var screen = await LoadedScreenAsync(api);

        await SelectEventAsync(screen, 0);

        Assert.False(screen.PreviewCommand.CanExecute(null));
    }

    [Fact]
    public async Task ItalianScreenUsesStampeEventiWords()
    {
        var api = new FakeEventPrintApi();
        var larpEvent = api.AddEvent("Fort weekend");
        FakeEventPrintApi.Put(larpEvent, api.AddSubject("item", "Medkit"), 3);
        var screen = await LoadedScreenAsync(api, locale: "it");

        await SelectEventAsync(screen, 0);

        Assert.Equal(("Lista di stampa di #1 Fort weekend", "Oggetti · Voci: 1, cartellini: 3, file: 1"),
            (screen.PrintListHeading, screen.Groups[0].DisplayName));
    }

    /// <summary>Puts five items of 50 copies: a group of two parts, the last item alone in the second.</summary>
    private static FakeSubject PutFiveFullItems(FakeEventPrintApi api, FakePrintEvent larpEvent)
    {
        FakeSubject? last = null;
        foreach (var name in new[] { "A", "B", "C", "D", "E" })
        {
            last = api.AddSubject("item", name);
            FakeEventPrintApi.Put(larpEvent, last, 50);
        }

        return last!;
    }

    private static void FailSecondSave(FakeEventPrintDialogs dialogs)
    {
        var saves = 0;
        dialogs.Folder!.OnSave = _ =>
        {
            if (++saves == 2)
            {
                throw new IOException("Disk full");
            }
        };
    }

    private static async Task ChooseAsync(EventPrintEntryEditorViewModel editor, int kind, string search, int copies)
    {
        editor.SelectedKind = editor.Kinds[kind];
        editor.Search = search;
        await editor.SearchCommand.ExecuteAsync();
        editor.SelectedSubject = editor.Subjects[0];
        editor.Copies = copies;
        await editor.SaveCommand.ExecuteAsync();
    }

    internal static async Task<EventPrintScreenViewModel> LoadedScreenAsync(
        FakeEventPrintApi api, FakeEventPrintDialogs? dialogs = null, string locale = "en")
    {
        var screen = new EventPrintScreenViewModel(api, new JsonLocalizer(), dialogs ?? new FakeEventPrintDialogs(),
            "http://localhost:5000/api", locale, FakeEventPrintApi.EventsHref,
            new UtcTimeProvider(new DateTimeOffset(2026, 12, 4, 13, 16, 0, TimeSpan.Zero)));
        await screen.LoadAsync();
        return screen;
    }

    internal static async Task SelectEventAsync(EventPrintScreenViewModel screen, int index)
    {
        screen.SelectedEvent = screen.Events[index];
        for (var attempt = 0; attempt < 100 && screen.IsBusy; attempt++)
        {
            await Task.Delay(10);
        }

        Assert.False(screen.IsBusy);
    }

    /// <summary>A UTC clock that moves one minute on after each reading, so each print or retry gets its own stamp.</summary>
    private sealed class UtcTimeProvider(DateTimeOffset start) : TimeProvider
    {
        private DateTimeOffset _now = start;

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

        public override DateTimeOffset GetUtcNow()
        {
            var now = _now;
            _now = now.AddMinutes(1);
            return now;
        }
    }
}
