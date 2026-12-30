using System.Net;
using SciFiLarpNetwork.Backend.Application.Datapads;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Contacts;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Datapads;

/// <summary>Signed-in characters who open datapads through the device API.</summary>
/// <param name="characters">Where the characters sign in, when other test data signs them in.</param>
internal sealed class DatapadReaderTestData(AdministratorAuthenticationFactory factory, ContactsTestData? characters = null)
{
    public const string ReaderPath = "/local/api/v1/device/datapads";

    public const string Code = "ABC123";

    public ContactsTestData Characters { get; } = characters ?? new ContactsTestData(factory);

    public DatapadTestData Datapads { get; } = new(factory);

    public async Task<DatapadDetails> DatapadAsync(int hackingDifficulty = 0) =>
        (await Datapads.Datapads.CreateDatapadAsync(Guid.NewGuid(), Definition(Code, hackingDifficulty),
            DatapadTestData.Token)).Value!;

    /// <summary>A datapad that players may change.</summary>
    public async Task<DatapadDetails> ReadWriteAsync(int hackingDifficulty = 0) =>
        (await Datapads.Datapads.CreateDatapadAsync(Guid.NewGuid(),
            Definition(Code, hackingDifficulty) with { IsReadWrite = true }, DatapadTestData.Token)).Value!;

    public async Task ChangeAsync(DatapadDetails datapad, string accessCode = Code, int hackingDifficulty = 0) =>
        Assert.Equal(DatapadOutcome.Succeeded, (await Datapads.Datapads.UpdateDatapadAsync(datapad.DatapadId,
            datapad.Version, Definition(accessCode, hackingDifficulty), DatapadTestData.Token)).Outcome);

    /// <summary>An unprotected datapad with one readable file at the top.</summary>
    public async Task<(DatapadDetails Datapad, Guid FileId)> DatapadWithFileAsync(string title = "Memo",
        string body = "Run **now**.") =>
        await Datapads.FileAsync(await DatapadAsync(), DatapadTestData.File(title: title, body: body));

    /// <summary>Prints one more card of the datapad.</summary>
    public async Task<DatapadCopySummary> CardAsync(DatapadDetails datapad)
    {
        var printed = await Datapads.Prints.PrintAsync(Guid.NewGuid(), [datapad.DatapadId], 1, DatapadTestData.Token);
        var qrCode = Assert.Single(printed.Value!).QrCode;
        return (await Datapads.Copies.GetCopiesAsync(datapad.DatapadId, DatapadTestData.Token))!
            .Single(copy => copy.QrCode == qrCode);
    }

    public async Task DeactivateAsync(DatapadCopySummary card) =>
        Assert.Equal(DatapadOutcome.Succeeded,
            (await Datapads.Copies.DeactivateCopyAsync(card.CopyId, DatapadTestData.Token)).Outcome);

    public Task<HttpResponseMessage> OpenAsync(SignedInCharacter character, string? accessCode = Code) =>
        Characters.SendAsync(character, HttpMethod.Post, $"{ReaderPath}/openings", new { accessCode });

    /// <summary>Opens the datapad, checks that it worked, and returns the opening.</summary>
    public async Task<SirenDocument> OpenedAsync(SignedInCharacter character, string accessCode = Code)
    {
        using var response = await OpenAsync(character, accessCode);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await ReadAsync(response);
    }

    public async Task<Guid> OpeningIdAsync(SignedInCharacter character, string code = Code) =>
        (await OpenedAsync(character, code)).Property("openingId").GetGuid();

    public async Task TypeWrongCodesAsync(SignedInCharacter character, int count)
    {
        for (var index = 0; index < count; index++)
        {
            using var response = await OpenAsync(character, $"WRONG{index}");
            Assert.Equal(new ErrorSnapshot(HttpStatusCode.NotFound, "errors.codeNotRecognized"), await ErrorAsync(response));
        }
    }

    public static string OpeningPath(Guid openingId) => $"{ReaderPath}/openings/{openingId:D}";

    public static string FilePath(Guid openingId, Guid fileId) => $"{OpeningPath(openingId)}/files/{fileId:D}";

    public static string SavePath(Guid openingId, Guid fileId) => $"{FilePath(openingId, fileId)}/saved-copies";

    public Task<HttpResponseMessage> SaveAsync(SignedInCharacter character, Guid openingId, Guid fileId,
        Guid? requestId = null, bool acceptsLessProtectedCopy = false) =>
        Characters.SendAsync(character, HttpMethod.Post, SavePath(openingId, fileId),
            new { requestId = requestId ?? Guid.NewGuid(), acceptsLessProtectedCopy });

    /// <summary>The folders and files the player sees, each with whether it is locked.</summary>
    public static (string? Name, bool IsLocked)[] ItemsOf(SirenDocument opened) =>
    [
        .. opened.Entities()
            .Select(entity => entity.GetProperty("properties"))
            .Select(item => (
                (item.TryGetProperty("name", out var name) ? name : item.GetProperty("title")).GetString(),
                item.GetProperty("isLocked").GetBoolean()))
    ];

    private static DatapadDefinition Definition(string accessCode, int hackingDifficulty) =>
        DatapadTestData.Definition(accessCode: accessCode) with { HackingDifficulty = hackingDifficulty };
}
