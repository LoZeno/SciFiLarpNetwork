using SciFiLarpNetwork.Management.Localization;
using SciFiLarpNetwork.Management.ViewModels.Media;
using SciFiLarpNetwork.Management.ViewModels.Messages;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.Messages;

public sealed class MessageEditorViewModelTests
{
    private static readonly InboxChoice Kira = Inbox(FakeMessageApi.KiraInboxId, FakeMessageApi.KiraId, "1 - Kira", "#kira@core");
    private static readonly InboxChoice Odo = Inbox(FakeMessageApi.OdoInboxId, FakeMessageApi.OdoId, "2 - Odo", "#odo@core");
    private static readonly InboxChoice VexCore = Inbox(Guid.NewGuid(), FakeMessageApi.JadeId, "3 - Vex", "#vex@core");
    private static readonly InboxChoice VexRim = Inbox(Guid.NewGuid(), FakeMessageApi.JadeId, "3 - Vex", "#vex@rim", isOpen: false);

    private static readonly MessageCharacterChoice[] Characters =
    [
        new(FakeMessageApi.KiraId, "1 - Kira — Ann", [Kira]),
        new(FakeMessageApi.OdoId, "2 - Odo — Ann", [Odo]),
        new(FakeMessageApi.JadeId, "3 - Vex — Ann", [VexCore, VexRim]),
        new(Guid.NewGuid(), "4 - Nell — Ann", [])
    ];

    [Fact]
    public void RecipientAddedTwiceIsListedOnce()
    {
        var editor = CreateEditor();

        editor.AddRecipient(Kira);
        editor.AddRecipient(Kira);

        Assert.Equal([Kira], editor.Recipients.Select(recipient => recipient.Inbox));
    }

    [Fact]
    public async Task FoundInboxAlreadyListedCannotBeAddedAgain()
    {
        var editor = CreateEditor();
        await SearchAsync(editor, "Kira");

        editor.AddRecipientCommand.Execute(null);

        Assert.False(editor.AddRecipientCommand.CanExecute(null));
    }

    [Fact]
    public void FullRecipientListTakesNoMore()
    {
        var editor = CreateEditor(maximumRecipients: 1);
        editor.AddRecipient(Kira);

        editor.AddRecipient(Odo);

        Assert.Equal(new { Recipients = 1, Count = "1 of 1" }, new { Recipients = editor.Recipients.Count, Count = editor.RecipientCountText });
    }

    [Fact]
    public void RemovingTheSelectedRecipientTakesItOffTheList()
    {
        var editor = CreateEditor();
        editor.AddRecipient(Kira);
        editor.AddRecipient(Odo);
        editor.SelectedRecipient = editor.Recipients[0];

        editor.RemoveRecipientCommand.Execute(null);

        Assert.Equal([Odo], editor.Recipients.Select(recipient => recipient.Inbox));
    }

    [Fact]
    public async Task CharacterWithOneInboxHasItChosenWithoutAChoice()
    {
        var editor = CreateEditor();

        await SearchAsync(editor, "Kira");

        Assert.Equal(
            new { Inbox = (InboxChoice?)Kira, ShowsChoice = false, NoInbox = false },
            new { Inbox = editor.FoundInbox, ShowsChoice = editor.HasManyFoundInboxes, NoInbox = editor.HasNoFoundInbox });
    }

    [Fact]
    public async Task CharacterWithManyInboxesOffersTheirAddresses()
    {
        var editor = CreateEditor();

        await SearchAsync(editor, "Vex");

        Assert.Equal(
            new { Labels = "#vex@core,#vex@rim (closed)", ShowsChoice = true },
            new { Labels = string.Join(',', editor.FoundInboxes.Select(inbox => inbox.Label)), ShowsChoice = editor.HasManyFoundInboxes });
    }

    [Fact]
    public async Task ChosenInboxIsTheOneAdded()
    {
        var editor = CreateEditor();
        await SearchAsync(editor, "Vex");

        editor.FoundInbox = VexRim;
        editor.AddRecipientCommand.Execute(null);

        Assert.Equal([VexRim], editor.Recipients.Select(recipient => recipient.Inbox));
    }

    [Fact]
    public async Task ClosedInboxCanReceiveButNotSend()
    {
        var editor = CreateEditor();
        await SearchAsync(editor, "Vex");

        editor.FoundInbox = VexRim;

        Assert.Equal(
            new { CanSend = false, CanReceive = true },
            new { CanSend = editor.SetSenderCommand.CanExecute(null), CanReceive = editor.AddRecipientCommand.CanExecute(null) });
    }

    [Fact]
    public async Task CharacterWithoutInboxSaysSoAndCannotBeChosen()
    {
        var editor = CreateEditor();

        await SearchAsync(editor, "Nell");

        Assert.Equal(
            new { NoInbox = true, Message = "This character has no inbox.", CanSend = false, CanReceive = false },
            new
            {
                NoInbox = editor.HasNoFoundInbox,
                Message = editor.NoInboxMessage,
                CanSend = editor.SetSenderCommand.CanExecute(null),
                CanReceive = editor.AddRecipientCommand.CanExecute(null)
            });
    }

    [Fact]
    public void SenderIsShownByNumberNameAndAddress()
    {
        var editor = CreateEditor();

        editor.Sender = Kira;

        Assert.Equal("1 - Kira [#kira@core]", editor.SenderText);
    }

    [Fact]
    public void RecipientsTheMessageWouldNotReachShowWhy()
    {
        var deliveries = new Dictionary<Guid, string> { [Odo.InboxId] = "noCommonNetwork", [VexRim.InboxId] = "closedInbox" };
        var editor = CreateEditor(check: (_, _) => Task.FromResult<IReadOnlyDictionary<Guid, string>>(deliveries));
        editor.Sender = Kira;

        editor.AddRecipient(Kira);
        editor.AddRecipient(Odo);
        editor.AddRecipient(VexRim);

        Assert.Equal(
            [null, "Not delivered: no network in common", "Not delivered: closed inbox"],
            editor.Recipients.Select(recipient => recipient.Warning));
    }

    [Theory]
    [InlineData("unknownInbox", "Not delivered: unknown inbox")]
    [InlineData("archivedCharacter", "Not delivered: archived character")]
    [InlineData("somethingNew", "Not delivered")]
    public void EveryReasonHasItsWarning(string reason, string warning)
    {
        var editor = CreateEditor(check: (_, ids) => Task.FromResult<IReadOnlyDictionary<Guid, string>>(ids.ToDictionary(id => id, _ => reason)));
        editor.Sender = Kira;

        editor.AddRecipient(Odo);

        Assert.Equal(new { Warning = (string?)warning, Shown = true }, new { editor.Recipients[0].Warning, Shown = editor.Recipients[0].HasWarning });
    }

    [Fact]
    public void ChangingTheSenderChecksAgain()
    {
        var checkedSenders = new List<Guid>();
        var editor = CreateEditor(check: (sender, ids) =>
        {
            checkedSenders.Add(sender);
            return Task.FromResult<IReadOnlyDictionary<Guid, string>>(
                ids.ToDictionary(id => id, _ => sender == Odo.InboxId ? "noCommonNetwork" : "delivered"));
        });
        editor.Sender = Kira;
        editor.AddRecipient(VexCore);

        editor.Sender = Odo;

        Assert.Equal(
            new { Senders = $"{Kira.InboxId},{Odo.InboxId}", Warning = (string?)"Not delivered: no network in common" },
            new { Senders = string.Join(',', checkedSenders), editor.Recipients[0].Warning });
    }

    [Fact]
    public void WithoutASenderNothingIsChecked()
    {
        var checks = 0;
        var editor = CreateEditor(check: (_, ids) =>
        {
            checks++;
            return Task.FromResult<IReadOnlyDictionary<Guid, string>>(ids.ToDictionary(id => id, _ => "closedInbox"));
        });

        editor.AddRecipient(Odo);

        Assert.Equal(new { Checks = 0, Warning = (string?)null }, new { Checks = checks, editor.Recipients[0].Warning });
    }

    [Fact]
    public void LateAnswerForAnEarlierListIsIgnored()
    {
        var answers = new List<TaskCompletionSource<IReadOnlyDictionary<Guid, string>>>();
        var editor = CreateEditor(check: (_, _) =>
        {
            var answer = new TaskCompletionSource<IReadOnlyDictionary<Guid, string>>();
            answers.Add(answer);
            return answer.Task;
        });
        editor.Sender = Kira;
        editor.AddRecipient(Odo);
        editor.AddRecipient(VexCore);

        answers[1].SetResult(new Dictionary<Guid, string> { [Odo.InboxId] = "delivered", [VexCore.InboxId] = "delivered" });
        answers[0].SetResult(new Dictionary<Guid, string> { [Odo.InboxId] = "closedInbox" });

        Assert.All(editor.Recipients, recipient => Assert.Null(recipient.Warning));
    }

    [Fact]
    public void FailedCheckShowsNoWarnings()
    {
        var fail = false;
        var editor = CreateEditor(check: (_, ids) => fail
            ? Task.FromException<IReadOnlyDictionary<Guid, string>>(new HttpRequestException("Offline."))
            : Task.FromResult<IReadOnlyDictionary<Guid, string>>(ids.ToDictionary(id => id, _ => "closedInbox")));
        editor.Sender = Kira;
        editor.AddRecipient(Odo);
        fail = true;

        editor.AddRecipient(VexCore);

        Assert.Equal(new { Warnings = 0, ErrorMessage = (string?)null }, new { Warnings = editor.Recipients.Count(recipient => recipient.HasWarning), editor.ErrorMessage });
    }

    [Fact]
    public async Task UnreachedRecipientsDoNotStopTheSend()
    {
        var sent = false;
        var editor = CreateEditor(
            check: (_, ids) => Task.FromResult<IReadOnlyDictionary<Guid, string>>(ids.ToDictionary(id => id, _ => "closedInbox")),
            submit: _ =>
            {
                sent = true;
                return Task.FromResult(true);
            });
        editor.Sender = Kira;
        editor.AddRecipient(Odo);
        editor.MessageTitle = "Supply run";

        await editor.SaveCommand.ExecuteAsync();

        Assert.True(sent);
    }

    [Fact]
    public async Task SenderIsRequired()
    {
        var editor = CreateEditor();
        editor.AddRecipient(Odo);

        await editor.SaveCommand.ExecuteAsync();

        Assert.Equal("Choose a sender.", editor.ErrorMessage);
    }

    [Fact]
    public async Task AtLeastOneRecipientIsRequired()
    {
        var editor = CreateEditor();
        editor.Sender = Kira;

        await editor.SaveCommand.ExecuteAsync();

        Assert.Equal("Choose at least one recipient.", editor.ErrorMessage);
    }

    [Fact]
    public void NoSenderChosenIsShown() =>
        Assert.Equal("No sender chosen yet.", CreateEditor().SenderText);

    [Fact]
    public async Task SearchWithoutResultsSaysSo()
    {
        var editor = CreateEditor();

        await SearchAsync(editor, "Nobody");

        Assert.Equal("No results found.", editor.SearchMessage);
    }

    [Fact]
    public void FailedSearchSaysSomethingWentWrong()
    {
        var editor = new MessageEditorViewModel(new JsonLocalizer(), "en", "messages.newMessage", new MessageLimits(200, 128, 10000, 10), null,
            _ => Task.FromException<IReadOnlyList<MessageCharacterChoice>>(new HttpRequestException("Offline.")),
            null, NoMedia, _ => null, _ => Task.FromResult(false),
            _ => Task.FromResult(true));
        editor.SearchText = "Kira";

        editor.SearchCommand.Execute(null);

        Assert.Equal("Something went wrong.", editor.SearchMessage);
    }

    [Fact]
    public async Task ToolbarFormatsTheMessageText()
    {
        var editor = CreateEditor();
        editor.BodyEditor.Body = "Dock";
        editor.BodyEditor.SelectionStart = 0;
        editor.BodyEditor.SelectionEnd = 4;

        await editor.BodyEditor.BoldCommand.ExecuteAsync();

        Assert.Equal("**Dock**", editor.BodyEditor.Body);
    }

    [Fact]
    public async Task SavingWaitsForAToolbarPress()
    {
        string? sent = null;
        var editor = CreateEditor(submit: submitted =>
        {
            sent = submitted.BodyEditor.Body;
            return Task.FromResult(true);
        });
        editor.Sender = Kira;
        editor.AddRecipient(Odo);
        editor.BodyEditor.Body = "Dock";
        editor.BodyEditor.SelectionEnd = 4;

        await Task.WhenAll(editor.BodyEditor.BoldCommand.ExecuteAsync(), editor.SaveCommand.ExecuteAsync());

        Assert.Equal("**Dock**", sent);
    }

    [Fact]
    public void MediaCountUsesTheMessageLimit()
    {
        var editor = CreateEditor();

        editor.BodyEditor.Body = "![Map](media:6f1c2d6e-1b3a-4a51-9d21-3c1f6a6f0b01)";

        Assert.Equal("Pictures and videos: 1 of 10", editor.BodyEditor.MediaCountText);
    }

    [Fact]
    public void PreviewFollowsTheMessageText()
    {
        var editor = CreateEditor();

        editor.BodyEditor.Body = "# Dock";

        Assert.NotEmpty(editor.BodyEditor.Preview);
    }

    private static InboxChoice Inbox(Guid inboxId, Guid characterId, string character, string address, bool isOpen = true) =>
        new(inboxId, characterId, address, $"{character} [{address}]", isOpen ? address : $"{address} (closed)", isOpen);

    private static async Task SearchAsync(MessageEditorViewModel editor, string text)
    {
        editor.SearchText = text;
        await editor.SearchCommand.ExecuteAsync();
    }

    private static MessageEditorViewModel CreateEditor(
        int maximumRecipients = 200,
        Func<Guid, IReadOnlyList<Guid>, Task<IReadOnlyDictionary<Guid, string>>>? check = null,
        Func<MessageEditorViewModel, Task<bool>>? submit = null) =>
        new(new JsonLocalizer(), "en", "messages.newMessage", new MessageLimits(maximumRecipients, 128, 10000, 10), null,
            text => Task.FromResult<IReadOnlyList<MessageCharacterChoice>>(
                [.. Characters.Where(character => character.DisplayName.Contains(text, StringComparison.OrdinalIgnoreCase))]),
            check, NoMedia, _ => null, _ => Task.FromResult(false),
            submit ?? (_ => Task.FromResult(true)));

    private static Task<MediaChoice?> NoMedia() => Task.FromResult<MediaChoice?>(null);
}
