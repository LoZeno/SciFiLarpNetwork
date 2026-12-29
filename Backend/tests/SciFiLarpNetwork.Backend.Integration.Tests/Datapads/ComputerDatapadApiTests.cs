using System.Net;
using SciFiLarpNetwork.Backend.Application.HackingLog;
using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Domain.Hacking;
using SciFiLarpNetwork.Backend.Domain.HackingLog;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Contacts;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using SciFiLarpNetwork.Backend.Tests.Integration.HackingLog;
using static SciFiLarpNetwork.Backend.Tests.Integration.Datapads.DatapadHackingTestData;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Datapads;

/// <summary><b>Hack a datapad</b> on the Computer screen, and what it leaves in the hacking log (SPEC-37).</summary>
[Collection("DatapadHacking database")]
public sealed class ComputerDatapadApiTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private static readonly ErrorSnapshot SkillRequired = new(HttpStatusCode.Forbidden, "errors.characterSkillRequired");

    private readonly DatapadHackingTestData _data = new(factory);
    private readonly HackingLogTestData _log = new(factory);

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task HomeOffersTheComputerToAHacker()
    {
        var home = await ReadAsync(await _data.Characters.SendAsync(await _data.Challenges.HackerAsync(), HttpMethod.Get,
            "/local/api/v1/device/character-session"));

        Assert.Equal(ComputerPath, home.LinkHref("urn:scifilarnetwork:rels:computer"));
    }

    [Theory]
    [InlineData(new[] { GameFlag.AccessHacking }, new[] { "open-datapad" })]
    [InlineData(new[] { GameFlag.AccessCybersecurity }, new[] { "open-encryption-request", "open-datapad-to-encrypt" })]
    [InlineData(new[] { GameFlag.AccessHacking, GameFlag.AccessCybersecurity },
        new[] { "open-encryption-request", "open-datapad-to-encrypt", "open-datapad" })]
    public async Task ScreenHasASectionForEachSkill(GameFlag[] gameFlags, string[] actions)
    {
        var kira = await _data.Challenges.SkilledAsync("Kira", gameFlags);

        var screen = await ReadAsync(await _data.Characters.SendAsync(kira, HttpMethod.Get, ComputerPath));

        Assert.Equal(actions, screen.ActionNames());
    }

    [Theory]
    [InlineData("POST", "")]
    [InlineData("GET", "/5f0d7a11-93c4-4c6e-9b1e-0f2f6f2f7a01")]
    public async Task SectionNeedsAccessHacking(string method, string path)
    {
        var vex = await _data.Challenges.SkilledAsync("Vex", GameFlag.AccessCybersecurity);

        using var response = await _data.Characters.SendAsync(vex, HttpMethod.Parse(method),
            $"{ComputerPath}/datapad-openings{path}", method == "POST" ? new { accessCode = "ABC123" } : null);

        Assert.Equal(SkillRequired, await ErrorAsync(response));
    }

    [Fact]
    public async Task HackerCannotOpenEncryptionRequests()
    {
        using var response = await _data.Characters.SendAsync(await _data.Challenges.HackerAsync(), HttpMethod.Post,
            $"{ComputerPath}/encryption-requests", new { code = "ABC234" });

        Assert.Equal(SkillRequired, await ErrorAsync(response));
    }

    [Fact]
    public async Task ProtectedDatapadShowsItsNameAndNoTree()
    {
        await _data.DatapadAsync(2);

        var opened = await _data.OpenedAsync(await _data.Challenges.HackerAsync());

        Assert.Equal(("Captain's log", true, 0), (opened.Property("name").GetString(),
            opened.Property("isProtected").GetBoolean(), DatapadReaderTestData.ItemsOf(opened).Length));
    }

    [Fact]
    public async Task LockedFolderShowsItsNameAndNothingItHolds()
    {
        await _data.DatapadAsync(0, folderLevel: 2);

        var opened = await _data.OpenedAsync(await _data.Challenges.HackerAsync());

        Assert.Equal([("Vault", true)], DatapadReaderTestData.ItemsOf(opened));
    }

    [Fact]
    public async Task SuccessShowsWhatItOpened()
    {
        var datapad = await _data.DatapadAsync(1);
        var kira = await _data.HackerOfAsync(datapad);

        Assert.Equal([("Vault", false), ("Secret plan", false)],
            DatapadReaderTestData.ItemsOf(await _data.OpenedAsync(kira)));
    }

    [Fact]
    public async Task ComputerNeverHoldsTheTextOfAFileNorItsAddress()
    {
        var kira = await _data.HackerOfAsync(await _data.DatapadAsync(1));

        using var response = await _data.OpenAsync(kira);

        Assert.DoesNotContain(["Meet at dawn", "/files/"],
            (await response.Content.ReadAsStringAsync(DatapadTestData.Token)).Contains);
    }

    [Fact]
    public async Task OpeningWorksOnTheDatapadsScreenToo()
    {
        await _data.DatapadAsync(0);
        var kira = await _data.Challenges.HackerAsync();
        var opened = await _data.OpenedAsync(kira);

        using var response = await _data.Characters.SendAsync(kira, HttpMethod.Get,
            opened.LinkHref("urn:scifilarnetwork:rels:opened-datapad")!);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData(false, null)]
    [InlineData(true, 2)]
    public async Task LockTellsItsLevelOnlyWhenHackersMaySeeLevels(bool showLevels, int? level)
    {
        await _data.Challenges.SaveSettingsAsync(HackingSettings.Default with { ShowLevelsToHackers = showLevels });
        await _data.DatapadAsync(0, folderLevel: 2);

        var folder = (await _data.OpenedAsync(await _data.Challenges.HackerAsync())).Entities()
            .Single().GetProperty("properties");

        Assert.Equal(level, folder.TryGetProperty("level", out var shown) ? shown.GetInt32() : null);
    }

    [Fact]
    public async Task UnknownCodeIsNotRecognized()
    {
        using var response = await _data.OpenAsync(await _data.Challenges.HackerAsync(), "NOTHERE");

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.NotFound, "errors.codeNotRecognized"), await ErrorAsync(response));
    }

    [Fact]
    public async Task WrongCodesOfBothScreensCountTogether()
    {
        var kira = await _data.Challenges.HackerAsync();
        await _data.DatapadAsync(1);
        await _data.Reader.TypeWrongCodesAsync(kira, 10);

        using var response = await _data.OpenAsync(kira);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.TooManyRequests, "errors.tooManyAccessCodeAttempts"),
            await ErrorAsync(response));
    }

    [Fact]
    public async Task DeactivatedCardNoLongerWorks()
    {
        var card = await _data.Reader.CardAsync(await _data.Reader.DatapadAsync(1));
        await _data.Reader.DeactivateAsync(card);

        using var response = await _data.OpenAsync(await _data.Challenges.HackerAsync(), card.QrCode);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Gone, "errors.datapadNoLongerWorks"), await ErrorAsync(response));
    }

    [Fact]
    public async Task OpeningWithAnOldAccessCodeNoLongerWorks()
    {
        var datapad = await _data.Reader.DatapadAsync(1);
        var kira = await _data.Challenges.HackerAsync();
        var self = (await _data.OpenedAsync(kira)).LinkHref("self")!;
        await _data.Reader.ChangeAsync(datapad, "NEW456", 1);

        using var response = await _data.Characters.SendAsync(kira, HttpMethod.Get, self);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Gone, "errors.datapadNoLongerWorks"), await ErrorAsync(response));
    }

    [Fact]
    public async Task HackingLogTellsWhatWasOpenedAndByWhom()
    {
        var datapad = await _data.DatapadAsync(0, fileLevel: 1);
        var kira = await _data.Challenges.HackerAsync();
        await _data.OpenedAsync(kira);
        await _data.HackAsync(kira, FileTarget, datapad.FileId);

        var entry = Assert.Single(await _log.EntriesAsync(), entry => entry.Kind == HackingLogEntryKind.TargetOpened);

        Assert.Equal((HackingTarget.DatapadFile, "Secret plan", "Kira", "Network public", "Terminal of Kira", 1),
            (entry.Target, entry.TargetName, entry.Character!.Name, entry.NetworkName, entry.DeviceName, entry.Difficulty));
    }

    [Fact]
    public async Task HackingLogFindsEverythingAboutADatapad()
    {
        var datapad = await _data.DatapadAsync(1, folderLevel: 2);
        var kira = await _data.HackerOfAsync(datapad);
        await _data.HackAsync(kira, FolderTarget, datapad.FolderId);

        Assert.Equal(6, (await _log.PageAsync(new HackingLogQuery(AllEvents: true, DatapadId: datapad.DatapadId))).Entries.Count);
    }

    [Fact]
    public async Task HackingLogHoldsNeitherTheTextNorTheCodeOfADatapad()
    {
        var datapad = await _data.DatapadAsync(1);
        await _data.HackerOfAsync(datapad);

        await _log.AssertHoldsNoneOfAsync("Meet at dawn", DatapadReaderTestData.Code);
    }
}
