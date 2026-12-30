using System.Net;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Contacts;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Datapads;

/// <summary>Characters who encrypt datapads on the Computer screen (SPEC-67).</summary>
internal sealed class DatapadEncryptionTestData(AdministratorAuthenticationFactory factory)
{
    public const string EncryptionPath = $"{DatapadHackingTestData.ComputerPath}/datapads-to-encrypt";

    public DatapadHackingTestData Hacking { get; } = new(factory);

    /// <summary>A signed-in character with Access Cybersecurity and this encryption level.</summary>
    public Task<SignedInCharacter> HelperAsync(string name = "Vex", int level = 5, bool canHack = false) =>
        Hacking.Challenges.SkilledAsync(name,
        [
            GameFlag.AccessCybersecurity,
            .. Enumerable.Repeat(GameFlag.ImprovesCybersecurity, level - 1),
            .. canHack ? [GameFlag.AccessHacking] : Array.Empty<GameFlag>()
        ]);

    public Task<HackableDatapad> DatapadAsync(int difficulty = 0, int folderLevel = 0, int fileLevel = 0) =>
        Hacking.DatapadAsync(difficulty, folderLevel, fileLevel, isReadWrite: true);

    public Task AddFilesAsync(HackableDatapad datapad, int count) => Hacking.AddFilesAsync(datapad, count);

    public Task<HttpResponseMessage> OpenAsync(SignedInCharacter character) =>
        Hacking.Characters.SendAsync(character, HttpMethod.Post, EncryptionPath,
            new { accessCode = DatapadReaderTestData.Code });

    public async Task<SirenDocument> OpenedAsync(SignedInCharacter character)
    {
        using var response = await OpenAsync(character);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await ReadAsync(response);
    }

    public async Task<string> ItemPathAsync(SignedInCharacter character, Guid itemId) =>
        $"{EncryptionPath}/{await Hacking.Reader.OpeningIdAsync(character):D}/items/{itemId:D}";

    public async Task<HttpResponseMessage> GetLevelsAsync(SignedInCharacter character, Guid itemId) =>
        await Hacking.Characters.SendAsync(character, HttpMethod.Get, $"{await ItemPathAsync(character, itemId)}/levels");

    /// <summary>The levels offered now, with the version an encryption must be based on. Their game starts.</summary>
    public async Task<OfferedLevels> LevelsAsync(SignedInCharacter character, Guid itemId)
    {
        var offered = await ShownLevelsAsync(character, itemId);
        if (offered.Version is { } version)
        {
            using var started = await StartAsync(character, offered.Path, version);
            Assert.Equal(HttpStatusCode.OK, started.StatusCode);
        }

        return offered;
    }

    /// <summary>The same without starting the game.</summary>
    public async Task<OfferedLevels> ShownLevelsAsync(SignedInCharacter character, Guid itemId)
    {
        var path = await ItemPathAsync(character, itemId);
        using var response = await Hacking.Characters.SendAsync(character, HttpMethod.Get, $"{path}/levels");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var document = await ReadAsync(response);
        var version = document.Root.TryGetProperty("actions", out var actions) && actions.GetArrayLength() > 0
            ? actions[0].GetProperty("fields").EnumerateArray()
                .Single(field => field.GetProperty("name").GetString() == "version").GetProperty("value").GetInt64()
            : (long?)null;
        return new OfferedLevels(path, version, Choices(document));
    }

    /// <param name="playedSeconds">How much of the game started before the player has played.</param>
    public Task<HttpResponseMessage> StartAsync(SignedInCharacter character, string itemPath, long version,
        int playedSeconds = 0) =>
        Hacking.Characters.SendAsync(character, HttpMethod.Post, $"{itemPath}/encryption-start",
            new { version, playedSeconds });

    public static IReadOnlyDictionary<int, long> Choices(SirenDocument levels) =>
        levels.Property("choices").EnumerateArray()
            .ToDictionary(choice => choice.GetProperty("level").GetInt32(), choice => choice.GetProperty("seconds").GetInt64());

    /// <summary>Plays the game for as long as it takes at least, and saves.</summary>
    public Task<HttpResponseMessage> SaveAsync(SignedInCharacter character, OfferedLevels offered, int level,
        Guid? requestId = null)
    {
        factory.Clock.Advance(TimeSpan.FromSeconds(offered.Times.GetValueOrDefault(level)));
        return SaveNowAsync(character, offered, level, requestId);
    }

    public Task<HttpResponseMessage> SaveNowAsync(SignedInCharacter character, OfferedLevels offered, int level,
        Guid? requestId = null) =>
        Hacking.Characters.SendAsync(character, HttpMethod.Post, $"{offered.Path}/encryption",
            new { requestId = requestId ?? Guid.NewGuid(), level, version = offered.Version ?? 1 });

    public async Task EncryptedAsync(SignedInCharacter character, Guid itemId, int level)
    {
        using var response = await SaveAsync(character, await LevelsAsync(character, itemId), level);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}

/// <param name="Version"><see langword="null"/> when no level is left.</param>
/// <param name="Times">The shortest time of each level.</param>
internal sealed record OfferedLevels(string Path, long? Version, IReadOnlyDictionary<int, long> Times);
