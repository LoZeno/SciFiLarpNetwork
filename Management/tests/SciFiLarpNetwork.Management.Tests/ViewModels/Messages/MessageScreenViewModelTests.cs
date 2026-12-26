using System.Net;
using System.Text.Json;
using SciFiLarpNetwork.Management.Api;
using SciFiLarpNetwork.Management.Localization;
using SciFiLarpNetwork.Management.ViewModels.ContentBodies.Preview;
using SciFiLarpNetwork.Common.ContentMarkdown.Blocks;
using SciFiLarpNetwork.Management.ViewModels.Media;
using SciFiLarpNetwork.Management.ViewModels.Messages;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.Messages;

public sealed class MessageScreenViewModelTests
{
    private static readonly Guid Kira = FakeMessageApi.KiraInboxId;
    private static readonly Guid Odo = FakeMessageApi.OdoInboxId;
    private static readonly Guid Jade = FakeMessageApi.JadeInboxId;

    [Fact]
    public async Task LoadListsMessagesNewestFirst()
    {
        var api = new FakeMessageApi();
        api.AddMessage("First", Kira, Odo);
        api.AddMessage("Second", Odo, Kira, Jade);

        var screen = await OpenAsync(api);

        Assert.Equal(
            [
                $"{Time(api.Messages[1].SentAtUtc)} · 2 - Odo [#odo@core] · Second · recipients: 2",
                $"{Time(api.Messages[0].SentAtUtc)} · 1 - Kira [#kira@core] · First · recipients: 1"
            ],
            screen.Messages.Select(message => message.DisplayName));
    }

    [Fact]
    public async Task EmptyListExplainsThereAreNoMessages()
    {
        var screen = await OpenAsync(new FakeMessageApi());

        Assert.Equal("No messages yet.", screen.MessagesPlaceholder);
    }

    [Fact]
    public async Task ReaderCannotSendOrReply()
    {
        var api = new FakeMessageApi { CanWrite = false };
        api.AddMessage("First", Kira, Odo);
        var screen = await OpenAsync(api);

        screen.SelectedMessage = screen.Messages[0];

        Assert.Equal(
            new { CanWrite = false, CanSend = false, CanReply = false },
            new { screen.CanWrite, CanSend = screen.NewMessageCommand.CanExecute(null), CanReply = screen.ReplyCommand.CanExecute(null) });
    }

    [Fact]
    public async Task SelectingAMessageOpensItsDetails()
    {
        var api = new FakeMessageApi();
        var message = api.AddMessage("Supply run", Kira, Odo, Jade);
        var screen = await OpenAsync(api);

        screen.SelectedMessage = screen.Messages[0];

        Assert.Equal(
            new
            {
                Title = "Supply run",
                Sender = "From: 1 - Kira [#kira@core]",
                SentAt = $"Sent: {Time(message.SentAtUtc)}",
                SentBy = "Sent by administrator: local-admin",
                RecipientsHeading = "Recipients (2)",
                HasReplyTo = false
            },
            new
            {
                Title = screen.DetailTitle,
                Sender = screen.DetailSender,
                SentAt = screen.DetailSentAt,
                SentBy = screen.DetailSentBy,
                screen.RecipientsHeading,
                screen.HasReplyTo
            });
    }

    [Fact]
    public async Task EveryOpeningAsksTheApiForTheDetails()
    {
        var api = new FakeMessageApi();
        api.AddMessage("First", Kira, Odo);
        api.AddMessage("Second", Kira, Odo);
        var screen = await OpenAsync(api);

        screen.SelectedMessage = screen.Messages[0];
        screen.SelectedMessage = screen.Messages[1];
        screen.SelectedMessage = screen.Messages[0];

        Assert.Equal(3, api.Openings.Count);
    }

    [Fact]
    public async Task DetailsMarkArchivedAndUnknownCharacters()
    {
        var api = new FakeMessageApi();
        api.ArchivedCharacters.Add(FakeMessageApi.OdoId);
        api.AddMessage("Supply run", Kira, Odo, Guid.NewGuid());
        var screen = await OpenAsync(api);

        screen.SelectedMessage = screen.Messages[0];

        Assert.Equal(["2 - Odo [#odo@core] (Archived)", "Unknown character"], screen.DetailRecipients.Select(line => line.Text));
    }

    [Fact]
    public async Task DetailsShowTheBodyAsPlayersWillSeeIt()
    {
        var api = new FakeMessageApi();
        var picture = api.AddMedia("Dock map", isVideo: false);
        var video = api.AddMedia("Launch", isVideo: true);
        api.Messages.Add(new FakeMessage(Guid.NewGuid(), Kira, [Odo], "Supply run",
            $"**Meet** at the dock.\n\n![Map of the dock](media:{picture.Id:D})\n\n![Launch day](media:{video.Id:D})",
            DateTimeOffset.UnixEpoch, null));
        var screen = await OpenAsync(api);

        screen.SelectedMessage = screen.Messages[0];

        Assert.Equal(
            ["text:Meet at the dock.", "picture:Map of the dock:7 bytes", "video:Launch day:Launch · video/mp4 · 3 MB"],
            screen.DetailPreview.Select(Describe));
    }

    [Fact]
    public async Task DetailsListEachAttachmentWithItsBodyAsPlayersSeeIt()
    {
        var api = new FakeMessageApi();
        var picture = api.AddMedia("Dock map", isVideo: false);
        api.Messages.Add(new FakeMessage(Guid.NewGuid(), Kira, [Odo], "Supply run", "See the plans.",
            DateTimeOffset.UnixEpoch, null, SentByPlayer: true,
            Attachments:
            [
                new FakeAttachment("Dock plan", $"**Pier** four.\n\n![Map of the dock](media:{picture.Id:D})"),
                new FakeAttachment("Crew list", "Kira, Odo.")
            ]));
        var screen = await OpenAsync(api);

        screen.SelectedMessage = screen.Messages[0];

        Assert.Equal(
            new
            {
                Heading = "Attachments (2)",
                Attachments = "Dock plan|text:Pier four.,picture:Map of the dock:7 bytes / Crew list|text:Kira, Odo."
            },
            new
            {
                Heading = screen.AttachmentsHeading,
                Attachments = string.Join(" / ", screen.DetailAttachments
                    .Select(attachment => $"{attachment.Title}|{string.Join(",", attachment.Preview.Select(Describe))}"))
            });
    }

    [Fact]
    public async Task AttachmentsAndThePlayerSenderAreLabelledInItalian()
    {
        var api = new FakeMessageApi();
        api.Messages.Add(new FakeMessage(Guid.NewGuid(), Kira, [Odo], "Supply run", "See the plans.",
            DateTimeOffset.UnixEpoch, null, SentByPlayer: true, Attachments: [new FakeAttachment("Dock plan", "Pier four.")]));
        var screen = await OpenAsync(api);
        screen.SelectedMessage = screen.Messages[0];

        screen.Locale = "it";

        Assert.Equal(("Allegati (1)", "Inviato dal giocatore", 1),
            (screen.AttachmentsHeading, screen.DetailSentBy, api.Openings.Count));
    }

    [Fact]
    public async Task MessageWithoutAttachmentsShowsNoAttachmentsSection()
    {
        var api = new FakeMessageApi();
        api.AddMessage("Supply run", Kira, Odo);
        var screen = await OpenAsync(api);

        screen.SelectedMessage = screen.Messages[0];

        Assert.False(screen.HasAttachments);
    }

    [Theory]
    [InlineData("en", "Encryption level: 2")]
    [InlineData("it", "Livello di cifratura: 2")]
    public async Task DetailsShowTheEncryptionLevel(string locale, string expected)
    {
        var api = new FakeMessageApi();
        api.Messages.Add(new FakeMessage(Guid.NewGuid(), Kira, [Odo], "Supply run", "Meet at the dock.",
            DateTimeOffset.UnixEpoch, null, SentByPlayer: true, EncryptionLevel: 2));
        var screen = await OpenAsync(api);
        screen.SelectedMessage = screen.Messages[0];

        screen.Locale = locale;

        Assert.Equal(expected, screen.DetailEncryptionLevel);
    }

    [Fact]
    public async Task MessageAPlayerSentSaysSoInsteadOfAnAdministrator()
    {
        var api = new FakeMessageApi();
        api.Messages.Add(new FakeMessage(Guid.NewGuid(), Kira, [Odo], "Supply run", "Meet at the dock.",
            DateTimeOffset.UnixEpoch, null, SentByPlayer: true));
        var screen = await OpenAsync(api);

        screen.SelectedMessage = screen.Messages[0];

        Assert.Equal("Sent by the player", screen.DetailSentBy);
    }

    [Fact]
    public async Task MediaChosenInTheMessageDialogIsPlacedInTheText()
    {
        var api = new FakeMessageApi();
        var picture = api.AddMedia("Dock map", isVideo: false);
        var dialogs = new FakeMessageDialogs
        {
            OnMessageEditor = editor => editor.BodyEditor.InsertMediaCommand.ExecuteAsync(),
            OnMediaLibrary = ChooseFirstAsync
        };
        var screen = await OpenAsync(api, dialogs);

        await screen.NewMessageCommand.ExecuteAsync();

        Assert.Equal($"![Dock map](media:{picture.Id:D})", dialogs.LastEditor!.BodyEditor.Body);
    }

    [Fact]
    public async Task UploadFromTheMessageDialogRecordsTheMessagesOrigin()
    {
        var api = new FakeMessageApi();
        var dialogs = new FakeMessageDialogs
        {
            PickedFile = new PickedMediaFile("map.png", [1, 2, 3]),
            OnMessageEditor = editor => editor.BodyEditor.InsertMediaCommand.ExecuteAsync(),
            OnMediaLibrary = library => library.UploadCommand.ExecuteAsync()
        };
        var screen = await OpenAsync(api, dialogs);

        await screen.NewMessageCommand.ExecuteAsync();

        Assert.Equal("messages", api.Uploads.Single().Origin);
    }

    [Theory]
    [InlineData("en", "Messages")]
    [InlineData("it", "Messaggi")]
    public async Task MediaLibraryNamesTheMessagesOrigin(string locale, string label)
    {
        var dialogs = new FakeMessageDialogs { OnMessageEditor = editor => editor.BodyEditor.InsertMediaCommand.ExecuteAsync() };
        var screen = await OpenAsync(new FakeMessageApi(), dialogs, locale);

        await screen.NewMessageCommand.ExecuteAsync();

        Assert.Equal(label, dialogs.LastLibrary!.OriginChoices.Single(choice => choice.Origin == "messages").Label);
    }

    [Fact]
    public async Task MediaLibraryButtonUploadsWithTheMessagesOrigin()
    {
        var api = new FakeMessageApi();
        var dialogs = new FakeMessageDialogs
        {
            PickedFile = new PickedMediaFile("map.png", [1, 2, 3]),
            OnMediaLibrary = library => library.UploadCommand.ExecuteAsync()
        };
        var screen = await OpenAsync(api, dialogs);

        await screen.OpenMediaLibraryCommand.ExecuteAsync();

        Assert.Equal("messages", api.Uploads.Single().Origin);
    }

    [Fact]
    public async Task ReaderCanOpenTheMediaLibrary()
    {
        var screen = await OpenAsync(new FakeMessageApi { CanWrite = false });

        Assert.True(screen.OpenMediaLibraryCommand.CanExecute(null));
    }

    [Fact]
    public async Task MediaLibraryCannotOpenWithoutItsLink()
    {
        var screen = await OpenAsync(new FakeMessageApi { LinksMedia = false });

        Assert.False(screen.OpenMediaLibraryCommand.CanExecute(null));
    }

    [Theory]
    [InlineData("en", "Media library")]
    [InlineData("it", "Libreria multimediale")]
    public async Task MediaLibraryButtonIsLabelled(string locale, string label)
    {
        var screen = await OpenAsync(new FakeMessageApi(), locale: locale);

        Assert.Equal(label, screen.MediaLibraryLabel);
    }

    [Fact]
    public async Task SentBodyIsTheTextAsTyped()
    {
        var api = new FakeMessageApi();
        var dialogs = new FakeMessageDialogs { OnMessageEditor = editor => WriteAsync(editor, "Kira", ["Odo"]) };
        var screen = await OpenAsync(api, dialogs);

        await screen.NewMessageCommand.ExecuteAsync();

        Assert.Equal("Meet at the dock.\nBring crates.", api.Messages.Single().Body);
    }

    [Fact]
    public async Task NoMessageSelectedAsksToSelectOne()
    {
        var api = new FakeMessageApi();
        api.AddMessage("First", Kira, Odo);

        var screen = await OpenAsync(api);

        Assert.Equal("Select a message to read it.", screen.DetailsPlaceholder);
    }

    [Fact]
    public async Task NextLoadsTheFollowingPage()
    {
        var api = new FakeMessageApi();
        for (var index = 0; index < 51; index++)
        {
            api.AddMessage($"Message {index}", Kira, Odo);
        }

        var screen = await OpenAsync(api);

        await screen.NextMessagesCommand.ExecuteAsync();

        Assert.Equal(new { Page = "Page 2 of 2 (51 in total)", Title = "Message 0" },
            new { Page = screen.MessagePage, Title = screen.Messages.Single().DisplayName.Split(" · ")[2] });
    }

    [Fact]
    public async Task ChoosingAFoundCharacterListsItsIncomingMessages()
    {
        var api = new FakeMessageApi();
        api.AddMessage("To Odo", Kira, Odo);
        api.AddMessage("To Kira", Odo, Kira);
        var screen = await OpenAsync(api);

        await FilterAsync(screen, "Kira");

        Assert.Equal(
            new { Filter = "Showing the incoming messages of 1 - Kira — Ann.", Titles = "To Kira" },
            new { Filter = screen.FilterText, Titles = string.Join(',', screen.Messages.Select(message => message.DisplayName.Split(" · ")[2])) });
    }

    [Fact]
    public async Task FilteredCharacterWithoutMessagesSaysSo()
    {
        var api = new FakeMessageApi();
        api.AddMessage("To Odo", Kira, Odo);
        var screen = await OpenAsync(api);

        await FilterAsync(screen, "Jade");

        Assert.Equal("This character has no incoming messages.", screen.MessagesPlaceholder);
    }

    [Fact]
    public async Task SearchWithoutResultsSaysSo()
    {
        var screen = await OpenAsync(new FakeMessageApi());
        screen.FilterSearchText = "Nobody";

        await screen.FindCharactersCommand.ExecuteAsync();

        Assert.Equal("No results found.", screen.FilterSearchMessage);
    }

    [Fact]
    public async Task ShowAllMessagesClearsTheFilter()
    {
        var api = new FakeMessageApi();
        api.AddMessage("To Odo", Kira, Odo);
        api.AddMessage("To Kira", Odo, Kira);
        var screen = await OpenAsync(api);
        await FilterAsync(screen, "Kira");

        await screen.ShowAllMessagesCommand.ExecuteAsync();

        Assert.Equal(new { Filter = "Showing all messages.", Count = 2 }, new { Filter = screen.FilterText, screen.Messages.Count });
    }

    [Fact]
    public async Task NewMessageSendsTheChosenSenderRecipientsTitleAndText()
    {
        var api = new FakeMessageApi();
        var dialogs = new FakeMessageDialogs { OnMessageEditor = editor => WriteAsync(editor, "Kira", ["Odo", "Jade"]) };
        var screen = await OpenAsync(api, dialogs);

        await screen.NewMessageCommand.ExecuteAsync();

        var body = JsonDocument.Parse(api.Submissions.Single().Body!).RootElement;
        Assert.Equal(
            new
            {
                Action = "send-message",
                MessageId = dialogs.LastEditor!.MessageId,
                Sender = Kira,
                Recipients = $"{Odo},{Jade}",
                Title = (string?)"Supply run",
                Text = (string?)"Meet at the dock.\nBring crates.",
                ReplyTo = JsonValueKind.Null
            },
            new
            {
                Action = api.Submissions.Single().ActionName,
                MessageId = body.GetProperty("messageId").GetGuid(),
                Sender = body.GetProperty("senderInboxId").GetGuid(),
                Recipients = string.Join(',', body.GetProperty("recipientInboxIds").EnumerateArray().Select(id => id.GetGuid())),
                Title = body.GetProperty("title").GetString(),
                Text = body.GetProperty("body").GetString(),
                ReplyTo = body.GetProperty("replyToMessageId").ValueKind
            });
    }

    [Fact]
    public async Task SentMessageIsOpenedAfterTheDialogCloses()
    {
        var api = new FakeMessageApi();
        var screen = await OpenAsync(api, new FakeMessageDialogs { OnMessageEditor = editor => WriteAsync(editor, "Kira", ["Odo"]) });

        await screen.NewMessageCommand.ExecuteAsync();

        Assert.Equal(new { Title = "Supply run", Selected = (Guid?)api.Messages.Single().Id },
            new { Title = screen.DetailTitle, Selected = screen.SelectedMessage?.MessageId });
    }

    [Fact]
    public async Task SendingDoesNotCountAsAnOpening()
    {
        var api = new FakeMessageApi();
        var screen = await OpenAsync(api, new FakeMessageDialogs { OnMessageEditor = editor => WriteAsync(editor, "Kira", ["Odo"]) });

        await screen.NewMessageCommand.ExecuteAsync();

        Assert.Empty(api.Openings);
    }

    [Fact]
    public async Task NewMessageFromAFilteredListStartsWithThatCharacterAsRecipient()
    {
        var api = new FakeMessageApi();
        var dialogs = new FakeMessageDialogs();
        var screen = await OpenAsync(api, dialogs);
        await FilterAsync(screen, "Odo");

        await screen.NewMessageCommand.ExecuteAsync();

        Assert.Equal([Odo], dialogs.LastEditor!.Recipients.Select(recipient => recipient.Inbox.InboxId));
    }

    [Fact]
    public async Task CancelledDialogSendsNothing()
    {
        var api = new FakeMessageApi();
        var screen = await OpenAsync(api, new FakeMessageDialogs());

        await screen.NewMessageCommand.ExecuteAsync();

        Assert.Empty(api.Submissions);
    }

    [Fact]
    public async Task FailedSendShowsTheErrorInTheDialog()
    {
        var api = new FakeMessageApi();
        api.Failures["send-message"] = new ManagementApiException("errors.archivedCharacters", HttpStatusCode.Conflict);
        var dialogs = new FakeMessageDialogs { OnMessageEditor = editor => WriteAsync(editor, "Kira", ["Odo"]) };
        var screen = await OpenAsync(api, dialogs);

        await screen.NewMessageCommand.ExecuteAsync();

        Assert.Equal(
            "An archived character cannot send messages. Unarchive it first.",
            dialogs.LastEditor!.ErrorMessage);
    }

    [Fact]
    public async Task SavingAgainAfterAFailureSendsTheSameMessageIdentifier()
    {
        var api = new FakeMessageApi();
        api.Failures["send-message"] = new HttpRequestException("Connection lost.");
        var dialogs = new FakeMessageDialogs
        {
            OnMessageEditor = async editor =>
            {
                await WriteAsync(editor, "Kira", ["Odo"]);
                await editor.SaveCommand.ExecuteAsync();
            }
        };
        var screen = await OpenAsync(api, dialogs);

        await screen.NewMessageCommand.ExecuteAsync();

        Assert.Single(api.Submissions.Select(submission => JsonDocument.Parse(submission.Body!).RootElement.GetProperty("messageId").GetGuid()).Distinct());
    }

    [Fact]
    public async Task ReplyStartsFromTheFirstRecipientToTheSenderWithAReplyTitle()
    {
        var api = new FakeMessageApi();
        api.AddMessage("Supply run", Kira, Odo, Jade);
        var dialogs = new FakeMessageDialogs();
        var screen = await OpenAsync(api, dialogs);
        screen.SelectedMessage = screen.Messages[0];

        await screen.ReplyCommand.ExecuteAsync();

        var editor = dialogs.LastEditor!;
        Assert.Equal(
            new { Sender = (Guid?)Odo, Recipients = Kira.ToString(), Title = "Re: Supply run", Heading = "Reply to message" },
            new
            {
                Sender = editor.Sender?.InboxId,
                Recipients = string.Join(',', editor.Recipients.Select(recipient => recipient.Inbox.InboxId)),
                Title = editor.MessageTitle,
                Heading = editor.Title
            });
    }

    [Fact]
    public async Task ReplyFromAFilteredListIsSentByTheListedCharacter()
    {
        var api = new FakeMessageApi();
        api.AddMessage("Supply run", Kira, Odo, Jade);
        var dialogs = new FakeMessageDialogs();
        var screen = await OpenAsync(api, dialogs);
        await FilterAsync(screen, "Jade");
        screen.SelectedMessage = screen.Messages[0];

        await screen.ReplyCommand.ExecuteAsync();

        Assert.Equal(Jade, dialogs.LastEditor!.Sender?.InboxId);
    }

    [Fact]
    public async Task ReplyTitleIsCutToTheTitleLimit()
    {
        var api = new FakeMessageApi();
        api.AddMessage(new string('t', 126), Kira, Odo);
        var dialogs = new FakeMessageDialogs();
        var screen = await OpenAsync(api, dialogs);
        screen.SelectedMessage = screen.Messages[0];

        await screen.ReplyCommand.ExecuteAsync();

        Assert.Equal($"Re: {new string('t', 124)}", dialogs.LastEditor!.MessageTitle);
    }

    [Fact]
    public async Task ReplyTitleCutNeverSplitsACharacterInHalf()
    {
        // "Re: " and 123 letters fill 127 places, so the emoji's two halves sit on either side of the 128 limit.
        var api = new FakeMessageApi();
        api.AddMessage($"{new string('t', 123)}\U0001F680", Kira, Odo);
        var dialogs = new FakeMessageDialogs();
        var screen = await OpenAsync(api, dialogs);
        screen.SelectedMessage = screen.Messages[0];

        await screen.ReplyCommand.ExecuteAsync();

        Assert.Equal($"Re: {new string('t', 123)}", dialogs.LastEditor!.MessageTitle);
    }

    [Fact]
    public async Task ReplyToAReplyKeepsASinglePrefix()
    {
        var api = new FakeMessageApi();
        api.AddMessage("Re: Supply run", Kira, Odo);
        var dialogs = new FakeMessageDialogs();
        var screen = await OpenAsync(api, dialogs);
        screen.SelectedMessage = screen.Messages[0];

        await screen.ReplyCommand.ExecuteAsync();

        Assert.Equal("Re: Supply run", dialogs.LastEditor!.MessageTitle);
    }

    [Fact]
    public async Task ReplySendsTheSourceMessage()
    {
        var api = new FakeMessageApi();
        var source = api.AddMessage("Supply run", Kira, Odo);
        var screen = await OpenAsync(api, new FakeMessageDialogs { OnMessageEditor = editor => editor.SaveCommand.ExecuteAsync() });
        screen.SelectedMessage = screen.Messages[0];

        await screen.ReplyCommand.ExecuteAsync();

        Assert.Equal(source.Id,
            JsonDocument.Parse(api.Submissions.Single().Body!).RootElement.GetProperty("replyToMessageId").GetGuid());
    }

    [Fact]
    public async Task ReplyShowsItsSourceAndOpensIt()
    {
        var api = new FakeMessageApi();
        var source = api.AddMessage("Supply run", Kira, Odo);
        api.Messages.Add(new FakeMessage(Guid.NewGuid(), Odo, [Kira], "Re: Supply run", "On my way.", DateTimeOffset.UnixEpoch.AddYears(60), source.Id));
        var screen = await OpenAsync(api);
        screen.SelectedMessage = screen.Messages.Single(message => message.MessageId != source.Id);
        var replyTo = screen.DetailReplyTo;

        await screen.OpenReplySourceCommand.ExecuteAsync();

        Assert.Equal(new { ReplyTo = "In reply to: Supply run", Title = "Supply run" }, new { ReplyTo = replyTo, Title = screen.DetailTitle });
    }

    [Fact]
    public async Task SwitchingLanguageRelabelsTheOpenMessageWithoutOpeningItAgain()
    {
        var api = new FakeMessageApi();
        api.ArchivedCharacters.Add(FakeMessageApi.OdoId);
        api.AddMessage("Supply run", Kira, Odo, Guid.NewGuid());
        var screen = await OpenAsync(api);
        screen.SelectedMessage = screen.Messages[0];

        screen.Locale = "it";

        Assert.Equal(
            new
            {
                Sender = "Da: 1 - Kira [#kira@core]",
                Heading = "Destinatari (2)",
                Recipients = "2 - Odo [#odo@core] (Archiviato), Personaggio sconosciuto",
                Openings = 1
            },
            new
            {
                Sender = screen.DetailSender,
                Heading = screen.RecipientsHeading,
                Recipients = string.Join(", ", screen.DetailRecipients.Select(line => line.Text)),
                Openings = api.Openings.Count
            });
    }

    [Fact]
    public async Task SwitchingLanguageTellsTheViewEveryDetailChanged()
    {
        var api = new FakeMessageApi();
        api.AddMessage("Supply run", Kira, Odo);
        var screen = await OpenAsync(api);
        screen.SelectedMessage = screen.Messages[0];
        var changed = new HashSet<string?>();
        screen.PropertyChanged += (_, args) => changed.Add(args.PropertyName);

        screen.Locale = "it";

        Assert.Superset(
            new HashSet<string?>
            {
                nameof(screen.DetailSender), nameof(screen.DetailSentAt), nameof(screen.DetailSentBy), nameof(screen.DetailReplyTo),
                nameof(screen.RecipientsHeading), nameof(screen.DetailRecipients), nameof(screen.DetailsPlaceholder)
            },
            changed);
    }

    [Fact]
    public async Task SwitchingLanguageRelabelsTheDetailsPlaceholder()
    {
        var screen = await OpenAsync(new FakeMessageApi());

        screen.Locale = "it";

        Assert.Equal("Seleziona un messaggio per leggerlo.", screen.DetailsPlaceholder);
    }

    [Fact]
    public async Task ItalianLabelsAgreeWithMessaggio()
    {
        var screen = await OpenAsync(new FakeMessageApi(), locale: "it");

        Assert.Equal(new { New = "Nuovo", Empty = (string?)"Ancora nessun messaggio." }, new { New = screen.NewLabel, Empty = screen.MessagesPlaceholder });
    }

    [Fact]
    public async Task ListEntryCountsTheAddressesNotReached()
    {
        var api = new FakeMessageApi();
        var message = api.AddMessage("Supply run", Kira, [Odo], ["#high-council@evronian-empire"]);

        var screen = await OpenAsync(api);

        Assert.Equal(
            $"{Time(message.SentAtUtc)} · 1 - Kira [#kira@core] · Supply run · recipients: 2 · not delivered: 1",
            screen.Messages.Single().DisplayName);
    }

    [Fact]
    public async Task DetailsShowTheAddressesNotReachedApart()
    {
        var api = new FakeMessageApi();
        api.AddMessage("Supply run", Kira, [Odo], ["#high-council@evronian-empire"]);
        var screen = await OpenAsync(api);

        screen.SelectedMessage = screen.Messages[0];

        Assert.Equal(
            [new MessageRecipientLine("2 - Odo [#odo@core]", true), new MessageRecipientLine("#high-council@evronian-empire — Not delivered", false)],
            screen.DetailRecipients);
    }

    [Fact]
    public async Task FoundCharactersListTheirInboxAddressesInEveryNetwork()
    {
        var api = new FakeMessageApi();
        api.AddInbox(FakeMessageApi.KiraId, FakeMessageApi.RimNetworkId, "kira-rim", isOpen: false);
        var screen = await OpenAsync(api);
        screen.FilterSearchText = "Kira";

        await screen.FindCharactersCommand.ExecuteAsync();

        Assert.Equal(
            ["1 - Kira [#kira@core]", "1 - Kira [#kira-rim@rim]"],
            screen.FoundCharacters.Single().Inboxes.Select(inbox => inbox.DisplayName));
    }

    [Fact]
    public async Task InboxFilterOffersAllInboxesThenEachAddress()
    {
        var api = new FakeMessageApi();
        api.AddInbox(FakeMessageApi.KiraId, FakeMessageApi.RimNetworkId, "kira-rim", isOpen: false);
        var screen = await OpenAsync(api);

        await FilterAsync(screen, "Kira");

        Assert.Equal(
            new { Options = "All inboxes,#kira@core,#kira-rim@rim (closed)", Chosen = (string?)"All inboxes", Shown = true },
            new
            {
                Options = string.Join(',', screen.InboxFilterOptions.Select(option => option.DisplayName)),
                Chosen = screen.SelectedInboxFilter?.DisplayName,
                Shown = screen.HasInboxFilter
            });
    }

    [Fact]
    public async Task SwitchingLanguageRelabelsTheInboxFilterAndKeepsTheChosenInbox()
    {
        var api = new FakeMessageApi();
        var rim = api.AddInbox(FakeMessageApi.KiraId, FakeMessageApi.RimNetworkId, "kira-rim", isOpen: false);
        var screen = await OpenAsync(api);
        await FilterAsync(screen, "Kira");
        screen.SelectedInboxFilter = screen.InboxFilterOptions.Single(option => option.Inbox?.InboxId == rim);

        screen.Locale = "it";

        Assert.Equal(
            new { Options = "Tutte le caselle,#kira@core,#kira-rim@rim (chiusa)", Chosen = (Guid?)rim },
            new
            {
                Options = string.Join(',', screen.InboxFilterOptions.Select(option => option.DisplayName)),
                Chosen = screen.SelectedInboxFilter?.Inbox?.InboxId
            });
    }

    [Fact]
    public async Task SwitchingLanguageRelabelsTheArchivedTagInTheFilterText()
    {
        var api = new FakeMessageApi();
        api.ArchivedCharacters.Add(FakeMessageApi.OdoId);
        var screen = await OpenAsync(api);
        await FilterAsync(screen, "Odo");
        screen.SelectedInboxFilter = screen.InboxFilterOptions[1];

        screen.Locale = "it";

        Assert.Equal("Sono mostrati i messaggi in arrivo di 2 - Odo [#odo@core] (Archiviato).", screen.FilterText);
    }

    [Fact]
    public async Task SwitchingLanguageRelabelsTheInboxesOfFoundCharacters()
    {
        var api = new FakeMessageApi();
        api.AddInbox(FakeMessageApi.KiraId, FakeMessageApi.RimNetworkId, "kira-rim", isOpen: false);
        var screen = await OpenAsync(api);
        screen.FilterSearchText = "Kira";
        await screen.FindCharactersCommand.ExecuteAsync();

        screen.Locale = "it";

        Assert.Equal(["#kira@core", "#kira-rim@rim (chiusa)"], screen.FoundCharacters.Single().Inboxes.Select(inbox => inbox.Label));
    }

    [Fact]
    public async Task ChoosingAnInboxListsOnlyItsIncomingMessages()
    {
        var api = new FakeMessageApi();
        var rim = api.AddInbox(FakeMessageApi.KiraId, FakeMessageApi.RimNetworkId, "kira-rim");
        api.AddMessage("To core", Odo, Kira);
        api.AddMessage("To rim", Odo, rim);
        var screen = await OpenAsync(api);
        await FilterAsync(screen, "Kira");

        screen.SelectedInboxFilter = screen.InboxFilterOptions.Single(option => option.Inbox?.InboxId == rim);

        Assert.Equal(
            new { Filter = "Showing the incoming messages of 1 - Kira [#kira-rim@rim].", Titles = "To rim", Loaded = $"inboxId={rim:D}" },
            new
            {
                Filter = screen.FilterText,
                Titles = string.Join(',', screen.Messages.Select(message => message.DisplayName.Split(" · ")[2])),
                Loaded = api.ListLoads[^1].Split('&')[1]
            });
    }

    [Fact]
    public async Task AllInboxesListsEveryIncomingMessageOfTheCharacterAgain()
    {
        var api = new FakeMessageApi();
        var rim = api.AddInbox(FakeMessageApi.KiraId, FakeMessageApi.RimNetworkId, "kira-rim");
        api.AddMessage("To core", Odo, Kira);
        api.AddMessage("To rim", Odo, rim);
        var screen = await OpenAsync(api);
        await FilterAsync(screen, "Kira");
        screen.SelectedInboxFilter = screen.InboxFilterOptions[2];

        screen.SelectedInboxFilter = screen.InboxFilterOptions[0];

        Assert.Equal(2, screen.Messages.Count);
    }

    [Fact]
    public async Task OnlyUndeliveredListsMessagesWithAnAddressNotReached()
    {
        var api = new FakeMessageApi();
        api.AddMessage("Reached", Kira, Odo);
        api.AddMessage("Missed one", Kira, [Odo], ["#nobody@core"]);
        var screen = await OpenAsync(api);

        screen.OnlyUndelivered = true;

        Assert.Equal(
            new { Titles = "Missed one", Filter = "Showing all messages. Only messages with undelivered addresses are shown.", Loaded = "undelivered=true" },
            new
            {
                Titles = string.Join(',', screen.Messages.Select(message => message.DisplayName.Split(" · ")[2])),
                Filter = screen.FilterText,
                Loaded = api.ListLoads[^1].Split('?')[1]
            });
    }

    [Fact]
    public async Task OnlyUndeliveredWithoutMessagesSaysSo()
    {
        var api = new FakeMessageApi();
        api.AddMessage("Reached", Kira, Odo);
        var screen = await OpenAsync(api);

        screen.OnlyUndelivered = true;

        Assert.Equal("No messages with undelivered addresses.", screen.MessagesPlaceholder);
    }

    [Fact]
    public async Task OnlyUndeliveredStaysWhenACharacterIsChosen()
    {
        var api = new FakeMessageApi();
        api.AddMessage("Reached", Odo, Kira);
        api.AddMessage("Missed one", Odo, [Kira], ["#nobody@core"]);
        var screen = await OpenAsync(api);
        screen.OnlyUndelivered = true;

        await FilterAsync(screen, "Kira");

        Assert.Equal(
            new { Titles = "Missed one", Loaded = $"characterId={FakeMessageApi.KiraId:D}&undelivered=true" },
            new
            {
                Titles = string.Join(',', screen.Messages.Select(message => message.DisplayName.Split(" · ")[2])),
                Loaded = api.ListLoads[^1].Split('?')[1]
            });
    }

    [Fact]
    public async Task NewMessageFromAnInboxFilterStartsWithThatInboxAsRecipient()
    {
        var api = new FakeMessageApi();
        var rim = api.AddInbox(FakeMessageApi.KiraId, FakeMessageApi.RimNetworkId, "kira-rim");
        var dialogs = new FakeMessageDialogs();
        var screen = await OpenAsync(api, dialogs);
        await FilterAsync(screen, "Kira");
        screen.SelectedInboxFilter = screen.InboxFilterOptions.Single(option => option.Inbox?.InboxId == rim);

        await screen.NewMessageCommand.ExecuteAsync();

        Assert.Equal([rim], dialogs.LastEditor!.Recipients.Select(recipient => recipient.Inbox.InboxId));
    }

    [Fact]
    public async Task NewMessageForACharacterWithManyInboxesStartsWithoutRecipient()
    {
        var api = new FakeMessageApi();
        api.AddInbox(FakeMessageApi.KiraId, FakeMessageApi.RimNetworkId, "kira-rim");
        var dialogs = new FakeMessageDialogs();
        var screen = await OpenAsync(api, dialogs);
        await FilterAsync(screen, "Kira");

        await screen.NewMessageCommand.ExecuteAsync();

        Assert.Empty(dialogs.LastEditor!.Recipients);
    }

    [Fact]
    public async Task MessageDialogWarnsAboutRecipientsItWouldNotReach()
    {
        var api = new FakeMessageApi();
        api.Deliveries[Jade] = "noCommonNetwork";
        var dialogs = new FakeMessageDialogs
        {
            OnMessageEditor = async editor =>
            {
                foreach (var name in new[] { "Odo", "Jade" })
                {
                    editor.SearchText = name;
                    await editor.SearchCommand.ExecuteAsync();
                    editor.AddRecipientCommand.Execute(null);
                }

                editor.SearchText = "Kira";
                await editor.SearchCommand.ExecuteAsync();
                editor.SetSenderCommand.Execute(null);
            }
        };
        var screen = await OpenAsync(api, dialogs);

        await screen.NewMessageCommand.ExecuteAsync();

        Assert.Equal(
            new { Warnings = "|Not delivered: no network in common", Sender = Kira, Recipients = $"{Odo},{Jade}" },
            new
            {
                Warnings = string.Join('|', dialogs.LastEditor!.Recipients.Select(recipient => recipient.Warning)),
                api.DeliveryChecks[^1].Sender,
                Recipients = string.Join(',', api.DeliveryChecks[^1].Recipients)
            });
    }

    [Fact]
    public async Task MessageSentToAnUnreachedInboxShowsItNotDelivered()
    {
        var api = new FakeMessageApi();
        api.Deliveries[Jade] = "closedInbox";
        var screen = await OpenAsync(api, new FakeMessageDialogs { OnMessageEditor = editor => WriteAsync(editor, "Kira", ["Odo", "Jade"]) });

        await screen.NewMessageCommand.ExecuteAsync();

        Assert.Equal(
            [new MessageRecipientLine("2 - Odo [#odo@core]", true), new MessageRecipientLine("#jade@core — Not delivered", false)],
            screen.DetailRecipients);
    }

    [Fact]
    public async Task ReplyFromAnInboxFilterIsSentFromThatInbox()
    {
        var api = new FakeMessageApi();
        var rim = api.AddInbox(FakeMessageApi.KiraId, FakeMessageApi.RimNetworkId, "kira-rim");
        api.AddMessage("Supply run", Odo, Kira, rim);
        var dialogs = new FakeMessageDialogs();
        var screen = await OpenAsync(api, dialogs);
        await FilterAsync(screen, "Kira");
        screen.SelectedInboxFilter = screen.InboxFilterOptions.Single(option => option.Inbox?.InboxId == rim);
        screen.SelectedMessage = screen.Messages[0];

        await screen.ReplyCommand.ExecuteAsync();

        Assert.Equal(rim, dialogs.LastEditor!.Sender?.InboxId);
    }

    [Fact]
    public async Task ReplyIsNotSentFromAClosedInbox()
    {
        var api = new FakeMessageApi();
        api.AddMessage("Supply run", Kira, Odo);
        api.Inboxes[Odo] = api.Inboxes[Odo] with { IsOpen = false };
        var dialogs = new FakeMessageDialogs();
        var screen = await OpenAsync(api, dialogs);
        screen.SelectedMessage = screen.Messages[0];

        await screen.ReplyCommand.ExecuteAsync();

        Assert.Equal(
            new { Sender = (Guid?)null, Recipients = Kira.ToString() },
            new
            {
                Sender = dialogs.LastEditor!.Sender?.InboxId,
                Recipients = string.Join(',', dialogs.LastEditor.Recipients.Select(recipient => recipient.Inbox.InboxId))
            });
    }

    [Fact]
    public async Task ReplyDoesNotStartFromAnAddressNotReached()
    {
        var api = new FakeMessageApi();
        api.AddMessage("Supply run", Kira, [Odo], ["#nobody@core"]);
        var dialogs = new FakeMessageDialogs();
        var screen = await OpenAsync(api, dialogs);
        screen.SelectedMessage = screen.Messages[0];

        await screen.ReplyCommand.ExecuteAsync();

        Assert.Equal(Odo, dialogs.LastEditor!.Sender?.InboxId);
    }

    [Fact]
    public async Task ReplyToASenderInboxThatIsGoneStartsWithoutRecipient()
    {
        var api = new FakeMessageApi();
        api.AddMessage("Supply run", Guid.NewGuid(), Odo);
        var dialogs = new FakeMessageDialogs();
        var screen = await OpenAsync(api, dialogs);
        screen.SelectedMessage = screen.Messages[0];

        await screen.ReplyCommand.ExecuteAsync();

        Assert.Empty(dialogs.LastEditor!.Recipients);
    }

    internal static async Task WriteAsync(MessageEditorViewModel editor, string sender, IReadOnlyList<string> recipients)
    {
        editor.SearchText = sender;
        await editor.SearchCommand.ExecuteAsync();
        editor.SetSenderCommand.Execute(null);
        foreach (var recipient in recipients)
        {
            editor.SearchText = recipient;
            await editor.SearchCommand.ExecuteAsync();
            editor.AddRecipientCommand.Execute(null);
        }

        editor.MessageTitle = "Supply run";
        editor.BodyEditor.Body = "Meet at the dock.\nBring crates.";
        await editor.SaveCommand.ExecuteAsync();
    }

    private static async Task FilterAsync(MessageScreenViewModel screen, string name)
    {
        screen.FilterSearchText = name;
        await screen.FindCharactersCommand.ExecuteAsync();
        screen.SelectedFoundCharacter = screen.FoundCharacters[0];
    }

    private static Task ChooseFirstAsync(MediaLibraryViewModel library)
    {
        library.SelectedItem = library.Items[0];
        library.ChooseCommand.Execute(null);
        return Task.CompletedTask;
    }

    private static string Describe(ContentBlock block) => block switch
    {
        ContentTextBlock text => $"text:{text.PlainText}",
        ContentPreviewPicture picture => $"picture:{picture.Text}:{picture.Content?.Length} bytes",
        ContentPreviewVideo video => $"video:{video.Text}:{video.Description}",
        _ => block.GetType().Name
    };

    private static string Time(DateTimeOffset value) => value.ToLocalTime().ToString("g", System.Globalization.CultureInfo.CurrentCulture);

    private static async Task<MessageScreenViewModel> OpenAsync(FakeMessageApi api, FakeMessageDialogs? dialogs = null, string locale = "en")
    {
        var screen = new MessageScreenViewModel(api, new JsonLocalizer(), dialogs ?? new FakeMessageDialogs(), "http://localhost/api", locale,
            FakeMessageApi.MessagesHref);
        await screen.LoadAsync();
        return screen;
    }
}
