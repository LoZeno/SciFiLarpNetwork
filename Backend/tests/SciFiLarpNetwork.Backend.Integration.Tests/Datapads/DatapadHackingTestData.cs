using System.Net;
using Marten;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using SciFiLarpNetwork.Backend.Application.Datapads;
using SciFiLarpNetwork.Backend.Infrastructure.Datapads.DatapadDocuments;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Contacts;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using SciFiLarpNetwork.Backend.Tests.Integration.HackingChallenges;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Datapads;

/// <summary>Hackers who open datapads on the Computer screen and win or lose the challenges against them.</summary>
internal sealed class DatapadHackingTestData
{
    private readonly AdministratorAuthenticationFactory _factory;

    public const string ComputerPath = "/local/api/v1/device/computer";

    public const string DatapadTarget = "datapad";

    public const string FolderTarget = "datapadFolder";

    public const string FileTarget = "datapadFile";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public DatapadHackingTestData(AdministratorAuthenticationFactory factory)
    {
        _factory = factory;
        Challenges = new HackingChallengeTestData(factory);
        Reader = new DatapadReaderTestData(factory, Challenges.Characters);
    }

    public HackingChallengeTestData Challenges { get; }

    public DatapadReaderTestData Reader { get; }

    public ContactsTestData Characters => Challenges.Characters;

    private DatapadTestData Datapads => Reader.Datapads;

    /// <summary>A datapad with one folder and one file in it.</summary>
    public async Task<HackableDatapad> DatapadAsync(int difficulty, int folderLevel = 0, int fileLevel = 0,
        bool isReadWrite = false)
    {
        var (datapad, folderId) = await Datapads.FolderAsync(
            isReadWrite ? await Reader.ReadWriteAsync(difficulty) : await Reader.DatapadAsync(difficulty), "Vault",
            encryptionLevel: folderLevel);
        (datapad, var fileId) = await Datapads.FileAsync(datapad,
            DatapadTestData.File(folderId, "Secret plan", "Meet at dawn.", fileLevel));
        return new HackableDatapad(datapad.DatapadId, folderId, fileId);
    }

    /// <summary>A datapad stored as it was before the history of its levels was kept.</summary>
    public async Task<HackableDatapad> OldDatapadAsync(int difficulty, int folderLevel = 0)
    {
        var datapad = await DatapadAsync(difficulty, folderLevel);
        var table = _factory.Services.GetRequiredService<IDocumentStore>().Options
            .FindOrResolveDocumentType(typeof(DatapadDocument)).TableName.QualifiedName;
        await using var connection = new NpgsqlConnection(
            _factory.Services.GetRequiredService<IConfiguration>().GetConnectionString("EventStore"));
        await connection.OpenAsync(Token);
        await using var forget = new NpgsqlCommand(
            $"UPDATE {table} SET data = data - 'LevelChanges' WHERE id = $1 AND data ? 'LevelChanges'", connection) // NOSONAR S2077: the table name comes from Marten
        {
            Parameters = { new NpgsqlParameter { Value = datapad.DatapadId } }
        };
        Assert.Equal(1, await forget.ExecuteNonQueryAsync(Token));
        return datapad;
    }

    public async Task ChangeDifficultyAsync(HackableDatapad datapad, int difficulty) =>
        await Reader.ChangeAsync(await DetailsAsync(datapad), hackingDifficulty: difficulty);

    public async Task ChangeFolderAsync(HackableDatapad datapad, int level)
    {
        var folder = DatapadTestData.FolderOf(await DetailsAsync(datapad), datapad.FolderId);
        Succeeded(await Datapads.Tree.EditFolderAsync(datapad.DatapadId, datapad.FolderId, folder.Version,
            new DatapadFolderDefinition(folder.ParentFolderId, folder.Name, level), Token));
    }

    /// <summary>Gives the file another level, and another folder when <paramref name="toTheTop"/>.</summary>
    public async Task ChangeFileAsync(HackableDatapad datapad, int level, bool toTheTop = false, string title = "Secret plan")
    {
        var file = DatapadTestData.FileOf(await DetailsAsync(datapad), datapad.FileId);
        Succeeded(await Datapads.Tree.EditFileAsync(datapad.DatapadId, datapad.FileId, file.Version,
            DatapadTestData.File(toTheTop ? null : file.ParentFolderId, title, "Meet at dawn.", level), Token));
    }

    public Task<HttpResponseMessage> OpenAsync(SignedInCharacter hacker, string? accessCode = DatapadReaderTestData.Code) =>
        Characters.SendAsync(hacker, HttpMethod.Post, $"{ComputerPath}/datapad-openings", new { accessCode });

    public async Task<SirenDocument> OpenedAsync(SignedInCharacter hacker, string accessCode = DatapadReaderTestData.Code)
    {
        using var response = await OpenAsync(hacker, accessCode);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await ReadAsync(response);
    }

    public async Task HackAsync(SignedInCharacter hacker, string target, Guid targetId, string? plugCode = null)
    {
        var challenge = await Challenges.StartedAsync(hacker, targetId, plugCode, target);
        if (challenge.Outcome == "running")
        {
            using var won = await Challenges.WinAsync(hacker, challenge);
            challenge = await HackingChallengeTestData.SnapshotAsync(won);
        }

        Assert.Equal("succeeded", challenge.Outcome);
    }

    /// <summary>A hacker who opened the datapad and hacked the datapad itself.</summary>
    public async Task<SignedInCharacter> HackerOfAsync(HackableDatapad datapad, string name = "Kira")
    {
        var hacker = await Challenges.HackerAsync(name);
        await OpenedAsync(hacker);
        await HackAsync(hacker, DatapadTarget, datapad.DatapadId);
        return hacker;
    }

    /// <summary>The names of the folders and files that the character finds open on the Datapads screen.</summary>
    public async Task<string?[]> OpenItemsAsync(SignedInCharacter character) =>
    [
        .. DatapadReaderTestData.ItemsOf(await Reader.OpenedAsync(character)).Where(item => !item.IsLocked).Select(item => item.Name)
    ];

    public async Task<HttpStatusCode> ReadFileAsync(SignedInCharacter character, HackableDatapad datapad)
    {
        using var response = await Characters.SendAsync(character, HttpMethod.Get,
            DatapadReaderTestData.FilePath(await Reader.OpeningIdAsync(character), datapad.FileId));
        return response.StatusCode;
    }

    public async Task RemoveFileAsync(HackableDatapad datapad) =>
        Succeeded(await Datapads.Tree.RemoveFileAsync(datapad.DatapadId, datapad.FileId,
            DatapadTestData.FileOf(await DetailsAsync(datapad), datapad.FileId).Version, Token));

    /// <summary>Removes the folder, which must be empty.</summary>
    public async Task RemoveFolderAsync(HackableDatapad datapad) =>
        Succeeded(await Datapads.Tree.RemoveFolderAsync(datapad.DatapadId, datapad.FolderId,
            DatapadTestData.FolderOf(await DetailsAsync(datapad), datapad.FolderId).Version, Token));

    /// <summary>Removes the files with this level of their own.</summary>
    public async Task RemoveFilesAsync(HackableDatapad datapad, int level)
    {
        foreach (var file in (await DetailsAsync(datapad)).Files.Where(file => file.EncryptionLevel == level))
        {
            Succeeded(await Datapads.Tree.RemoveFileAsync(datapad.DatapadId, file.FileId, file.Version, Token));
        }
    }

    /// <summary>Adds files at level 0 to the folder, as a game master does.</summary>
    public async Task AddFilesAsync(HackableDatapad datapad, int count)
    {
        var details = await DetailsAsync(datapad);
        for (var index = 0; index < count; index++)
        {
            (details, _) = await Datapads.FileAsync(details,
                DatapadTestData.File(datapad.FolderId, $"File {index}", "Meet at dusk.", 0));
        }
    }

    /// <summary>Restores the removed file to its folder, or to the top when that is gone too.</summary>
    public async Task RestoreFileAsync(HackableDatapad datapad)
    {
        var restores = _factory.Services.GetRequiredService<IDatapadRestoreService>();
        var deleted = (await restores.GetDeletedItemsAsync(datapad.DatapadId, Token))!.Items
            .Single(item => item.ItemId == datapad.FileId);
        Succeeded(await restores.RestoreAsync(datapad.DatapadId, datapad.FileId, deleted.Version, confirmedLevel: null, Token));
    }

    public async Task<DatapadDetails> DetailsAsync(HackableDatapad datapad) =>
        (await Datapads.Datapads.GetDatapadAsync(datapad.DatapadId, Token))!;

    private static void Succeeded(DatapadResult<DatapadDetails> result) =>
        Assert.Equal(DatapadOutcome.Succeeded, result.Outcome);
}

/// <param name="FolderId">The folder <c>Vault</c> at the top.</param>
/// <param name="FileId">The file <c>Secret plan</c> in that folder.</param>
internal sealed record HackableDatapad(Guid DatapadId, Guid FolderId, Guid FileId);
