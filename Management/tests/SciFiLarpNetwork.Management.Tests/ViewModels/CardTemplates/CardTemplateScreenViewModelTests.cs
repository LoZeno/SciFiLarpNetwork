using System.Globalization;
using System.Net;
using System.Text.Json;
using SciFiLarpNetwork.Management.Api;
using SciFiLarpNetwork.Management.Localization;
using SciFiLarpNetwork.Management.Tests.ViewModels.Skills;
using SciFiLarpNetwork.Management.ViewModels.CardTemplates;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.CardTemplates;

public sealed class CardTemplateScreenViewModelTests
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly byte[] PickedFile = "#let data = json(\"cards.json\")"u8.ToArray();

    public static TheoryData<string> Kinds => ["character", "item", "ingredient", "substance", "datapad", "access", "plug"];

    [Fact]
    public async Task ScreenListsEveryCardKindInTheApiOrder()
    {
        var screen = await OpenAsync(new FakeCardTemplateApi(), new FakeCardTemplateDialogs());

        Assert.Equal(
            ["Character cards", "Item cards", "Ingredient cards", "Substance cards", "Datapad cards", "Access cards", "Hacking plug cards"],
            screen.Templates.Select(row => row.Title));
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public async Task DefaultTemplateIsShownAsDefault(string kind)
    {
        var screen = await OpenAsync(new FakeCardTemplateApi(), new FakeCardTemplateDialogs());

        Assert.Equal("Default", Row(screen, kind).State);
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public async Task UploadedTemplateShowsWhoAndWhen(string kind)
    {
        var uploadedAt = new DateTimeOffset(2026, 11, 20, 10, 30, 0, TimeSpan.Zero);
        var api = new FakeCardTemplateApi();
        MarkUploaded(api, kind, uploadedAt);

        var screen = await OpenAsync(api, new FakeCardTemplateDialogs());

        Assert.Equal(
            $"Uploaded by local-admin, {uploadedAt.ToLocalTime().ToString("g", CultureInfo.GetCultureInfo("en"))}",
            Row(screen, kind).State);
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public async Task ItalianScreenShowsTheItalianState(string kind)
    {
        var screen = await OpenAsync(new FakeCardTemplateApi(), new FakeCardTemplateDialogs(), "it");

        Assert.Equal("Predefinito", Row(screen, kind).State);
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public async Task ReaderCanDownload(string kind)
    {
        var screen = await OpenAsync(new FakeCardTemplateApi { CanWrite = false }, new FakeCardTemplateDialogs());

        Assert.True(Row(screen, kind).DownloadCommand.CanExecute(null));
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public async Task ReaderCannotChangeThePreviewOrTheTemplate(string kind)
    {
        var screen = await OpenAsync(new FakeCardTemplateApi { CanWrite = false }, new FakeCardTemplateDialogs());
        var row = Row(screen, kind);

        Assert.Equal(
            new { CanWrite = false, Preview = false, Upload = false, Reset = false },
            new
            {
                screen.CanWrite,
                Preview = row.PreviewFileCommand.CanExecute(null),
                Upload = row.UploadCommand.CanExecute(null),
                Reset = row.ResetCommand.CanExecute(null)
            });
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public async Task ResetIsOffWhileTheDefaultTemplateIsUsed(string kind)
    {
        var screen = await OpenAsync(new FakeCardTemplateApi(), new FakeCardTemplateDialogs());

        Assert.False(Row(screen, kind).ResetCommand.CanExecute(null));
    }

    [Fact]
    public async Task ResetIsOnOnlyForTheRowWithAnUploadedTemplate()
    {
        var api = new FakeCardTemplateApi();
        MarkUploaded(api, "item");

        var screen = await OpenAsync(api, new FakeCardTemplateDialogs());

        Assert.Equal([false, true, false, false, false, false, false], screen.Templates.Select(row => row.ResetCommand.CanExecute(null)));
    }

    [Theory]
    [InlineData("character", "character-cards.typ")]
    [InlineData("item", "item-cards.typ")]
    [InlineData("ingredient", "ingredient-cards.typ")]
    [InlineData("substance", "substance-cards.typ")]
    [InlineData("datapad", "datapad-cards.typ")]
    [InlineData("access", "access-cards.typ")]
    [InlineData("plug", "plug-cards.typ")]
    public async Task DownloadSavesTheKindsCurrentTemplate(string kind, string fileName)
    {
        var api = new FakeCardTemplateApi();
        var dialogs = new FakeCardTemplateDialogs();
        var screen = await OpenAsync(api, dialogs);

        await Row(screen, kind).DownloadCommand.ExecuteAsync();

        Assert.Equal(new { Content = (byte[]?)api.Template(kind).Source, Name = (string?)fileName },
            new { Content = dialogs.LastSavedTemplate, Name = dialogs.LastSavedFileName });
    }

    [Fact]
    public async Task CancelledDownloadSaysNothing()
    {
        var screen = await OpenAsync(new FakeCardTemplateApi(), new FakeCardTemplateDialogs { SaveResult = false });

        await Row(screen, "item").DownloadCommand.ExecuteAsync();

        Assert.Null(screen.StatusMessage);
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public async Task PreviewSendsThePickedFileToTheKindsTemplate(string kind)
    {
        var api = new FakeCardTemplateApi();
        var screen = await OpenAsync(api, new FakeCardTemplateDialogs { PickedTemplate = PickedFile });

        await Row(screen, kind).PreviewFileCommand.ExecuteAsync();

        Assert.Equal((kind, new Submission("preview-card-template", Body(new { content = PickedFile }))), api.Requests[^1]);
    }

    [Theory]
    [InlineData("character", "character-cards-preview.pdf")]
    [InlineData("item", "item-cards-preview.pdf")]
    [InlineData("ingredient", "ingredient-cards-preview.pdf")]
    [InlineData("substance", "substance-cards-preview.pdf")]
    [InlineData("datapad", "datapad-cards-preview.pdf")]
    [InlineData("access", "access-cards-preview.pdf")]
    [InlineData("plug", "plug-cards-preview.pdf")]
    public async Task PreviewOpensThePdf(string kind, string fileName)
    {
        var dialogs = new FakeCardTemplateDialogs { PickedTemplate = PickedFile };
        var screen = await OpenAsync(new FakeCardTemplateApi(), dialogs);

        await Row(screen, kind).PreviewFileCommand.ExecuteAsync();

        Assert.Equal(new { Pdf = (byte[]?)FakeCardTemplateApi.PreviewPdf, Name = (string?)fileName },
            new { Pdf = dialogs.LastPreviewedPdf, Name = dialogs.LastPreviewedFileName });
    }

    [Fact]
    public async Task PreviewWithoutAViewerSaysSo()
    {
        var screen = await OpenAsync(new FakeCardTemplateApi(),
            new FakeCardTemplateDialogs { PickedTemplate = PickedFile, PreviewResult = false });

        await Row(screen, "item").PreviewFileCommand.ExecuteAsync();

        Assert.Equal("No program could open the PDF.", screen.StatusMessage);
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public async Task CancelledPickSendsNothing(string kind)
    {
        var api = new FakeCardTemplateApi();
        var screen = await OpenAsync(api, new FakeCardTemplateDialogs());

        await Row(screen, kind).UploadCommand.ExecuteAsync();

        Assert.Empty(api.Requests);
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public async Task UploadSendsTheKindsVersionAndTheFile(string kind)
    {
        var api = new FakeCardTemplateApi();
        api.Template(kind).Version = 3;
        api.Template(kind).IsDefault = false;
        var screen = await OpenAsync(api, new FakeCardTemplateDialogs { PickedTemplate = PickedFile });

        await Row(screen, kind).UploadCommand.ExecuteAsync();

        Assert.Equal((kind, new Submission("upload-card-template", Body(new { version = 3L, content = PickedFile }))), api.Requests[^1]);
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public async Task UploadShowsTheNewState(string kind)
    {
        var screen = await OpenAsync(new FakeCardTemplateApi(), new FakeCardTemplateDialogs { PickedTemplate = PickedFile });

        await Row(screen, kind).UploadCommand.ExecuteAsync();

        Assert.StartsWith("Uploaded by local-admin", Row(screen, kind).State, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ItemUploadLeavesTheCharacterRowAsDefault()
    {
        var screen = await OpenAsync(new FakeCardTemplateApi(), new FakeCardTemplateDialogs { PickedTemplate = PickedFile });

        await Row(screen, "item").UploadCommand.ExecuteAsync();

        Assert.Equal("Default", Row(screen, "character").State);
    }

    [Fact]
    public async Task UploadSaysItSaved()
    {
        var screen = await OpenAsync(new FakeCardTemplateApi(), new FakeCardTemplateDialogs { PickedTemplate = PickedFile });

        await Row(screen, "item").UploadCommand.ExecuteAsync();

        Assert.Equal("Template saved.", screen.StatusMessage);
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public async Task FileOverTheLimitIsNotSent(string kind)
    {
        var api = new FakeCardTemplateApi();
        var screen = await OpenAsync(api, new FakeCardTemplateDialogs
        {
            PickedTemplate = new byte[CardTemplateScreenViewModel.MaximumTemplateByteCount + 1]
        });

        await Row(screen, kind).UploadCommand.ExecuteAsync();

        Assert.Empty(api.Requests);
    }

    [Fact]
    public async Task FileOverTheLimitSaysSo()
    {
        var screen = await OpenAsync(new FakeCardTemplateApi(), new FakeCardTemplateDialogs
        {
            PickedTemplate = new byte[CardTemplateScreenViewModel.MaximumTemplateByteCount + 1]
        });

        await Row(screen, "item").UploadCommand.ExecuteAsync();

        Assert.Equal("The template must be 256 KB or smaller.", screen.StatusMessage);
    }

    [Theory]
    [InlineData("character", "upload")]
    [InlineData("character", "preview")]
    [InlineData("item", "upload")]
    [InlineData("item", "preview")]
    [InlineData("ingredient", "upload")]
    [InlineData("ingredient", "preview")]
    [InlineData("substance", "upload")]
    [InlineData("substance", "preview")]
    [InlineData("datapad", "upload")]
    [InlineData("datapad", "preview")]
    [InlineData("access", "upload")]
    [InlineData("access", "preview")]
    [InlineData("plug", "upload")]
    [InlineData("plug", "preview")]
    public async Task EmptyFileIsNotSent(string kind, string command)
    {
        var api = new FakeCardTemplateApi();
        var screen = await OpenAsync(api, new FakeCardTemplateDialogs { PickedTemplate = [] });
        var row = Row(screen, kind);

        await (command == "upload" ? row.UploadCommand : row.PreviewFileCommand).ExecuteAsync();

        Assert.Empty(api.Requests);
    }

    [Theory]
    [InlineData("en", "The file is empty.")]
    [InlineData("it", "Il file è vuoto.")]
    public async Task EmptyFileShowsTheEmptyFileMessage(string locale, string message)
    {
        var screen = await OpenAsync(new FakeCardTemplateApi(), new FakeCardTemplateDialogs { PickedTemplate = [] }, locale);

        await Row(screen, "item").UploadCommand.ExecuteAsync();

        Assert.Equal(message, Row(screen, "item").TemplateError);
    }

    [Fact]
    public async Task EmptyFileShowsTheInvalidTemplateError()
    {
        var screen = await OpenAsync(new FakeCardTemplateApi(), new FakeCardTemplateDialogs { PickedTemplate = [] });

        await Row(screen, "item").UploadCommand.ExecuteAsync();

        Assert.StartsWith("Typst could not print the sample cards", screen.StatusMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task FileAtTheLimitIsSent()
    {
        var api = new FakeCardTemplateApi();
        var screen = await OpenAsync(api, new FakeCardTemplateDialogs
        {
            PickedTemplate = new byte[CardTemplateScreenViewModel.MaximumTemplateByteCount]
        });

        await Row(screen, "item").UploadCommand.ExecuteAsync();

        Assert.Single(api.Requests);
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public async Task RejectedUploadShowsTheTypstError(string kind)
    {
        var api = new FakeCardTemplateApi();
        api.Failures["upload-card-template"] = InvalidTemplate("error: package not found");
        var screen = await OpenAsync(api, new FakeCardTemplateDialogs { PickedTemplate = PickedFile });

        await Row(screen, kind).UploadCommand.ExecuteAsync();

        Assert.Equal("error: package not found", Row(screen, kind).TemplateError);
    }

    [Fact]
    public async Task TypstErrorIsShownOnlyUnderTheRejectedRow()
    {
        var api = new FakeCardTemplateApi();
        api.Failures["upload-card-template"] = InvalidTemplate("error: package not found");
        var screen = await OpenAsync(api, new FakeCardTemplateDialogs { PickedTemplate = PickedFile });

        await Row(screen, "item").UploadCommand.ExecuteAsync();

        Assert.Equal([false, true, false, false, false, false, false], screen.Templates.Select(row => row.HasTemplateError));
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public async Task RejectedPreviewShowsTheTypstError(string kind)
    {
        var api = new FakeCardTemplateApi();
        api.Failures["preview-card-template"] = InvalidTemplate("error: file not found");
        var screen = await OpenAsync(api, new FakeCardTemplateDialogs { PickedTemplate = PickedFile });

        await Row(screen, kind).PreviewFileCommand.ExecuteAsync();

        Assert.Equal("error: file not found", Row(screen, kind).TemplateError);
    }

    [Fact]
    public async Task RejectedUploadShowsTheLocalizedMessage()
    {
        var api = new FakeCardTemplateApi();
        api.Failures["upload-card-template"] = InvalidTemplate("error: package not found");
        var screen = await OpenAsync(api, new FakeCardTemplateDialogs { PickedTemplate = PickedFile }, "it");

        await Row(screen, "item").UploadCommand.ExecuteAsync();

        Assert.StartsWith("Typst non è riuscito", screen.StatusMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task NextAttemptClearsTheTypstError()
    {
        var api = new FakeCardTemplateApi();
        api.Failures["upload-card-template"] = InvalidTemplate("error: package not found");
        var screen = await OpenAsync(api, new FakeCardTemplateDialogs { PickedTemplate = PickedFile });
        await Row(screen, "item").UploadCommand.ExecuteAsync();

        await Row(screen, "item").UploadCommand.ExecuteAsync();

        Assert.False(Row(screen, "item").HasTemplateError);
    }

    [Fact]
    public async Task AttemptOnAnotherRowClearsTheTypstError()
    {
        var api = new FakeCardTemplateApi();
        api.Failures["upload-card-template"] = InvalidTemplate("error: package not found");
        var screen = await OpenAsync(api, new FakeCardTemplateDialogs { PickedTemplate = PickedFile });
        await Row(screen, "item").UploadCommand.ExecuteAsync();

        await Row(screen, "character").UploadCommand.ExecuteAsync();

        Assert.False(Row(screen, "item").HasTemplateError);
    }

    [Theory]
    [InlineData("errors.cardTemplateTooLarge", HttpStatusCode.BadRequest, "The template must be 256 KB or smaller.")]
    [InlineData("errors.cardTemplateNotSaved", HttpStatusCode.ServiceUnavailable, "The template change could not be saved. Try again later.")]
    [InlineData("errors.staleVersion", HttpStatusCode.Conflict, "Someone else changed this item. Reload it and try again.")]
    public async Task UploadErrorIsShown(string code, HttpStatusCode status, string message)
    {
        var api = new FakeCardTemplateApi();
        api.Failures["upload-card-template"] = new ManagementApiException(code, status);
        var screen = await OpenAsync(api, new FakeCardTemplateDialogs { PickedTemplate = PickedFile });

        await Row(screen, "item").UploadCommand.ExecuteAsync();

        Assert.Equal(message, screen.StatusMessage);
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public async Task StaleUploadLoadsTheLatestTemplate(string kind)
    {
        var api = new FakeCardTemplateApi();
        api.Failures["upload-card-template"] = new ManagementApiException("errors.staleVersion", HttpStatusCode.Conflict);
        var screen = await OpenAsync(api, new FakeCardTemplateDialogs { PickedTemplate = PickedFile });

        await Row(screen, kind).UploadCommand.ExecuteAsync();

        Assert.Equal(2, api.Template(kind).Loads);
    }

    [Theory]
    [InlineData("character", "en", "Use the default character-card template again? The uploaded template is removed.")]
    [InlineData("character", "it",
        "Usare di nuovo il modello predefinito dei cartellini dei personaggi? Il modello caricato viene rimosso.")]
    [InlineData("item", "en", "Use the default item-card template again? The uploaded template is removed.")]
    [InlineData("item", "it", "Usare di nuovo il modello predefinito dei cartellini degli oggetti? Il modello caricato viene rimosso.")]
    [InlineData("ingredient", "en", "Use the default ingredient-card template again? The uploaded template is removed.")]
    [InlineData("ingredient", "it",
        "Usare di nuovo il modello predefinito dei cartellini degli ingredienti? Il modello caricato viene rimosso.")]
    [InlineData("substance", "en", "Use the default substance-card template again? The uploaded template is removed.")]
    [InlineData("substance", "it",
        "Usare di nuovo il modello predefinito dei cartellini delle sostanze? Il modello caricato viene rimosso.")]
    [InlineData("datapad", "en", "Use the default datapad-card template again? The uploaded template is removed.")]
    [InlineData("datapad", "it",
        "Usare di nuovo il modello predefinito dei cartellini dei datapad? Il modello caricato viene rimosso.")]
    [InlineData("access", "en", "Use the default access-card template again? The uploaded template is removed.")]
    [InlineData("access", "it",
        "Usare di nuovo il modello predefinito delle tessere di accesso? Il modello caricato viene rimosso.")]
    [InlineData("plug", "en", "Use the default hacking plug-card template again? The uploaded template is removed.")]
    [InlineData("plug", "it",
        "Usare di nuovo il modello predefinito dei cartellini delle spine di hacking? Il modello caricato viene rimosso.")]
    public async Task ResetAsksWithTheAgreedWording(string kind, string locale, string message)
    {
        var dialogs = new FakeCardTemplateDialogs();
        var screen = await OpenAsync(Uploaded(kind), dialogs, locale);

        await Row(screen, kind).ResetCommand.ExecuteAsync();

        Assert.Equal(message, dialogs.LastConfirmation?.Message);
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public async Task CancelledResetSendsNothing(string kind)
    {
        var api = Uploaded(kind);
        var screen = await OpenAsync(api, new FakeCardTemplateDialogs { ConfirmResult = false });

        await Row(screen, kind).ResetCommand.ExecuteAsync();

        Assert.Empty(api.Requests);
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public async Task ConfirmedResetSendsTheVersionToTheKindsTemplate(string kind)
    {
        var api = Uploaded(kind);
        var screen = await OpenAsync(api, new FakeCardTemplateDialogs());

        await Row(screen, kind).ResetCommand.ExecuteAsync();

        Assert.Equal((kind, new Submission("reset-card-template", Body(new { version = 1L }))), api.Requests[^1]);
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public async Task ResetShowsTheDefaultAgain(string kind)
    {
        var screen = await OpenAsync(Uploaded(kind), new FakeCardTemplateDialogs());

        await Row(screen, kind).ResetCommand.ExecuteAsync();

        Assert.Equal(
            new { State = "Default", Status = (string?)"The default template is used again." },
            new { State = Row(screen, kind).State, Status = screen.StatusMessage });
    }

    [Fact]
    public async Task ItemResetKeepsTheUploadedCharacterTemplate()
    {
        var api = Uploaded("item");
        MarkUploaded(api, "character");
        var screen = await OpenAsync(api, new FakeCardTemplateDialogs());

        await Row(screen, "item").ResetCommand.ExecuteAsync();

        Assert.StartsWith("Uploaded by local-admin", Row(screen, "character").State, StringComparison.Ordinal);
    }

    private static CardTemplateRowViewModel Row(CardTemplateScreenViewModel screen, string kind) =>
        screen.Templates.Single(row => row.Kind == kind);

    private static FakeCardTemplateApi Uploaded(string kind)
    {
        var api = new FakeCardTemplateApi();
        MarkUploaded(api, kind);
        return api;
    }

    private static void MarkUploaded(FakeCardTemplateApi api, string kind, DateTimeOffset? uploadedAt = null)
    {
        var template = api.Template(kind);
        template.IsDefault = false;
        template.UploadedBy = "local-admin";
        template.UploadedAtUtc = uploadedAt ?? DateTimeOffset.UnixEpoch;
        template.Version = 1;
    }

    private static ManagementApiException InvalidTemplate(string typstError) =>
        new("errors.invalidCardTemplate", HttpStatusCode.BadRequest,
            new Dictionary<string, IReadOnlyList<string>> { ["template"] = [typstError] });

    private static string Body(object value) => JsonSerializer.Serialize(value, JsonOptions);

    private static async Task<CardTemplateScreenViewModel> OpenAsync(FakeCardTemplateApi api, FakeCardTemplateDialogs dialogs,
        string locale = "en")
    {
        var screen = new CardTemplateScreenViewModel(api, new JsonLocalizer(), dialogs, "http://localhost/api", locale,
            FakeCardTemplateApi.TemplatesHref);
        await screen.LoadAsync();
        return screen;
    }
}
