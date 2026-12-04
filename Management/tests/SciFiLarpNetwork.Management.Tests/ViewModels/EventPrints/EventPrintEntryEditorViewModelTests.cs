using System.Globalization;
using System.Net;
using SciFiLarpNetwork.Management.Api;
using SciFiLarpNetwork.Management.Tests.TestDoubles;
using SciFiLarpNetwork.Management.ViewModels.EventPrints;
using static SciFiLarpNetwork.Management.Tests.ViewModels.EventPrints.EventPrintScreenViewModelTests;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.EventPrints;

/// <summary>The add and change-copies dialog, opened from the event printing screen.</summary>
public sealed class EventPrintEntryEditorViewModelTests
{
    [Fact]
    public async Task KindsAreItemSubstanceAndDatapad()
    {
        var editor = await OpenAddAsync(new FakeEventPrintApi(), _ => Task.CompletedTask);

        Assert.Equal(["Item", "Substance", "Datapad"], editor.Kinds.Select(kind => kind.Name));
    }

    [Fact]
    public async Task ChosenKindOffersItsTypesThatAreNotArchivedAfterAllTypes()
    {
        var api = new FakeEventPrintApi();
        api.AddType("item", "Weapon");
        api.AddType("item", "Tool");
        api.AddType("item", "Relic", isArchived: true);
        api.AddType("substance", "Toxin");

        var editor = await OpenAddAsync(api, editor =>
        {
            editor.SelectedKind = editor.Kinds[0];
            return Task.CompletedTask;
        });

        Assert.Equal(["All types", "Tool", "Weapon"], editor.Types.Select(type => type.Name));
    }

    [Fact]
    public async Task TypeAddedAfterAnEarlierAddIsOffered()
    {
        var api = new FakeEventPrintApi();
        api.AddEvent("Fort weekend");
        api.AddType("item", "Tool");
        var dialogs = new FakeEventPrintDialogs
        {
            OnEntryEditor = editor =>
            {
                editor.SelectedKind = editor.Kinds[0];
                return Task.CompletedTask;
            }
        };
        var screen = await LoadedScreenAsync(api, dialogs);
        await SelectEventAsync(screen, 0);
        await screen.AddCommand.ExecuteAsync();
        api.AddType("item", "Weapon");

        await screen.AddCommand.ExecuteAsync();

        Assert.Equal(["All types", "Tool", "Weapon"], dialogs.LastEntryEditor!.Types.Select(type => type.Name));
    }

    [Fact]
    public async Task DatapadsHaveNoTypeFilter()
    {
        var api = new FakeEventPrintApi();
        api.AddType("item", "Tool");

        var editor = await OpenAddAsync(api, editor =>
        {
            editor.SelectedKind = editor.Kinds[2];
            return Task.CompletedTask;
        });

        Assert.False(editor.HasTypes);
    }

    [Fact]
    public async Task SearchFindsTheSubjectsOfTheChosenType()
    {
        var api = new FakeEventPrintApi();
        var tools = api.AddType("item", "Tool");
        api.AddSubject("item", "Scanner", tools);
        api.AddSubject("item", "Rifle", api.AddType("item", "Weapon"));

        var editor = await OpenAddAsync(api, async editor =>
        {
            editor.SelectedKind = editor.Kinds[0];
            editor.SelectedType = editor.Types.Single(type => type.Id == tools);
            await editor.SearchCommand.ExecuteAsync();
        });

        Assert.Equal(["Scanner · Tool"], editor.Subjects.Select(subject => subject.DisplayName));
    }

    [Fact]
    public async Task SearchAsksOnlyForSubjectsThatAreNotArchived()
    {
        var api = new FakeEventPrintApi();

        await OpenAddAsync(api, async editor =>
        {
            editor.SelectedKind = editor.Kinds[1];
            editor.Search = "root";
            await editor.SearchCommand.ExecuteAsync();
        });

        Assert.Equal($"{FakeEventPrintApi.SubstancesHref}?search=root", api.Requests[^1]);
    }

    [Fact]
    public async Task SearchWithoutResultsSaysThatArchivedSubjectsCannotBeAdded()
    {
        var editor = await OpenAddAsync(new FakeEventPrintApi(), async editor =>
        {
            editor.SelectedKind = editor.Kinds[0];
            await editor.SearchCommand.ExecuteAsync();
        });

        Assert.Equal("Nothing found. Archived items, substances and datapads cannot be added.", editor.ErrorMessage);
    }

    [Fact]
    public async Task SearchWithMoreThanOnePageSaysOnlyTheFirstAreShown()
    {
        var api = new FakeEventPrintApi();
        AddItems(api, 51);

        var editor = await OpenAddAsync(api, async editor =>
        {
            editor.SelectedKind = editor.Kinds[0];
            await editor.SearchCommand.ExecuteAsync();
        });

        Assert.Equal("Only the first 50 found are shown. Search for a name or choose a type to find the rest.", editor.ErrorMessage);
    }

    [Fact]
    public async Task SearchWithOnePageShowsNoMessage()
    {
        var api = new FakeEventPrintApi();
        AddItems(api, 50);

        var editor = await OpenAddAsync(api, async editor =>
        {
            editor.SelectedKind = editor.Kinds[0];
            await editor.SearchCommand.ExecuteAsync();
        });

        Assert.Null(editor.ErrorMessage);
    }

    private static void AddItems(FakeEventPrintApi api, int count)
    {
        for (var number = 1; number <= count; number++)
        {
            api.AddSubject("item", string.Create(CultureInfo.InvariantCulture, $"Item {number:D2}"));
        }
    }

    [Fact]
    public async Task ChangingTheKindClearsTheFoundSubjects()
    {
        var api = new FakeEventPrintApi();
        api.AddSubject("item", "Medkit");

        var editor = await OpenAddAsync(api, async editor =>
        {
            editor.SelectedKind = editor.Kinds[0];
            await editor.SearchCommand.ExecuteAsync();
            editor.SelectedKind = editor.Kinds[2];
        });

        Assert.Empty(editor.Subjects);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(51)]
    public async Task CopiesOutsideOneToFiftyAreNotSent(int copies)
    {
        var api = new FakeEventPrintApi();
        api.AddSubject("item", "Medkit");

        var editor = await OpenAddAsync(api, async editor =>
        {
            editor.SelectedKind = editor.Kinds[0];
            await editor.SearchCommand.ExecuteAsync();
            editor.SelectedSubject = editor.Subjects[0];
            editor.Copies = copies;
            await editor.SaveCommand.ExecuteAsync();
        });

        Assert.Equal(("Enter 1 to 50 copies.", 0), (editor.ErrorMessage, api.Submissions.Count));
    }

    [Fact]
    public async Task NothingCanBeSavedBeforeASubjectIsChosen()
    {
        var editor = await OpenAddAsync(new FakeEventPrintApi(), editor =>
        {
            editor.SelectedKind = editor.Kinds[0];
            return Task.CompletedTask;
        });

        Assert.False(editor.SaveCommand.CanExecute(null));
    }

    [Fact]
    public async Task FailedTypeLoadIsShownInTheDialog()
    {
        var api = new FakeEventPrintApi();
        var editor = await OpenAddAsync(api, editor =>
        {
            api.CatalogFailure = new ManagementApiException("errors.forbidden", HttpStatusCode.Forbidden);
            editor.SelectedKind = editor.Kinds[0];
            return Task.CompletedTask;
        });

        Assert.Equal("You are not allowed to perform this action.", editor.ErrorMessage);
    }

    [Fact]
    public async Task ChangingCopiesKeepsTheSubjectFixed()
    {
        var api = new FakeEventPrintApi();
        var larpEvent = api.AddEvent("Fort weekend");
        FakeEventPrintApi.Put(larpEvent, api.AddSubject("item", "Medkit"), 3);
        var dialogs = new FakeEventPrintDialogs();
        var screen = await LoadedScreenAsync(api, dialogs);
        await SelectEventAsync(screen, 0);
        screen.SelectedEntry = screen.Entries[0];

        await screen.ChangeCopiesCommand.ExecuteAsync();

        Assert.Equal((false, "Medkit", 3m), (dialogs.LastEntryEditor!.CanChooseSubject,
            dialogs.LastEntryEditor.SelectedSubject?.Name, dialogs.LastEntryEditor.Copies));
    }

    private static async Task<EventPrintEntryEditorViewModel> OpenAddAsync(
        FakeEventPrintApi api, Func<EventPrintEntryEditorViewModel, Task> act)
    {
        if (api.EventList.Count == 0)
        {
            api.AddEvent("Fort weekend");
        }

        var dialogs = new FakeEventPrintDialogs { OnEntryEditor = act };
        var screen = await LoadedScreenAsync(api, dialogs);
        await SelectEventAsync(screen, 0);
        await screen.AddCommand.ExecuteAsync();
        return dialogs.LastEntryEditor!;
    }
}
