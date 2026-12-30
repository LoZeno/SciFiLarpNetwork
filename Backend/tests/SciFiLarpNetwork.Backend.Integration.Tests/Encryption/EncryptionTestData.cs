using System.Net;
using System.Text.Json;
using Marten;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.GameSettings;
using SciFiLarpNetwork.Backend.Application.Skills;
using SciFiLarpNetwork.Backend.Domain.CharacterSkills;
using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Domain.Events.EncryptionEvents;
using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Contacts;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using SciFiLarpNetwork.Backend.Tests.Integration.NetworkSignIn;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Encryption;

/// <summary>Owners, helpers, and the encryption requests between them, over the device API.</summary>
internal sealed class EncryptionTestData(AdministratorAuthenticationFactory factory)
{
    public const string StoragePath = "/local/api/v1/device/storage";
    public const string MailboxPath = "/local/api/v1/device/mailbox";
    public const string ComputerPath = "/local/api/v1/device/computer";
    public const string RequestsPath = "/local/api/v1/device/encryption-requests";

    public static readonly ErrorSnapshot ProofInvalid = new(HttpStatusCode.Conflict, "errors.encryptionProofInvalid");
    public static readonly ErrorSnapshot LevelsChanged = new(HttpStatusCode.Conflict, "errors.encryptionLevelsChanged");
    public static readonly ErrorSnapshot Expired = new(HttpStatusCode.Gone, "errors.encryptionRequestExpired");
    public static readonly ErrorSnapshot UnknownCode = new(HttpStatusCode.NotFound, "errors.encryptionRequestNotFound");
    public static readonly ErrorSnapshot LevelNotAllowed = new(HttpStatusCode.Forbidden, "errors.encryptionLevelNotAllowed");
    public static readonly ErrorSnapshot TooEarly = new(HttpStatusCode.Conflict, "errors.encryptionTooEarly");
    public static readonly ErrorSnapshot ContentGrew = new(HttpStatusCode.Conflict, "errors.encryptionContentGrew");

    private readonly GameFlagTestData gameFlags = new(factory);
    private readonly Dictionary<Guid, int> levels = [];

    public ContactsTestData Characters { get; } = new(factory);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>A signed-in character with Access Cybersecurity, whose encryption level is <paramref name="level"/>.</summary>
    public async Task<SignedInCharacter> HelperAsync(string name = "Vex", string inbox = "vex", int level = 1)
    {
        var helper = await Characters.SignedInAsync(name, inbox);
        await TeachAsync(helper, level);
        return helper;
    }

    /// <summary>Gives the character Access Cybersecurity and the skills for the level, in place of its earlier ones.</summary>
    public async Task TeachAsync(SignedInCharacter character, int level)
    {
        var name = $"{character.Summary.Name} {level}";
        var talent = (await factory.Services.GetRequiredService<ITalentService>()
            .CreateTalentAsync(new TalentDefinition(name, null, [], [], []), Token)).Value!;
        var purchases = new List<SkillPurchase>();
        for (var index = 0; index < level; index++)
        {
            var skill = (await factory.Services.GetRequiredService<ISkillService>().CreateSkillAsync(
                new SkillDefinition($"{name} {index}", null, 0, false, false, [talent.TalentId],
                    [index == 0 ? GameFlag.AccessCybersecurity : GameFlag.ImprovesCybersecurity], [], [], []), Token)).Value!;
            purchases.Add(new SkillPurchase(skill.SkillId, talent.TalentId, 1, null));
        }

        await gameFlags.SaveSkillsAsync(character.Summary.CharacterId,
            new CharacterSkillsDefinition([talent.TalentId], purchases));
        levels[character.Summary.CharacterId] = level;
    }

    /// <summary>Saves the numbers the encryption minigame goes by, as an administrator does.</summary>
    public Task SaveMinigameAsync(int maxKeystrokesPerSecond, int encryptionSecondsPerLevel) =>
        SaveSettingsAsync(HackingSettings.Default with
        {
            MaxKeystrokesPerSecond = maxKeystrokesPerSecond,
            EncryptionSecondsPerLevel = encryptionSecondsPerLevel
        });

    public async Task SaveSettingsAsync(HackingSettings values)
    {
        var settings = factory.Services.GetRequiredService<IGameSettingsService<HackingSettings>>();
        var saved = await settings.SaveAsync((await settings.GetAsync(Token)).Version, values, Token);
        Assert.Equal(GameSettingsOutcome.Succeeded, saved.Outcome);
    }

    public Task<HttpResponseMessage> PostAsync(SignedInCharacter character, string path, object? payload = null) =>
        Characters.SendAsync(character, HttpMethod.Post, path, payload);

    public async Task<ItemSnapshot> FolderAsync(SignedInCharacter owner, string name = "Notes", Guid? parentFolderId = null) =>
        await ItemAsync(await PostAsync(owner, $"{StoragePath}/folders",
            new { requestId = Guid.NewGuid(), name, parentFolderId }), "folders");

    public async Task<ItemSnapshot> FileAsync(SignedInCharacter owner, string title = "Memo", Guid? parentFolderId = null) =>
        await ItemAsync(await PostAsync(owner, $"{StoragePath}/files",
            new { requestId = Guid.NewGuid(), title, body = "Run.", parentFolderId }), "files");

    /// <summary>Asks to encrypt a folder or file.</summary>
    public async Task<RequestSnapshot> RequestAsync(SignedInCharacter owner, ItemSnapshot item) =>
        await RequestedAsync(await PostAsync(owner, $"{item.Path}/encryption-requests"));

    public Task<HttpResponseMessage> RequestForMessageAsync(SignedInCharacter sender, string[]? addresses = null,
        Guid[]? attachmentFileIds = null) =>
        PostAsync(sender, $"{MailboxPath}/encryption-requests",
            new { addresses = addresses ?? ["#vex@public"], title = "Supply run", body = "Meet at the dock.", attachmentFileIds });

    public static async Task<RequestSnapshot> RequestedAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return Snapshot(await ReadAsync(response));
    }

    public async Task<RequestSnapshot> CheckAsync(SignedInCharacter owner, Guid encryptionRequestId)
    {
        using var response = await Characters.SendAsync(owner, HttpMethod.Get, $"{RequestsPath}/{encryptionRequestId:D}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return Snapshot(await ReadAsync(response));
    }

    public Task<HttpResponseMessage> CancelAsync(SignedInCharacter owner, Guid encryptionRequestId) =>
        Characters.SendAsync(owner, HttpMethod.Delete, $"{RequestsPath}/{encryptionRequestId:D}");

    public Task<HttpResponseMessage> OpenAsync(SignedInCharacter helper, string code) =>
        PostAsync(helper, $"{ComputerPath}/encryption-requests", new { code });

    /// <summary>The levels a helper is offered, with the shortest time of each.</summary>
    public async Task<IReadOnlyDictionary<int, long>> ChoicesAsync(SignedInCharacter helper, string code)
    {
        using var response = await OpenAsync(helper, code);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return Choices(await ReadAsync(response));
    }

    /// <summary>The helper opens the request and plays the game for as long as it takes at least, if they can open it.</summary>
    public async Task PlayAsync(SignedInCharacter helper, Guid encryptionRequestId, int? level = null)
    {
        if (await EventsAsync<EncryptionRequested>(encryptionRequestId) is not [{ Code: var code }])
        {
            return;
        }

        using var response = await OpenAsync(helper, code);
        if (response.StatusCode == HttpStatusCode.OK)
        {
            factory.Clock.Advance(TimeSpan.FromSeconds(
                Choices(await ReadAsync(response)).GetValueOrDefault(level ?? levels[helper.Summary.CharacterId])));
        }
    }

    /// <summary>The helper plays the game and approves.</summary>
    /// <param name="level">The level to give; the helper's own when left out.</param>
    public async Task<HttpResponseMessage> ApproveAsync(SignedInCharacter helper, Guid encryptionRequestId,
        Guid? requestId = null, int? level = null)
    {
        await PlayAsync(helper, encryptionRequestId, level);
        return await ApproveNowAsync(helper, encryptionRequestId, requestId, level);
    }

    /// <summary>The helper approves without playing first.</summary>
    public Task<HttpResponseMessage> ApproveNowAsync(SignedInCharacter helper, Guid encryptionRequestId,
        Guid? requestId = null, int? level = null) =>
        PostAsync(helper, $"{ComputerPath}/encryption-requests/{encryptionRequestId:D}/approval",
            new
            {
                requestId = requestId ?? Guid.NewGuid(),
                level = level ?? levels[helper.Summary.CharacterId]
            });

    /// <summary>A request for the item, approved by the helper.</summary>
    public async Task<RequestSnapshot> ApprovedAsync(SignedInCharacter owner, SignedInCharacter helper, ItemSnapshot item) =>
        await ApprovedAsync(owner, helper, await RequestAsync(owner, item));

    public async Task<RequestSnapshot> ApprovedAsync(SignedInCharacter owner, SignedInCharacter helper,
        RequestSnapshot request, int? level = null)
    {
        using var approval = await ApproveAsync(helper, request.Id, level: level);
        Assert.Equal(HttpStatusCode.OK, approval.StatusCode);
        return await CheckAsync(owner, request.Id);
    }

    /// <summary>The owner confirms the comparison the request showed.</summary>
    public Task<HttpResponseMessage> ConfirmAsync(SignedInCharacter owner, ItemSnapshot item, RequestSnapshot request,
        Guid? requestId = null) =>
        PostAsync(owner, $"{item.Path}/encryption", new
        {
            requestId = requestId ?? Guid.NewGuid(),
            encryptionRequestId = request.Id,
            version = request.Comparison?.Version ?? item.Version,
            levelBefore = request.Comparison?.Before ?? 0,
            levelAfter = request.Comparison?.After ?? 1
        });

    /// <summary>Encrypts the item with the helper's level; returns it with its new version.</summary>
    public async Task<ItemSnapshot> EncryptedAsync(SignedInCharacter owner, SignedInCharacter helper, ItemSnapshot item)
    {
        using var response = await ConfirmAsync(owner, item, await ApprovedAsync(owner, helper, item));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return item with { Version = (await ReadAsync(response)).Property("version").GetInt64() };
    }

    public Task<HttpResponseMessage> MoveAsync(SignedInCharacter owner, ItemSnapshot item, Guid? parentFolderId,
        int levelBefore, int levelAfter, Guid? encryptionRequestId = null) =>
        PostAsync(owner, $"{item.Path}/move", new
        {
            requestId = Guid.NewGuid(),
            version = item.Version,
            parentFolderId,
            levelBefore,
            levelAfter,
            encryptionRequestId
        });

    /// <summary>Asks to encrypt a folder or file so that it can move into an encrypted folder.</summary>
    public Task<HttpResponseMessage> RequestMoveAsync(SignedInCharacter owner, ItemSnapshot item, Guid parentFolderId) =>
        PostAsync(owner, $"{item.Path}/move/encryption-requests", new { parentFolderId });

    /// <summary>The folder or file as the owner's Storage lists it.</summary>
    public async Task<JsonElement> ListedAsync(SignedInCharacter owner, ItemSnapshot item)
    {
        using var response = await Characters.SendAsync(owner, HttpMethod.Get, StoragePath);
        return (await ReadAsync(response)).Entities()
            .Select(entity => entity.GetProperty("properties"))
            .Single(listed => (listed.TryGetProperty("fileId", out var id) ? id : listed.GetProperty("folderId")).GetGuid() == item.Id);
    }

    public async Task<int> LevelAsync(SignedInCharacter owner, ItemSnapshot item) =>
        (await ListedAsync(owner, item)).GetProperty("encryptionLevel").GetInt32();

    public async Task<IReadOnlyList<T>> EventsAsync<T>(Guid streamId)
        where T : class
    {
        await using var session = factory.Services.GetRequiredService<IDocumentStore>().QuerySession();
        return [.. (await session.Events.FetchStreamAsync(streamId, token: Token)).Select(e => e.Data).OfType<T>()];
    }

    private static async Task<ItemSnapshot> ItemAsync(HttpResponseMessage response, string kind)
    {
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var saved = await ReadAsync(response);
        var id = saved.Property("itemId").GetGuid();
        return new ItemSnapshot(id, saved.Property("version").GetInt64(), $"{StoragePath}/{kind}/{id:D}");
    }

    private static Dictionary<int, long> Choices(SirenDocument opened) =>
        opened.Property("choices").EnumerateArray()
            .ToDictionary(choice => choice.GetProperty("level").GetInt32(), choice => choice.GetProperty("seconds").GetInt64());

    private static RequestSnapshot Snapshot(SirenDocument document)
    {
        var properties = document.Root.GetProperty("properties");
        return new RequestSnapshot(
            document.Property("encryptionRequestId").GetGuid(),
            document.Property("code").GetString()!,
            document.Property("state").GetString()!,
            document.Property("secondsLeft").GetInt32(),
            Number(properties, "level"),
            properties.TryGetProperty("comparison", out var comparison)
                ? new ComparisonSnapshot(comparison.GetProperty("itemVersion").GetInt64(),
                    comparison.GetProperty("levelBefore").GetInt32(), comparison.GetProperty("levelAfter").GetInt32())
                : null);
    }

    private static int? Number(JsonElement properties, string name) =>
        properties.TryGetProperty(name, out var value) ? value.GetInt32() : null;
}

/// <summary>A folder or file as a save left it.</summary>
internal sealed record ItemSnapshot(Guid Id, long Version, string Path);

internal sealed record ComparisonSnapshot(long Version, int Before, int After);

/// <summary>An encryption request as its owner's device reads it.</summary>
internal sealed record RequestSnapshot(
    Guid Id,
    string Code,
    string State,
    int SecondsLeft,
    int? Level,
    ComparisonSnapshot? Comparison);
