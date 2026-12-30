using System.Net;
using System.Text.Json;
using Marten;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.Storages.CharacterStorages;
using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Domain.Storages;
using SciFiLarpNetwork.Backend.Infrastructure.Storages.StorageDocuments;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Contacts;
using SciFiLarpNetwork.Backend.Tests.Integration.Datapads;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using SciFiLarpNetwork.Backend.Tests.Integration.Encryption;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;
using static SciFiLarpNetwork.Backend.Tests.Integration.Encryption.EncryptionTestData;

namespace SciFiLarpNetwork.Backend.Tests.Integration.ProtectionLevels;

/// <summary>When <b>Save to Storage</b> warns that the copy is less protected than its source, and refuses it (SPEC-69).</summary>
[Collection("ProtectionLevels database")]
public sealed class LessProtectedCopyApiTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private static readonly string[] Addresses = ["#vex@public"];

    private static readonly ErrorSnapshot CopyLessProtected = new(HttpStatusCode.Conflict, "errors.copyLessProtected");

    private readonly ProtectionLevelTestData _data = new(factory);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Theory]
    [InlineData(3, 0, 5, null, null)]
    [InlineData(3, 0, 3, null, null)]
    [InlineData(3, 0, 2, 3, 2)]
    [InlineData(0, 5, 0, 5, 0)]
    [InlineData(3, 5, 4, 5, 4)]
    [InlineData(0, 0, 0, null, null)]
    public async Task ReceivedMessageWarnsWhenItIsMoreProtectedThanTheStorage(int message, int inbox, int storage,
        int? before, int? after)
    {
        var kira = await _data.Characters.SignedInAsync();
        var vex = await _data.Characters.SignedInAsync("Vex", "vex");
        var messageId = await SentAsync(kira, message);
        await _data.SetAsync(vex, ProtectionLevelTestData.Inbox, inbox);
        await _data.SetAsync(vex, ProtectionLevelTestData.Storage, storage);

        var received = await _data.DocumentAsync(vex, $"{MailboxPath}/inbox/{messageId:D}");

        Assert.Equal((before, after), Levels(received));
    }

    [Fact]
    public async Task SentMessageCountsTheInboxItIsReadIn()
    {
        var kira = await _data.Characters.SignedInAsync();
        await _data.Characters.SignedInAsync("Vex", "vex");
        var messageId = await SentAsync(kira, level: 0);
        await _data.SetAsync(kira, ProtectionLevelTestData.Inbox, 4);

        var sent = await _data.DocumentAsync(kira, $"{MailboxPath}/sent/{messageId:D}");

        Assert.Equal((4, 0), Levels(sent));
    }

    [Fact]
    public async Task StorageStoredBeforeLevelsExistedCountsAsUnprotected()
    {
        var (vex, messageId) = await ReceivedAsync(message: 0, inbox: 5, storage: 2);
        await RewriteStorageAsync(vex, "data - 'ProtectionLevel'");

        var received = await _data.DocumentAsync(vex, $"{MailboxPath}/inbox/{messageId:D}");

        Assert.Equal((5, 0), Levels(received));
    }

    [Fact]
    public async Task MessageIsReadWithoutLoadingTheFilesOfTheStorage()
    {
        var (vex, messageId) = await ReceivedAsync(message: 0, inbox: 5, storage: 2);
        await RewriteStorageAsync(vex, "jsonb_set(data, '{Files}', '\"unreadable\"')");

        var received = await _data.DocumentAsync(vex, $"{MailboxPath}/inbox/{messageId:D}");

        Assert.Equal((5, 2), Levels(received));
    }

    [Fact]
    public async Task HackedFileWarnsWithNoNumberWhileLevelsAreHidden()
    {
        var file = await HackedFileAsync(showLevels: false);

        Assert.Equal("{}", file.Root.GetProperty("properties").GetProperty("lessProtectedCopy").GetRawText());
    }

    [Fact]
    public async Task HackedFileWarnsWithBothNumbersWhileLevelsAreShown()
    {
        var file = await HackedFileAsync(showLevels: true);

        Assert.Equal((5, 0), Levels(file));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task HackedFileNeverTellsItsLevelOutsideTheWarning(bool showLevels)
    {
        var file = await HackedFileAsync(showLevels);

        var numbers = file.Root.GetProperty("properties").EnumerateObject()
            .Where(property => property.Value.ValueKind == JsonValueKind.Number)
            .Select(property => property.Name);
        Assert.Equal(["version"], numbers);
    }

    [Fact]
    public async Task HackedFileDoesNotWarnWhenTheStorageIsAsProtected()
    {
        var file = await HackedFileAsync(showLevels: true, storageLevel: 5);

        Assert.False(file.Root.GetProperty("properties").TryGetProperty("lessProtectedCopy", out _));
    }

    [Fact]
    public async Task CopySavedAnywayHasNoLevelOfItsOwn()
    {
        var hacking = new DatapadHackingTestData(factory);
        var datapad = await hacking.DatapadAsync(5);
        var kira = await hacking.HackerOfAsync(datapad);
        using var saved = await hacking.Reader.SaveAsync(kira, await hacking.Reader.OpeningIdAsync(kira), datapad.FileId,
            acceptsLessProtectedCopy: true);
        Assert.Equal(HttpStatusCode.Created, saved.StatusCode);

        using var storage = await hacking.Characters.SendAsync(kira, HttpMethod.Get, StoragePath);

        Assert.Equal([0], (await ReadAsync(storage)).Entities()
            .Select(entity => entity.GetProperty("properties").GetProperty("encryptionLevel").GetInt32()));
    }

    [Theory]
    [InlineData(3, 0, 2)]
    [InlineData(0, 5, 0)]
    [InlineData(3, 5, 4)]
    public async Task LessProtectedCopyOfAMessageIsRefusedUntilAccepted(int message, int inbox, int storage)
    {
        var (vex, messageId) = await ReceivedAsync(message, inbox, storage);

        using var refused = await SaveMessageAsync(vex, messageId, accepts: false);

        Assert.Equal(CopyLessProtected, await ErrorAsync(refused));
    }

    [Theory]
    [InlineData(3, 0, 3)]
    [InlineData(3, 5, 5)]
    [InlineData(0, 0, 0)]
    public async Task CopyOfAMessageAsProtectedAsItsSourceIsSavedAtOnce(int message, int inbox, int storage)
    {
        var (vex, messageId) = await ReceivedAsync(message, inbox, storage);

        using var saved = await SaveMessageAsync(vex, messageId, accepts: false);

        Assert.Equal(HttpStatusCode.Created, saved.StatusCode);
    }

    [Fact]
    public async Task RefusedCopySavesNothing()
    {
        var (vex, messageId) = await ReceivedAsync(message: 0, inbox: 5, storage: 0);
        using var refused = await SaveMessageAsync(vex, messageId, accepts: false);

        var storage = await _data.DocumentAsync(vex, StoragePath);

        Assert.Empty(storage.Entities());
    }

    [Fact]
    public async Task AcceptedCopyOfAMessageIsSaved()
    {
        var (vex, messageId) = await ReceivedAsync(message: 0, inbox: 5, storage: 0);

        using var saved = await SaveMessageAsync(vex, messageId, accepts: true);

        Assert.Equal(HttpStatusCode.Created, saved.StatusCode);
    }

    [Fact]
    public async Task RepeatedSaveReturnsItsCopyAfterTheInboxWasProtected()
    {
        var (vex, messageId) = await ReceivedAsync(message: 0, inbox: 0, storage: 0);
        var requestId = Guid.NewGuid();
        using var first = await SaveMessageAsync(vex, messageId, accepts: false, requestId);
        await _data.SetAsync(vex, ProtectionLevelTestData.Inbox, 5);

        using var repeated = await SaveMessageAsync(vex, messageId, accepts: false, requestId);

        Assert.Equal((await ReadAsync(first)).Property("itemId").GetGuid(),
            (await ReadAsync(repeated)).Property("itemId").GetGuid());
    }

    [Fact]
    public async Task LessProtectedCopyOfAnAttachmentIsRefused()
    {
        var kira = await _data.Characters.SignedInAsync();
        var vex = await _data.Characters.SignedInAsync("Vex", "vex");
        using var added = await _data.Encryption.PostAsync(kira, $"{StoragePath}/files",
            new { requestId = Guid.NewGuid(), title = "Dock plan", body = "Pier four.", parentFolderId = (Guid?)null });
        var fileId = (await ReadAsync(added)).Property("itemId").GetGuid();
        var messageId = await SentAsync(kira, level: 0, fileId);
        await _data.SetAsync(vex, ProtectionLevelTestData.Inbox, 2);
        var message = await _data.DocumentAsync(vex, $"{MailboxPath}/inbox/{messageId:D}");
        var href = Assert.Single(message.Entities()).GetProperty("actions")[0].GetProperty("href").GetString()!;

        using var refused = await SaveAsync(vex, href, accepts: false);

        Assert.Equal(CopyLessProtected, await ErrorAsync(refused));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LessProtectedCopyOfAHackedFileIsRefusedWithNoLevel(bool showLevels)
    {
        var hacking = new DatapadHackingTestData(factory);
        await hacking.Challenges.SaveSettingsAsync(HackingSettings.Default with { ShowLevelsToHackers = showLevels });
        var datapad = await hacking.DatapadAsync(5);
        var kira = await hacking.HackerOfAsync(datapad);

        using var refused = await hacking.Reader.SaveAsync(kira, await hacking.Reader.OpeningIdAsync(kira), datapad.FileId);

        var properties = (await ReadAsync(refused)).Root.GetProperty("properties");
        Assert.Equal((HttpStatusCode.Conflict, CopyLessProtected.Code, false),
            (refused.StatusCode, properties.GetProperty("code").GetString(),
                properties.EnumerateObject().Any(property => property.Name.StartsWith("level", StringComparison.Ordinal))));
    }

    [Fact]
    public async Task SaveMustSayWhetherALessProtectedCopyIsAccepted()
    {
        var (vex, messageId) = await ReceivedAsync(message: 0, inbox: 0, storage: 0);

        using var response = await _data.Encryption.PostAsync(vex, $"{MailboxPath}/inbox/{messageId:D}/saved-copies",
            new { requestId = Guid.NewGuid() });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private async Task<(SignedInCharacter Vex, Guid MessageId)> ReceivedAsync(int message, int inbox, int storage)
    {
        var kira = await _data.Characters.SignedInAsync();
        var vex = await _data.Characters.SignedInAsync("Vex", "vex");
        var messageId = await SentAsync(kira, message);
        await _data.SetAsync(vex, ProtectionLevelTestData.Inbox, inbox);
        await _data.SetAsync(vex, ProtectionLevelTestData.Storage, storage);
        return (vex, messageId);
    }

    /// <param name="data">The SQL for the new stored JSON, from the current <c>data</c>.</param>
    private async Task RewriteStorageAsync(SignedInCharacter owner, string data)
    {
        var store = factory.Services.GetRequiredService<IDocumentStore>();
        var table = store.Options.FindOrResolveDocumentType(typeof(StorageDocument)).TableName.QualifiedName;
        await using var session = store.LightweightSession();
        session.QueueSqlCommand($"update {table} set data = {data} where id = ?",
            StorageRules.StreamId(owner.Summary.CharacterId, _data.Characters.NetworkId));
        await session.SaveChangesAsync(Token);
    }

    private Task<HttpResponseMessage> SaveMessageAsync(SignedInCharacter reader, Guid messageId, bool accepts,
        Guid? requestId = null) =>
        SaveAsync(reader, $"{MailboxPath}/inbox/{messageId:D}/saved-copies", accepts, requestId);

    private Task<HttpResponseMessage> SaveAsync(SignedInCharacter reader, string href, bool accepts, Guid? requestId = null) =>
        _data.Encryption.PostAsync(reader, href,
            new { requestId = requestId ?? Guid.NewGuid(), acceptsLessProtectedCopy = accepts });

    /// <summary>A file of a datapad of level 5, as the hacker who opened it reads it.</summary>
    private async Task<SirenDocument> HackedFileAsync(bool showLevels, int storageLevel = 0)
    {
        var hacking = new DatapadHackingTestData(factory);
        await hacking.Challenges.SaveSettingsAsync(HackingSettings.Default with { ShowLevelsToHackers = showLevels });
        var datapad = await hacking.DatapadAsync(5);
        var kira = await hacking.HackerOfAsync(datapad);
        if (storageLevel > 0)
        {
            var levels = factory.Services.GetRequiredService<ICharacterStorageLevelService>();
            await levels.SetLevelAsync(kira.Summary.CharacterId, hacking.Characters.NetworkId,
                new StorageLevelChange(1, storageLevel), Token);
        }

        using var response = await hacking.Characters.SendAsync(kira, HttpMethod.Get,
            DatapadReaderTestData.FilePath(await hacking.Reader.OpeningIdAsync(kira), datapad.FileId));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ReadAsync(response);
    }

    private async Task<Guid> SentAsync(SignedInCharacter sender, int level, params Guid[] attachmentFileIds)
    {
        Guid? encryptionRequestId = null;
        if (level > 0)
        {
            await _data.Encryption.TeachAsync(sender, level);
            var request = await RequestedAsync(await _data.Encryption.RequestForMessageAsync(sender));
            using var approval = await _data.Encryption.ApproveAsync(sender, request.Id);
            Assert.Equal(HttpStatusCode.OK, approval.StatusCode);
            encryptionRequestId = request.Id;
        }

        using var response = await _data.Encryption.PostAsync(sender, $"{MailboxPath}/sent", new
        {
            requestId = Guid.NewGuid(),
            addresses = Addresses,
            title = "Supply run",
            body = "Meet at the dock.",
            attachmentFileIds,
            encryptionRequestId
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await ReadAsync(response)).Property("messageId").GetGuid();
    }

    private static (int? Before, int? After) Levels(SirenDocument document) =>
        document.Root.GetProperty("properties").TryGetProperty("lessProtectedCopy", out var warning)
            ? (warning.GetProperty("levelBefore").GetInt32(), warning.GetProperty("levelAfter").GetInt32())
            : (null, null);
}
