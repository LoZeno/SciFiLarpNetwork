using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.Media;
using SciFiLarpNetwork.Backend.Application.Messages;
using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Application.Storages;
using SciFiLarpNetwork.Backend.Domain.Media;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Contacts;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using SciFiLarpNetwork.Backend.Tests.Integration.News;
using SciFiLarpNetwork.Backend.Tests.Integration.Storages;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;
using static SciFiLarpNetwork.Backend.Tests.Integration.Mailbox.MailboxTestData;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Mailbox;

/// <summary>Attachments and <b>Save to Storage</b> through the device API (WEBFORM-33).</summary>
[Collection("Mailbox database")]
public sealed class MailboxAttachmentApiTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private const string StoragePath = "/local/api/v1/device/storage";

    private readonly MailboxTestData data = new(factory);

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task ReceivedMessageListsItsAttachmentsWithASaveAction()
    {
        var (_, vex, message) = await SentWithAttachmentAsync();

        var attachment = Assert.Single((await data.DocumentAsync(vex, $"{MailboxPath}/inbox/{message:D}")).Entities());

        Assert.Equal(("Dock plan", true, "save-to-storage"),
            (attachment.GetProperty("properties").GetProperty("title").GetString(), ShowsBody(attachment, "Pier four."),
                attachment.GetProperty("actions")[0].GetProperty("name").GetString()));
    }

    [Fact]
    public async Task SentMessageListsItsAttachments()
    {
        var (kira, _, message) = await SentWithAttachmentAsync();

        var attachment = Assert.Single((await data.DocumentAsync(kira, $"{MailboxPath}/sent/{message:D}")).Entities());

        Assert.Equal("Dock plan", attachment.GetProperty("properties").GetProperty("title").GetString());
    }

    [Fact]
    public async Task SavedAttachmentIsCreatedInTheStorage()
    {
        var (_, vex, message) = await SentWithAttachmentAsync();
        var save = await SaveHrefAsync(vex, message);

        using var response = await data.Characters.SendAsync(vex, HttpMethod.Post, save,
            new { requestId = Guid.NewGuid(), acceptsLessProtectedCopy = false });
        var itemId = (await ReadAsync(response)).Property("itemId").GetGuid();

        var file = await data.DocumentAsync(vex, $"{StoragePath}/files/{itemId:D}");
        Assert.Equal((HttpStatusCode.Created, $"{StoragePath}/files/{itemId:D}", "Dock plan"),
            (response.StatusCode, response.Headers.Location?.OriginalString, file.Property("title").GetString()));
    }

    [Fact]
    public async Task RepeatedSaveReturnsTheFirstCopy()
    {
        var (_, vex, message) = await SentWithAttachmentAsync();
        var requestId = Guid.NewGuid();
        var path = $"{MailboxPath}/inbox/{message:D}/saved-copies";

        using var first = await data.Characters.SendAsync(vex, HttpMethod.Post, path, new { requestId, acceptsLessProtectedCopy = false });
        using var repeated = await data.Characters.SendAsync(vex, HttpMethod.Post, path, new { requestId, acceptsLessProtectedCopy = false });

        Assert.Equal((await ReadAsync(first)).Property("itemId").GetGuid(), (await ReadAsync(repeated)).Property("itemId").GetGuid());
    }

    [Fact]
    public async Task SaveWhoseAnswerWasLostIsSettledByTheStorage()
    {
        var (_, vex, message) = await SentWithAttachmentAsync();
        var requestId = Guid.NewGuid();
        using var saved = await data.Characters.SendAsync(vex, HttpMethod.Post,
            $"{MailboxPath}/inbox/{message:D}/saved-copies",
            new { requestId, acceptsLessProtectedCopy = false });

        using var closed = await data.Characters.SendAsync(vex, HttpMethod.Post, $"{StoragePath}/closed-requests",
            new { requestId, action = "copy" });

        Assert.Equal((HttpStatusCode.OK, true),
            (closed.StatusCode, (await ReadAsync(closed)).Property("succeeded").GetBoolean()));
    }

    [Fact]
    public async Task SavingAHiddenMessageIsNotFound()
    {
        var (_, vex, message) = await SentWithAttachmentAsync();
        using var hidden = await data.HideAsync(vex, "inbox", message);

        using var response = await data.Characters.SendAsync(vex, HttpMethod.Post,
            $"{MailboxPath}/inbox/{message:D}/saved-copies",
            new { requestId = Guid.NewGuid(), acceptsLessProtectedCopy = false });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task SavedAdministratorMessageKeepsItsPicture()
    {
        var kira = await data.Characters.SignedInAsync();
        var vex = await data.Characters.SignedInAsync("Vex", "vex");
        var picture = await PictureAsync();
        var sent = await factory.Services.GetRequiredService<IMessageService>().SendMessageAsync(
            new MessageDraft(Guid.NewGuid(), await InboxIdAsync(kira), [await InboxIdAsync(vex)], "Dock map",
                $"Pier four.\n\n{NewsTestData.Embed(picture)}"), Token);

        var file = await SavedFileAsync(vex, $"{MailboxPath}/inbox/{sent.Value!.MessageId:D}/saved-copies");

        await AssertShowsPictureAsync(vex, file, picture);
    }

    [Fact]
    public async Task SavedAttachmentKeepsItsPicture()
    {
        var kira = await data.Characters.SignedInAsync();
        var vex = await data.Characters.SignedInAsync("Vex", "vex");
        var picture = await PictureAsync();
        var copy = await factory.Services.GetRequiredService<IStorageCopyService>().CopyAsync(await OwnerOfAsync(kira),
            Guid.NewGuid(), StorageTestData.Copy("Dock map", $"Pier four.\n\n{NewsTestData.Embed(picture)}"), Token);
        using var sent = await data.SendToAsync(kira, new { addresses = VexAddress, attachmentFileIds = new[] { copy.Value!.ItemId } });
        var message = (await ReadAsync(sent)).Property("messageId").GetGuid();

        var file = await SavedFileAsync(vex, await SaveHrefAsync(vex, message));

        await AssertShowsPictureAsync(vex, file, picture);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SaveIsRefusedOnceTheInboxIsClosed(bool attachment)
    {
        var (_, vex, message) = await SentWithAttachmentAsync();
        var path = attachment ? await SaveHrefAsync(vex, message) : $"{MailboxPath}/inbox/{message:D}/saved-copies";
        await data.Characters.ChangeInboxAsync(vex, "vex", isOpen: false);

        using var response = await data.Characters.SendAsync(vex, HttpMethod.Post, path,
            new { requestId = Guid.NewGuid(), acceptsLessProtectedCopy = false });

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.noSenderInbox"), await ErrorAsync(response));
    }

    [Fact]
    public async Task SendWithARemovedAttachmentNamesTheFile()
    {
        var kira = await data.Characters.SignedInAsync();
        var (fileId, version) = await FileAsync(kira);
        using var removed = await data.Characters.SendAsync(kira, HttpMethod.Delete, $"{StoragePath}/files/{fileId:D}",
            new { requestId = Guid.NewGuid(), version });

        using var response = await data.SendToAsync(kira, new { addresses = KiraAddress, attachmentFileIds = new[] { fileId } });

        var error = await ReadAsync(response);
        Assert.Equal((HttpStatusCode.Conflict, "errors.attachmentNotFound", fileId.ToString("D")),
            (response.StatusCode, error.Property("code").GetString(),
                Assert.Single(error.Property("errors").GetProperty("fileIds").EnumerateArray()).GetString()));
    }

    private static readonly string[] KiraAddress = ["#kira@public"];

    private static readonly string[] VexAddress = ["#vex@public"];

    private async Task<(SignedInCharacter Kira, SignedInCharacter Vex, Guid MessageId)> SentWithAttachmentAsync()
    {
        var kira = await data.Characters.SignedInAsync();
        var vex = await data.Characters.SignedInAsync("Vex", "vex");
        var (fileId, _) = await FileAsync(kira);
        using var sent = await data.SendToAsync(kira, new { addresses = VexAddress, attachmentFileIds = new[] { fileId } });
        Assert.Equal(HttpStatusCode.Created, sent.StatusCode);
        return (kira, vex, (await ReadAsync(sent)).Property("messageId").GetGuid());
    }

    private async Task<(Guid FileId, long Version)> FileAsync(SignedInCharacter character)
    {
        using var response = await data.Characters.SendAsync(character, HttpMethod.Post, $"{StoragePath}/files",
            new { requestId = Guid.NewGuid(), parentFolderId = (Guid?)null, title = "Dock plan", body = "Pier four." });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var saved = await ReadAsync(response);
        return (saved.Property("itemId").GetGuid(), saved.Property("version").GetInt64());
    }

    private async Task<string> SaveHrefAsync(SignedInCharacter character, Guid messageId) =>
        Assert.Single((await data.DocumentAsync(character, $"{MailboxPath}/inbox/{messageId:D}")).Entities())
            .GetProperty("actions")[0].GetProperty("href").GetString()!;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private async Task<MediaSummary> PictureAsync()
    {
        using var stream = new MemoryStream(NewsTestData.Picture());
        return (await factory.Services.GetRequiredService<IMediaLibraryService>()
            .UploadMediaAsync("Dock map", MediaOrigin.Messages, stream, Token)).Value!;
    }

    private async Task<CharacterSummary> CurrentAsync(SignedInCharacter character) =>
        (await factory.Services.GetRequiredService<ICharacterService>().GetCharacterAsync(character.Summary.CharacterId, Token))!;

    private async Task<Guid> InboxIdAsync(SignedInCharacter character) => (await CurrentAsync(character)).Inboxes.Single().InboxId;

    private async Task<StorageOwner> OwnerOfAsync(SignedInCharacter character) =>
        new(character.Summary.CharacterId, (await CurrentAsync(character)).Inboxes.Single().NetworkId);

    /// <summary>Saves the message or attachment through its save address and reads the file the Storage made.</summary>
    private async Task<SirenDocument> SavedFileAsync(SignedInCharacter character, string savePath)
    {
        using var saved = await data.Characters.SendAsync(character, HttpMethod.Post, savePath,
            new { requestId = Guid.NewGuid(), acceptsLessProtectedCopy = false });
        Assert.Equal(HttpStatusCode.Created, saved.StatusCode);
        return await data.DocumentAsync(character, $"{StoragePath}/files/{(await ReadAsync(saved)).Property("itemId").GetGuid():D}");
    }

    private async Task AssertShowsPictureAsync(SignedInCharacter character, SirenDocument file, MediaSummary picture)
    {
        var media = file.Property("bodyBlocks").EnumerateArray().Single(block => block.GetProperty("type").GetString() == "media");
        using var content = await data.GetAsync(character, $"/local/api/v1/device/media/{picture.MediaId:D}/content");
        Assert.Equal(($"Pier four.\n\n{NewsTestData.Embed(picture)}", picture.MediaId, "picture", HttpStatusCode.OK),
            (file.Property("body").GetString(), media.GetProperty("mediaId").GetGuid(), media.GetProperty("mediaKind").GetString(),
                content.StatusCode));
    }

    private static bool ShowsBody(JsonElement attachment, string text) =>
        attachment.GetProperty("properties").GetProperty("bodyBlocks").GetRawText().Contains(text, StringComparison.Ordinal);
}
