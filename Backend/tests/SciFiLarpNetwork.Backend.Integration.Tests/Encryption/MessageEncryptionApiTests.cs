using System.Net;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Contacts;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;
using static SciFiLarpNetwork.Backend.Tests.Integration.Encryption.EncryptionTestData;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Encryption;

/// <summary><b>Encrypt and send</b> and attachment levels over the device API (WEBFORM-33).</summary>
[Collection("EncryptedItems database")]
public sealed class MessageEncryptionApiTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private static readonly ErrorSnapshot AttachmentLevelsChanged =
        new(HttpStatusCode.Conflict, "errors.attachmentLevelsChanged");

    private static readonly string[] Addresses = ["#vex@public"];

    private readonly EncryptionTestData data = new(factory);

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Theory]
    [InlineData("inbox")]
    [InlineData("sent")]
    public async Task EncryptedMessageShowsItsLevelInItsListAndDetails(string view)
    {
        var (kira, vex) = await SenderAndHelperAsync(level: 2);
        var messageId = await SentAsync(kira, await ApprovedAsync(kira, vex));
        var reader = view == "inbox" ? vex : kira;

        var list = await DocumentAsync(reader, $"{MailboxPath}/{view}");
        var details = await DocumentAsync(reader, $"{MailboxPath}/{view}/{messageId:D}");

        Assert.Equal((2, 2),
            (Assert.Single(list.Entities()).GetProperty("properties").GetProperty("encryptionLevel").GetInt32(),
                details.Property("encryptionLevel").GetInt32()));
    }

    [Fact]
    public async Task ManagementDetailsShowTheLevel()
    {
        var (kira, vex) = await SenderAndHelperAsync(level: 2);
        var messageId = await SentAsync(kira, await ApprovedAsync(kira, vex));
        using var client = CreateClient(factory);
        var administrator = await AdministratorAuthenticationFactory.SignInAsync(client, "local-admin-password-1");

        using var response = await DeviceApi.SendAsync(client, HttpMethod.Get, $"/local/api/v1/messages/{messageId:D}", administrator);

        Assert.Equal(2, (await ReadAsync(response)).Property("encryptionLevel").GetInt32());
    }

    [Fact]
    public async Task SenderWithTheSkillEncryptsAloneOnOneDevice()
    {
        var kira = await data.HelperAsync("Kira", "kira", level: 2);
        var messageId = await SentAsync(kira, await ApprovedAsync(kira, kira));

        Assert.Equal(2, (await DocumentAsync(kira, $"{MailboxPath}/sent/{messageId:D}")).Property("encryptionLevel").GetInt32());
    }

    [Fact]
    public async Task HelperIsToldTheRequestIsForAMessage()
    {
        var (kira, vex) = await SenderAndHelperAsync();
        var request = await RequestedAsync(await data.RequestForMessageAsync(kira));

        var opened = await ReadAsync(await data.OpenAsync(vex, request.Code));

        Assert.Equal("message", opened.Property("itemKind").GetString());
    }

    [Fact]
    public async Task DraftWithAMalformedAddressGetsNoCode()
    {
        var kira = await data.Characters.SignedInAsync();

        using var response = await data.RequestForMessageAsync(kira, ["not an address"]);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.BadRequest, "errors.invalidAddresses"), await ErrorAsync(response));
    }

    [Fact]
    public async Task DraftWithARemovedAttachmentGetsNoCode()
    {
        var kira = await data.Characters.SignedInAsync();

        using var response = await data.RequestForMessageAsync(kira, attachmentFileIds: [Guid.NewGuid()]);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.attachmentNotFound"), await ErrorAsync(response));
    }

    [Fact]
    public async Task SenderWithoutAnInboxGetsNoCode()
    {
        var kira = await data.Characters.SignedInAsync(inbox: null);

        using var response = await data.RequestForMessageAsync(kira);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.noSenderInbox"), await ErrorAsync(response));
    }

    [Fact]
    public async Task RefusedSendLeavesTheApprovalUsable()
    {
        var (kira, vex) = await SenderAndHelperAsync();
        var approved = await ApprovedAsync(kira, vex);
        using var refused = await SendAsync(kira, approved.Id, attachmentFileIds: [Guid.NewGuid()]);

        using var sent = await SendAsync(kira, approved.Id);

        Assert.Equal((HttpStatusCode.Conflict, HttpStatusCode.Created), (refused.StatusCode, sent.StatusCode));
    }

    [Fact]
    public async Task RepeatedSendAnswersTheFirstMessageAndSendsNothingMore()
    {
        var (kira, vex) = await SenderAndHelperAsync();
        var approved = await ApprovedAsync(kira, vex);
        var requestId = Guid.NewGuid();
        var first = await ReadAsync(await SendAsync(kira, approved.Id, requestId));

        var again = await ReadAsync(await SendAsync(kira, approved.Id, requestId));

        Assert.Equal((first.Property("messageId").GetGuid(), 1),
            (again.Property("messageId").GetGuid(), (await DocumentAsync(vex, $"{MailboxPath}/inbox")).Entities().Length));
    }

    [Fact]
    public async Task OfTwoSendsAtTheSameMomentOneUsesTheApproval()
    {
        var (kira, vex) = await SenderAndHelperAsync();
        var approved = await ApprovedAsync(kira, vex);

        var answers = await Task.WhenAll(SendAsync(kira, approved.Id), SendAsync(kira, approved.Id));

        var refused = Assert.Single(answers, answer => answer.StatusCode != HttpStatusCode.Created);
        Assert.Equal((ProofInvalid, 1),
            (await ErrorAsync(refused), (await DocumentAsync(vex, $"{MailboxPath}/inbox")).Entities().Length));
    }

    [Fact]
    public async Task TwoCopiesOfOneSendAtTheSameMomentAnswerTheSameMessage()
    {
        var (kira, vex) = await SenderAndHelperAsync();
        var approved = await ApprovedAsync(kira, vex);
        var requestId = Guid.NewGuid();

        var answers = await Task.WhenAll(SendAsync(kira, approved.Id, requestId), SendAsync(kira, approved.Id, requestId));

        var first = (await ReadAsync(answers[0])).Property("messageId").GetGuid();
        var second = (await ReadAsync(answers[1])).Property("messageId").GetGuid();
        Assert.Equal((first, 1), (second, (await DocumentAsync(vex, $"{MailboxPath}/inbox")).Entities().Length));
    }

    [Theory]
    [InlineData("unapproved")]
    [InlineData("expired")]
    [InlineData("used")]
    [InlineData("cancelled")]
    [InlineData("forAFile")]
    [InlineData("otherDevice")]
    public async Task InvalidRequestSendsNothing(string how)
    {
        var (kira, vex) = await SenderAndHelperAsync();
        var (sender, encryptionRequestId) = await InvalidAsync(how, kira, vex);

        using var response = await SendAsync(sender, encryptionRequestId);

        Assert.Equal(ProofInvalid, await ErrorAsync(response));
    }

    [Fact]
    public async Task LevelGivenByTheClientIsRefused()
    {
        var kira = await data.Characters.SignedInAsync();

        using var response = await data.PostAsync(kira, $"{MailboxPath}/sent", new
        {
            requestId = Guid.NewGuid(),
            addresses = Addresses,
            title = "Supply run",
            body = "Meet at the dock.",
            encryptionLevel = 9
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task PlainSendIsRefusedAfterAnAttachedFileWasEncrypted()
    {
        var (kira, vex) = await SenderAndHelperAsync(level: 2);
        var file = await data.FileAsync(kira);
        await data.EncryptedAsync(kira, vex, file);
        using var refused = await SendAsync(kira, attachmentFileIds: [file.Id]);

        using var confirmed = await SendAsync(kira, attachmentFileIds: [file.Id], shownLevel: 2);

        Assert.Equal((AttachmentLevelsChanged, HttpStatusCode.Created), (await ErrorAsync(refused), confirmed.StatusCode));
    }

    [Fact]
    public async Task FileInAnEncryptedFolderCountsWithTheFoldersLevel()
    {
        var (kira, vex) = await SenderAndHelperAsync(level: 2);
        var folder = await data.FolderAsync(kira);
        var file = await data.FileAsync(kira, parentFolderId: folder.Id);
        await data.EncryptedAsync(kira, vex, folder);

        using var refused = await SendAsync(kira, attachmentFileIds: [file.Id], shownLevel: 1);

        var details = (await ReadAsync(refused)).Property("errors").GetProperty("fileIds");
        Assert.Equal([file.Id.ToString("D")], details.EnumerateArray().Select(id => id.GetString()));
    }

    [Fact]
    public async Task LowerEncryptedSendIsRefusedAfterAnAttachedFileWasEncryptedAndKeepsTheApproval()
    {
        var (kira, vex) = await SenderAndHelperAsync();
        var jon = await data.HelperAsync("Jon", "jon", level: 3);
        var file = await data.FileAsync(kira);
        var approved = await ApprovedAsync(kira, vex);
        await data.EncryptedAsync(kira, jon, file);
        using var refused = await SendAsync(kira, approved.Id, attachmentFileIds: [file.Id]);

        using var confirmed = await SendAsync(kira, approved.Id, attachmentFileIds: [file.Id], shownLevel: 3);

        Assert.Equal((AttachmentLevelsChanged, HttpStatusCode.Created), (await ErrorAsync(refused), confirmed.StatusCode));
    }

    [Fact]
    public async Task AttachmentNotAboveTheMessagesLevelNeedsNoConfirmation()
    {
        var (kira, vex) = await SenderAndHelperAsync(level: 2);
        var file = await data.FileAsync(kira);
        await data.EncryptedAsync(kira, vex, file);

        using var response = await SendAsync(kira, (await ApprovedAsync(kira, vex)).Id, attachmentFileIds: [file.Id]);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    private async Task<(SignedInCharacter Sender, SignedInCharacter Helper)> SenderAndHelperAsync(int level = 1) =>
        (await data.Characters.SignedInAsync(), await data.HelperAsync(level: level));

    private async Task<RequestSnapshot> ApprovedAsync(SignedInCharacter sender, SignedInCharacter helper)
    {
        var request = await RequestedAsync(await data.RequestForMessageAsync(sender));
        using var approval = await data.ApproveAsync(helper, request.Id);
        Assert.Equal(HttpStatusCode.OK, approval.StatusCode);
        return await data.CheckAsync(sender, request.Id);
    }

    private async Task<(SignedInCharacter Sender, Guid EncryptionRequestId)> InvalidAsync(string how, SignedInCharacter sender,
        SignedInCharacter helper)
    {
        switch (how)
        {
            case "unapproved":
                return (sender, (await RequestedAsync(await data.RequestForMessageAsync(sender))).Id);
            case "forAFile":
                return (sender, (await data.ApprovedAsync(sender, helper, await data.FileAsync(sender))).Id);
        }

        var approved = await ApprovedAsync(sender, helper);
        switch (how)
        {
            case "expired":
                factory.Clock.Advance(TimeSpan.FromMinutes(31));
                break;
            case "used":
                await SentAsync(sender, approved);
                break;
            case "cancelled":
                using (await data.CancelAsync(sender, approved.Id))
                {
                    break;
                }

            case "otherDevice":
                return (await data.Characters.SignedInAgainAsync(sender), approved.Id);
        }

        return (sender, approved.Id);
    }

    private Task<HttpResponseMessage> SendAsync(SignedInCharacter sender, Guid? encryptionRequestId = null,
        Guid? requestId = null, Guid[]? attachmentFileIds = null, int? shownLevel = null) =>
        data.PostAsync(sender, $"{MailboxPath}/sent", new
        {
            requestId = requestId ?? Guid.NewGuid(),
            addresses = Addresses,
            title = "Supply run",
            body = "Meet at the dock.",
            encryptionRequestId,
            attachmentFileIds,
            attachmentLevels = shownLevel is { } level
                ? attachmentFileIds?.Select(fileId => new { fileId, level })
                : null
        });

    private async Task<Guid> SentAsync(SignedInCharacter sender, RequestSnapshot approved)
    {
        using var response = await SendAsync(sender, approved.Id);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await ReadAsync(response)).Property("messageId").GetGuid();
    }

    private async Task<SirenDocument> DocumentAsync(SignedInCharacter character, string path)
    {
        using var response = await data.Characters.SendAsync(character, HttpMethod.Get, path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ReadAsync(response);
    }
}
