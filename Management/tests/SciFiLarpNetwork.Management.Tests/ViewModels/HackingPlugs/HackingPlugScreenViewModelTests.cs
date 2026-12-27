using System.Net;
using System.Text.Json;
using SciFiLarpNetwork.Management.Api;
using SciFiLarpNetwork.Management.Localization;
using SciFiLarpNetwork.Management.Tests.TestDoubles;
using SciFiLarpNetwork.Management.ViewModels.HackingPlugs;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.HackingPlugs;

public sealed class HackingPlugScreenViewModelTests
{
    private readonly FakeHackingPlugApi _api = new();
    private readonly FakeHackingPlugDialogs _dialogs = new();

    public static TheoryData<Exception> LostAnswers =>
    [
        new HttpRequestException(),
        new TaskCanceledException(),
        new ManagementApiException("errors.unexpected", HttpStatusCode.BadGateway)
    ];

    [Fact]
    public async Task GuaranteeRowShowsItsLevelAndUses()
    {
        _api.Add("Spike");

        var row = (await OpenAsync()).Plugs.Single();

        Assert.Equal("Spike, Guarantee, Level 3, Limited uses, 2", row.DisplayName);
    }

    [Fact]
    public async Task BoostRowShowsItsLevelsAndCeiling()
    {
        AddPermanentBoost("Booster", 1m, 7);

        var row = (await OpenAsync()).Plugs.Single();

        Assert.Equal("Booster, Boost, +1, up to difficulty 7, Permanent, Unlimited", row.DisplayName);
    }

    [Fact]
    public async Task EmptyListSaysSo() => Assert.Equal("There are no plugs.", (await OpenAsync()).Placeholder);

    [Fact]
    public async Task ArchivedPlugIsShownOnRequest()
    {
        _api.Add("Spike").IsArchived = true;
        var screen = await OpenAsync();
        var before = screen.Plugs.Count;

        screen.ShowArchived = true;

        Assert.Equal((0, "Spike (Archived)"), (before, screen.Plugs.Single().Name));
    }

    [Fact]
    public async Task SlowListWithArchivedPlugsIsNotShownAfterTheBoxIsCleared()
    {
        _api.Add("Needle");
        _api.Add("Spike").IsArchived = true;
        var answer = new TaskCompletionSource();
        _api.ArchivedDelay = answer.Task;
        var screen = await OpenAsync();
        screen.ShowArchived = true;
        screen.ShowArchived = false;

        answer.SetResult();

        Assert.Equal(["Needle"], screen.Plugs.Select(plug => plug.Name));
    }

    [Fact]
    public async Task ReadersCanChangeNothing()
    {
        var api = new FakeHackingPlugApi { CanWrite = false };
        api.Add("Spike");
        var screen = await OpenAsync(api);
        screen.SelectedPlug = screen.Plugs[0];

        Assert.DoesNotContain(true, new[]
        {
            screen.CanWrite, screen.NewCommand.CanExecute(null), screen.EditCommand.CanExecute(null),
            screen.RegenerateCodeCommand.CanExecute(null), screen.ToggleArchivedCommand.CanExecute(null)
        });
    }

    [Fact]
    public async Task NewPlugShowsItsCode()
    {
        var screen = await OpenAsync();
        _dialogs.OnEditor = FillAndSaveAsync;

        await screen.NewCommand.ExecuteAsync();

        Assert.Equal((FakeHackingPlugApi.Code, "Spike"), (_dialogs.LastCode?.Code, screen.Plugs.Single().Name));
    }

    [Fact]
    public async Task SavingAgainAfterALostAnswerMakesOnePlugAndExplainsTheMissingCode()
    {
        _api.LostAnswers["create-hacking-plug"] = new HttpRequestException();
        var screen = await OpenAsync();
        _dialogs.OnEditor = async editor =>
        {
            await FillAndSaveAsync(editor);
            await editor.SaveCommand.ExecuteAsync();
        };

        await screen.NewCommand.ExecuteAsync();

        Assert.Equal(
            (1, null, "The plug “Spike” was saved, but its code can't be shown again. Choose Regenerate code to get a new one."),
            (screen.Plugs.Count, _dialogs.LastCode, screen.StatusMessage));
    }

    [Fact]
    public async Task GivingUpAfterALostAnswerStillShowsThePlug()
    {
        _api.LostAnswers["create-hacking-plug"] = new HttpRequestException();
        var screen = await OpenAsync();
        _dialogs.OnEditor = FillAndSaveAsync;

        await screen.NewCommand.ExecuteAsync();

        Assert.Single(screen.Plugs);
    }

    [Theory]
    [MemberData(nameof(LostAnswers))]
    public async Task GivingUpAfterALostAnswerSaysThatThePlugMayExist(Exception lost)
    {
        _api.LostAnswers["create-hacking-plug"] = lost;
        var screen = await OpenAsync();
        _dialogs.OnEditor = FillAndSaveAsync;

        await screen.NewCommand.ExecuteAsync();

        Assert.Equal(
            "The plug “Spike” may have been saved, but its code did not arrive. If the plug is in the list, choose Regenerate code to get a new one.",
            screen.StatusMessage);
    }

    [Fact]
    public async Task CodeIsShownEvenWhenTheDialogIsClosedDuringTheSave()
    {
        var screen = await OpenAsync();
        _dialogs.OnEditor = SaveAndCloseAtOnce;
        var answer = new TaskCompletionSource();
        _api.SubmitDelay = answer.Task;
        var creation = screen.NewCommand.ExecuteAsync();

        answer.SetResult();
        await creation;

        Assert.Equal((FakeHackingPlugApi.Code, "Spike"), (_dialogs.LastCode?.Code, screen.Plugs.Single().Name));
    }

    [Fact]
    public async Task RefusalIsShownEvenWhenTheDialogIsClosedDuringTheSave()
    {
        var screen = await OpenAsync();
        _dialogs.OnEditor = SaveAndCloseAtOnce;
        var answer = new TaskCompletionSource();
        _api.SubmitDelay = answer.Task;
        _api.SubmitFailures["create-hacking-plug"] = new ManagementApiException("errors.nameAlreadyUsed", HttpStatusCode.Conflict);
        var creation = screen.NewCommand.ExecuteAsync();

        answer.SetResult();
        await creation;

        Assert.Equal("This name is already used.", screen.StatusMessage);
    }

    [Fact]
    public async Task CancelledDialogSendsNothing()
    {
        var screen = await OpenAsync();

        await screen.NewCommand.ExecuteAsync();

        Assert.Empty(_api.Submissions);
    }

    [Fact]
    public async Task CodeIsShownEvenWhenTheListCannotBeLoadedAgain()
    {
        var screen = await OpenAsync();
        _dialogs.OnEditor = async editor =>
        {
            await FillAndSaveAsync(editor);
            _api.ReadFailure = new HttpRequestException();
        };

        await screen.NewCommand.ExecuteAsync();

        Assert.Equal(FakeHackingPlugApi.Code, _dialogs.LastCode?.Code);
    }

    [Fact]
    public async Task EditSendsTheVersionOnWhichItIsBased()
    {
        _api.Add("Spike").Version = 4;
        var screen = await OpenSelectedAsync();
        _dialogs.OnEditor = editor => editor.SaveCommand.ExecuteAsync();

        await screen.EditCommand.ExecuteAsync();

        Assert.Equal(4, _api.Sent("update-hacking-plug").GetProperty("version").GetInt64());
    }

    [Fact]
    public async Task EditThatLosesToAUseShowsTheUsesLeft()
    {
        var plug = _api.Add("Spike");
        var screen = await OpenSelectedAsync();
        _api.BeforeSubmit = _ =>
        {
            plug.RemainingUses = 1;
            plug.Version = 2;
        };
        _dialogs.OnEditor = editor => editor.SaveCommand.ExecuteAsync();

        await screen.EditCommand.ExecuteAsync();

        Assert.Equal(("1", "Someone else changed this item. Reload it and try again."),
            (_dialogs.LastEditor?.RemainingUsesText, _dialogs.LastEditor?.ErrorMessage));
    }

    [Fact]
    public async Task EditSavedAfterAConflictUsesTheLatestVersion()
    {
        var plug = _api.Add("Spike");
        var screen = await OpenSelectedAsync();
        _dialogs.OnEditor = async editor =>
        {
            plug.Version = 2;
            await editor.SaveCommand.ExecuteAsync();
            await editor.SaveCommand.ExecuteAsync();
        };

        await screen.EditCommand.ExecuteAsync();

        Assert.True(_dialogs.LastEditor?.IsSaved);
    }

    [Theory]
    [MemberData(nameof(LostAnswers))]
    public async Task GivingUpAnEditAfterALostAnswerSaysThatItMayBeSaved(Exception lost)
    {
        var plug = _api.Add("Spike");
        var screen = await OpenSelectedAsync();
        _api.LostAnswers["update-hacking-plug"] = lost;
        _dialogs.OnEditor = editor => RenameAndSaveAsync(editor, "Spike II");

        await screen.EditCommand.ExecuteAsync();

        Assert.Equal(
            ("The change to the plug “Spike II” may have been saved. Check the plug in the list.", plug.Name),
            (screen.StatusMessage, screen.Plugs.Single().Name));
    }

    [Fact]
    public async Task EditIsShownEvenWhenTheDialogIsClosedDuringTheSave()
    {
        _api.Add("Spike");
        var screen = await OpenSelectedAsync();
        var answer = new TaskCompletionSource();
        _api.SubmitDelay = answer.Task;
        _dialogs.OnEditor = RenameAndCloseAtOnce;
        var edit = screen.EditCommand.ExecuteAsync();

        answer.SetResult();
        await edit;

        Assert.Equal(("Spike II", "Action completed."), (screen.Plugs.Single().Name, screen.StatusMessage));
    }

    [Fact]
    public async Task RefusedEditIsShownEvenWhenTheDialogIsClosedDuringTheSave()
    {
        var plug = _api.Add("Spike");
        var screen = await OpenSelectedAsync();
        var answer = new TaskCompletionSource();
        _api.SubmitDelay = answer.Task;
        _api.BeforeSubmit = _ => plug.Version = 2;
        _dialogs.OnEditor = RenameAndCloseAtOnce;
        var edit = screen.EditCommand.ExecuteAsync();

        answer.SetResult();
        await edit;

        Assert.Equal("Someone else changed this item. Reload it and try again.", screen.StatusMessage);
    }

    [Fact]
    public async Task RegeneratedCodeIsShownAfterAConfirmation()
    {
        _api.Add("Spike");
        var screen = await OpenSelectedAsync();

        await screen.RegenerateCodeCommand.ExecuteAsync();

        Assert.Equal(("Make a new code for the plug “Spike”? The old code stops working at once.", FakeHackingPlugApi.Code),
            (_dialogs.Confirmations.Single().Message, _dialogs.LastCode?.Code));
    }

    [Theory]
    [MemberData(nameof(LostAnswers))]
    public async Task LostAnswerToANewCodeWarnsThatTheOldCodeMayBeDead(Exception lost)
    {
        _api.Add("Spike");
        var screen = await OpenSelectedAsync();
        _api.LostAnswers["regenerate-hacking-plug-code"] = lost;

        await screen.RegenerateCodeCommand.ExecuteAsync();

        Assert.Equal("The new code of the plug “Spike” did not arrive. The old code may no longer work. Choose Regenerate code again.",
            screen.StatusMessage);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FailedHistoryDoesNotHideTheWarningAboutTheCode(bool failsLate)
    {
        var plug = _api.Add("Spike");
        var screen = await OpenSelectedAsync();
        _api.LostAnswers["regenerate-hacking-plug-code"] = new HttpRequestException();
        var history = new TaskCompletionSource();
        _api.UsesDelays[plug.Id] = failsLate ? history.Task : Task.FromException(new HttpRequestException());
        await screen.RegenerateCodeCommand.ExecuteAsync();

        history.SetException(new HttpRequestException());

        Assert.Equal(
            ("The new code of the plug “Spike” did not arrive. The old code may no longer work. Choose Regenerate code again.",
                "The network service is unavailable"),
            (screen.StatusMessage, screen.UsesPlaceholder));
    }

    [Fact]
    public async Task CodeCanBeRegeneratedAgainAfterALostAnswer()
    {
        _api.Add("Spike");
        var screen = await OpenSelectedAsync();
        _api.LostAnswers["regenerate-hacking-plug-code"] = new HttpRequestException();
        await screen.RegenerateCodeCommand.ExecuteAsync();

        await screen.RegenerateCodeCommand.ExecuteAsync();

        Assert.Equal(FakeHackingPlugApi.Code, _dialogs.LastCode?.Code);
    }

    [Theory]
    [InlineData("regenerate")]
    [InlineData("archive")]
    public async Task UnconfirmedChangeSendsNothing(string change)
    {
        _api.Add("Spike");
        _dialogs.ConfirmResult = false;
        var screen = await OpenSelectedAsync();

        await (change == "archive" ? screen.ToggleArchivedCommand : screen.RegenerateCodeCommand).ExecuteAsync();

        Assert.Empty(_api.Submissions);
    }

    [Theory]
    [InlineData(false, "Archive", "archive-hacking-plug")]
    [InlineData(true, "Unarchive", "unarchive-hacking-plug")]
    public async Task PlugIsArchivedOrUnarchived(bool isArchived, string label, string action)
    {
        _api.Add("Spike").IsArchived = isArchived;
        var screen = await OpenAsync();
        screen.ShowArchived = true;
        screen.SelectedPlug = screen.Plugs[0];
        var shownLabel = screen.ToggleArchivedLabel;

        await screen.ToggleArchivedCommand.ExecuteAsync();

        Assert.Equal((label, action), (shownLabel, _api.Submissions.Single().Action));
    }

    [Fact]
    public async Task ChangeIsReportedWhenTheHistoryIsLoadedAgain()
    {
        _api.Add("Spike");
        var screen = await OpenSelectedAsync();

        await screen.RegenerateCodeCommand.ExecuteAsync();

        Assert.Equal("Action completed.", screen.StatusMessage);
    }

    [Fact]
    public async Task SelectedPlugShowsItsHistory()
    {
        _api.Add("Spike").Uses.Add(("Kira", "datapadFile"));

        var use = (await OpenSelectedAsync()).Uses.Single();

        Assert.Equal(("Kira", "Datapad file", "Guarantee"), (use.Character, use.Target, use.Kind));
    }

    [Theory]
    [InlineData(false, "Select a plug to see its use history.")]
    [InlineData(true, "This plug has never been used.")]
    public async Task EmptyHistorySaysWhy(bool isSelected, string text)
    {
        _api.Add("Spike");

        var screen = isSelected ? await OpenSelectedAsync() : await OpenAsync();

        Assert.Equal(text, screen.UsesPlaceholder);
    }

    [Fact]
    public async Task HistoryIsReadPageByPage()
    {
        var api = new FakeHackingPlugApi { PageSize = 1 };
        api.Add("Spike").Uses.AddRange([("Kira", "inbox"), ("Vos", "storage")]);
        var screen = await OpenAsync(api);
        screen.SelectedPlug = screen.Plugs[0];

        await screen.NextUsesCommand.ExecuteAsync();

        Assert.Equal(("Vos", "Page 2 of 2 (2 in total)", true, false), (
            screen.Uses.Single().Character,
            screen.UsesPageText,
            screen.PreviousUsesCommand.CanExecute(null),
            screen.NextUsesCommand.CanExecute(null)));
    }

    [Fact]
    public async Task SlowHistoryOfAnotherPlugIsNotShown()
    {
        var needle = _api.Add("Needle");
        needle.Uses.Add(("Vos", "inbox"));
        _api.Add("Spike").Uses.Add(("Kira", "inbox"));
        var answer = new TaskCompletionSource();
        _api.UsesDelays[needle.Id] = answer.Task;
        var screen = await OpenAsync();
        screen.SelectedPlug = screen.Plugs[0];
        screen.SelectedPlug = screen.Plugs[1];

        answer.SetResult();
        await screen.ReloadCommand.ExecuteAsync();

        Assert.Equal("Kira", screen.Uses.Single().Character);
    }

    [Theory]
    [InlineData("datapad")]
    [InlineData("datapadFolder")]
    [InlineData("datapadFile")]
    [InlineData("inbox")]
    [InlineData("storage")]
    [InlineData("message")]
    [InlineData("personalFolder")]
    [InlineData("personalFile")]
    public async Task EveryTargetHasAName(string target)
    {
        _api.Add("Spike").Uses.Add(("Kira", target));

        Assert.DoesNotContain("hackingPlugs", (await OpenSelectedAsync()).Uses.Single().Target);
    }

    [Fact]
    public async Task ScreenFollowsTheLanguage()
    {
        _api.Add("Spike");
        var screen = await OpenAsync();

        screen.Locale = "it";

        Assert.Equal(("Spine di hacking", "Garanzia"), (screen.Heading, screen.Plugs.Single().Kind));
    }

    [Fact]
    public async Task CodeCanBeCopied()
    {
        _api.Add("Spike");
        var screen = await OpenSelectedAsync();
        await screen.RegenerateCodeCommand.ExecuteAsync();

        await _dialogs.LastCode!.CopyCommand.ExecuteAsync();

        Assert.Equal((FakeHackingPlugApi.Code, "Copied."), (_dialogs.Copied.Single(), _dialogs.LastCode.CopyStatus));
    }

    private static Task FillAndSaveAsync(HackingPlugEditorViewModel editor)
    {
        editor.Name = "Spike";
        editor.LevelText = "3";
        return editor.SaveCommand.ExecuteAsync();
    }

    private static Task RenameAndSaveAsync(HackingPlugEditorViewModel editor, string name)
    {
        editor.Name = name;
        return editor.SaveCommand.ExecuteAsync();
    }

    private static Task RenameAndCloseAtOnce(HackingPlugEditorViewModel editor)
    {
        _ = RenameAndSaveAsync(editor, "Spike II");
        return Task.CompletedTask;
    }

    private static Task SaveAndCloseAtOnce(HackingPlugEditorViewModel editor)
    {
        _ = FillAndSaveAsync(editor);
        return Task.CompletedTask;
    }

    private void AddPermanentBoost(string name, decimal boost, int ceiling)
    {
        var plug = _api.Add(name);
        plug.Kind = "boost";
        plug.Level = null;
        plug.BoostLevels = boost;
        plug.CeilingDifficulty = ceiling;
        plug.UsageMode = "permanent";
        plug.RemainingUses = null;
    }

    private async Task<HackingPlugScreenViewModel> OpenAsync(FakeHackingPlugApi? api = null)
    {
        var screen = new HackingPlugScreenViewModel(api ?? _api, new JsonLocalizer(), _dialogs, "http://localhost/api", "en",
            FakeHackingPlugApi.PlugsHref);
        await screen.LoadAsync();
        return screen;
    }

    private async Task<HackingPlugScreenViewModel> OpenSelectedAsync()
    {
        var screen = await OpenAsync();
        screen.SelectedPlug = screen.Plugs[0];
        return screen;
    }
}
