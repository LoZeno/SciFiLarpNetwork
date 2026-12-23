using System.Text.Json;
using SciFiLarpNetwork.Backend.Application.Messages;
using SciFiLarpNetwork.Backend.Application.Storages;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Messages;
using SciFiLarpNetwork.Backend.Tests.Integration.News;
using SciFiLarpNetwork.Backend.Tests.Integration.Storages;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Mailbox;

/// <summary>A player's message, attachments included, as the Management application reads it (MANAGER-04, row 71).</summary>
[Collection("Mailbox database")]
public sealed class ManagementMessageAttachmentTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private const string MessagesPath = "/local/api/v1/messages";

    private readonly StorageTestData storage = new(factory);

    private static CancellationToken Token => StorageTestData.Token;

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task DetailsListTheAttachmentsWithTheirMedia()
    {
        var kira = await storage.OwnerAsync();
        var picture = await storage.UploadPictureAsync();
        var file = StorageTestData.Saved(await storage.Copies.CopyAsync(kira, Guid.NewGuid(),
            StorageTestData.Copy("Dock map", $"Pier four.\n\n{NewsTestData.Embed(picture)}"), Token));
        var messageId = await SendAsync(kira, file.ItemId);

        var details = await DetailsAsync(messageId);

        var attachment = Assert.Single(details.GetProperty("attachments").EnumerateArray());
        Assert.Equal(
            ("Dock map", $"Pier four.\n\n{NewsTestData.Embed(picture)}", picture.MediaId),
            (attachment.GetProperty("title").GetString(), attachment.GetProperty("body").GetString(),
                Assert.Single(details.GetProperty("media").EnumerateArray()).GetProperty("mediaId").GetGuid()));
    }

    [Fact]
    public async Task PlayerMessageSaysAPlayerSentItAndNamesNoAdministrator()
    {
        var kira = await storage.OwnerAsync();
        var messageId = await SendAsync(kira);

        var details = await DetailsAsync(messageId);

        Assert.Equal((true, false), (details.GetProperty("sentByPlayer").GetBoolean(), details.TryGetProperty("sentBy", out _)));
    }

    [Fact]
    public async Task AdministratorMessageNamesItsAdministratorAndHasNoAttachments()
    {
        var kira = await storage.Roster.CreateCharacterAsync();
        var sent = await storage.Roster.SendAsync(MessageTestData.Draft(kira, kira));

        var details = await DetailsAsync(sent.MessageId);

        Assert.Equal((false, 0), (details.GetProperty("sentByPlayer").GetBoolean(), details.GetProperty("attachments").GetArrayLength()));
    }

    private async Task<Guid> SendAsync(StorageOwner sender, params Guid[] fileIds) =>
        (await storage.Roster.PlayerMessages.SendMessageAsync(new MessageOwner(sender.CharacterId, sender.NetworkId),
            Guid.NewGuid(), new PlayerMessageDraft(["#kira@core"], "Supply run", "See the plans.", AttachmentFileIds: fileIds),
            Token)).Value!.MessageId;

    private async Task<JsonElement> DetailsAsync(Guid messageId)
    {
        using var client = factory.CreateClient();
        await factory.BootstrapAdministratorAsync();
        var token = await AdministratorAuthenticationFactory.SignInAsync(client, "local-admin-password-1");
        using var response = await AdministratorAuthenticationFactory.SendAuthorizedAsync(client, HttpMethod.Get,
            $"{MessagesPath}/{messageId:D}", token);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync(Token)).RootElement.GetProperty("properties").Clone();
    }
}
