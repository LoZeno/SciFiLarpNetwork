using System.Net;
using SciFiLarpNetwork.Backend.Application.HackingLog;
using SciFiLarpNetwork.Backend.Domain.Events.BreachAlertEvents;
using SciFiLarpNetwork.Backend.Domain.Hacking;
using SciFiLarpNetwork.Backend.Domain.HackingLog;
using SciFiLarpNetwork.Backend.Domain.Mailbox;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Infrastructure.BreachAlerts.BreachAlertDocuments;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Contacts;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using SciFiLarpNetwork.Backend.Tests.Integration.HackingLog;
using SciFiLarpNetwork.Backend.Tests.Integration.NetworkSignIn;
using SciFiLarpNetwork.Common.Siren;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;

namespace SciFiLarpNetwork.Backend.Tests.Integration.BreachAlerts;

/// <summary>Who sees which alerts over the device API, and what the Hacking log keeps of them (SPEC-70).</summary>
[Collection("BreachAlerts database")]
public sealed class BreachAlertsApiTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private static readonly ErrorSnapshot TargetNotFound = new(HttpStatusCode.NotFound, "errors.notFound");

    private readonly BreachAlertTestData _data = new(factory);
    private readonly HackingLogTestData _log = new(factory);

    public async ValueTask InitializeAsync()
    {
        await factory.ResetAsync();
        await _data.StartAsync();
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task SignedInDefenderFindsTheAlertsFromTheirSession()
    {
        var defender = await _data.SignedInDefenderAsync();
        using var response = await _data.Breaches.SendAsync(defender, HttpMethod.Get, $"{DevicePath}/character-session");

        Assert.Equal(BreachAlertTestData.AlertsPath, (await ReadAsync(response)).LinkHref(SirenRelations.BreachAlerts));
    }

    [Fact]
    public async Task AlertNamesTheTerminalOfTheHacker()
    {
        var (defender, _) = await AlertedAsync();

        Assert.Equal((await _data.BreachAsync()).Watch!.DeviceName,
            Assert.Single(await _data.AlertsAsync(defender)).GetProperty("terminalName").GetString());
    }

    [Fact]
    public async Task AlertOfARemoteBreachNamesNoTerminal()
    {
        await _data.GoRemoteAsync();
        var (defender, _) = await AlertedAsync();

        Assert.False(Assert.Single(await _data.AlertsAsync(defender)).TryGetProperty("terminalName", out _));
    }

    [Fact]
    public async Task OnlyARemoteBreachOffersItsOrigin()
    {
        var (defender, _) = await AlertedAsync();

        Assert.False(Assert.Single(await _data.AlertsAsync(defender)).TryGetProperty("originTargetId", out _));
    }

    [Fact]
    public async Task DefenderWhoWasNotSignedInFindsTheAlertOnTheNextDayOfTheEvent()
    {
        var defender = await _data.DefenderAsync();
        await _data.RaiseAlertsAsync();
        _data.SignIn.SetLocalNow(NetworkSignInTestData.On(1, 12));

        Assert.True(Assert.Single(await _data.AlertsAsync(await _data.SignedInAsync(defender))).GetProperty("isNew").GetBoolean());
    }

    [Fact]
    public async Task AlertIsNotShownInAnotherNetwork()
    {
        var (defender, _) = await AlertedAsync();
        var elsewhere = await _data.Breaches.Characters.SignedInElsewhereAsync(defender, "deck");

        Assert.Empty(await _data.AlertsAsync(elsewhere));
    }

    [Fact]
    public async Task AlertCannotBeTrackedFromAnotherNetwork()
    {
        await OpenStorageAsync();
        var (defender, alert) = await AlertedAsync();
        var elsewhere = await _data.Breaches.Characters.SignedInElsewhereAsync(defender, "deck");

        Assert.Equal(TargetNotFound, await _data.TrackingRefusalAsync(elsewhere, alert.Id));
    }

    [Fact]
    public async Task AlertOfAPastEventIsNotShown()
    {
        var (defender, _) = await AlertedAsync();

        Assert.Empty(await _data.AlertsAsync(await AtLaterEventAsync(defender)));
    }

    [Fact]
    public async Task AlertOfAPastEventCannotBeTracked()
    {
        await OpenStorageAsync();
        var (defender, alert) = await AlertedAsync();

        Assert.Equal(TargetNotFound, await _data.TrackingRefusalAsync(await AtLaterEventAsync(defender), alert.Id));
    }

    [Fact]
    public async Task ColleagueWithoutTheAlertCannotTrackIt()
    {
        await OpenStorageAsync();
        var (_, alert) = await AlertedAsync();
        var colleague = await _data.SignedInDefenderAsync("Orin");

        Assert.Equal(TargetNotFound, await _data.TrackingRefusalAsync(colleague, alert.Id));
    }

    [Fact]
    public async Task CharacterWithoutAccessCybersecurityIsRefused()
    {
        var character = await _data.SignedInAsync(await _data.CharacterAsync("Dana", [GameFlag.AccessHacking]));

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Forbidden, "errors.characterSkillRequired"),
            await _data.Breaches.RefusalAsync(character, HttpMethod.Get, BreachAlertTestData.AlertsPath));
    }

    [Fact]
    public async Task CharacterWithoutAccessCybersecurityCannotTrack()
    {
        var character = await _data.SignedInAsync(await _data.CharacterAsync("Dana", [GameFlag.AccessHacking]));

        Assert.Equal(HttpStatusCode.Forbidden, (await _data.TrackingRefusalAsync(character, Guid.NewGuid())).Status);
    }

    [Fact]
    public async Task HackerCannotReadTheAlertsOfTheNetwork() =>
        Assert.Equal(HttpStatusCode.Unauthorized,
            await _data.Breaches.StatusAsync(_data.Hacker, BreachAlertTestData.AlertsPath));

    [Fact]
    public async Task SeenAlertIsNotNewOnAnotherDevice()
    {
        var (defender, alert) = await AlertedAsync();
        (await _data.MarkSeenAsync(defender, alert.Id)).Dispose();
        var elsewhere = await _data.SignedInAsync(defender);

        Assert.Equal(0, (await _data.ListAsync(elsewhere)).Property("newCount").GetInt32());
    }

    [Fact]
    public async Task DevicesThatMarkTheSameAlertAtTheSameMomentLoseNoMark()
    {
        var (defender, first) = await AlertedAsync();
        await _data.LeaveAsync();
        await _data.ComeBackAsync();
        var second = await _data.RaisedForAsync(defender);
        var elsewhere = await _data.SignedInAsync(defender);
        factory.NextCommit.ArmBeforeSaveOf<BreachAlertSeen>(async () =>
            (await _data.MarkSeenAsync(elsewhere, first.Id)).Dispose());
        (await _data.MarkSeenAsync(defender, first.Id, second.Id)).Dispose();

        Assert.Equal(0, (await _data.ListAsync(defender)).Property("newCount").GetInt32());
    }

    [Fact]
    public async Task UnknownFieldInTheSeenRequestIsABadRequest()
    {
        var defender = await _data.SignedInDefenderAsync();

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.BadRequest, "errors.validation"),
            await _data.Breaches.RefusalAsync(defender, HttpMethod.Post, $"{BreachAlertTestData.AlertsPath}/seen",
                new { alertIds = Array.Empty<Guid>(), all = true }));
    }

    [Fact]
    public async Task AlertOfAnotherDefenderStaysNew()
    {
        var other = await _data.SignedInDefenderAsync("Orin");
        var (defender, _) = await AlertedAsync();
        (await _data.MarkSeenAsync(defender, (await _data.AlertOfAsync(other)).Id)).Dispose();

        Assert.Equal(1, (await _data.ListAsync(other)).Property("newCount").GetInt32());
    }

    [Fact]
    public async Task AlertsAreListedNewestFirst()
    {
        var (defender, first) = await AlertedAsync();
        await _data.LeaveAsync();
        await _data.ComeBackAsync();
        var second = await _data.RaisedForAsync(defender);

        Assert.Equal([second.Id, first.Id],
            (await _data.AlertsAsync(defender)).Select(alert => alert.GetProperty("alertId").GetGuid()));
    }

    [Fact]
    public async Task PlayerCannotChooseWhatTheyFind()
    {
        await OpenStorageAsync();
        var (defender, _) = await AlertedAsync();

        Assert.Equal(TargetNotFound, await _data.TrackingRefusalAsync(defender, await _data.Files.NodeIdAsync()));
    }

    [Fact]
    public async Task FoundFileShowsItsNameAndItsStorage()
    {
        var file = await _data.Files.FileAsync();
        await _data.Files.OpenStorageAsync();
        factory.Clock.Advance(TimeSpan.FromSeconds(1));
        await _data.Files.OpenedAsync(file);
        var finding = await FirstFindingAsync();

        Assert.Equal(("personalFile", "Memo", "#raven@enemy"),
            (finding.GetProperty("target").GetString(), finding.GetProperty("name").GetString(),
                finding.GetProperty("nodeLabel").GetString()));
    }

    [Fact]
    public async Task FoundFolderShowsItsNameAndItsStorage()
    {
        var finding = await FoundFolderAsync();

        Assert.Equal(("personalFolder", "Notes", "#raven@enemy"),
            (finding.GetProperty("target").GetString(), finding.GetProperty("name").GetString(),
                finding.GetProperty("nodeLabel").GetString()));
    }

    [Fact]
    public async Task FoundFolderHoldsNoCharacterName() =>
        Assert.DoesNotContain("Mira", (await FoundFolderAsync()).GetRawText(), StringComparison.OrdinalIgnoreCase);

    [Fact]
    public async Task FoundStorageHoldsNoCharacterName()
    {
        await OpenStorageAsync();

        Assert.DoesNotContain("Mira", (await FirstFindingAsync()).GetRawText(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task FindingHoldsNoText()
    {
        var file = await _data.Files.FileAsync(body: "Hold the dock.");
        await _data.Files.OpenStorageAsync();
        await _data.Files.OpenedAsync(file);

        Assert.DoesNotContain("dock", (await FirstFindingAsync()).GetRawText(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task AlertHoldsNoNameOfTheHacker()
    {
        await OpenStorageAsync();
        var (defender, alert) = await AlertedAsync();
        await _data.TrackAsync(defender, alert.Id);

        Assert.DoesNotContain("Kira", (await _data.ListAsync(defender)).Root.GetRawText(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task HackingLogNamesTheHackerAnAlertIsAbout()
    {
        await AlertedAsync();

        Assert.Equal((HackingTarget.TrackedHacker, "Kira", "Dana"), Facts(await EntryAsync(HackingLogEntryKind.AlertRaised)));
    }

    [Fact]
    public async Task HackingLogShowsTheTrackingChallenge()
    {
        await TrackedAsync();

        Assert.Equal((HackingTarget.TrackedHacker, "Kira", "Dana"),
            Facts(await EntryAsync(HackingLogEntryKind.ChallengeSucceeded)));
    }

    [Fact]
    public async Task HackingLogShowsAWinWithNothingLeftToFind()
    {
        await OpenStorageAsync();
        var colleague = await _data.SignedInDefenderAsync("Orin");
        var (defender, alert) = await AlertedAsync();
        var tooLate = await _data.TrackingAsync(defender, alert.Id);
        await _data.TrackAsync(colleague, (await _data.AlertOfAsync(colleague)).Id);
        (await _data.Challenges.WinAsync(defender, tooLate)).Dispose();

        Assert.Equal((HackingTarget.TrackedHacker, "Kira", "Dana"),
            Facts(await EntryAsync(HackingLogEntryKind.ChallengeNothingLeft)));
    }

    [Fact]
    public async Task HackingLogNamesTheOwnerOfAFoundThing()
    {
        await TrackedAsync();

        Assert.Contains("Mira Sol", (await EntryAsync(HackingLogEntryKind.HackFound)).TargetName, StringComparison.Ordinal);
    }

    [Fact]
    public async Task HackingLogShowsTheFoundOrigin()
    {
        await _data.GoRemoteAsync();
        var (defender, alert) = await AlertedAsync();
        await _data.TrackAsync(defender, alert.OriginTargetId!.Value);

        Assert.Equal((HackingTarget.TrackedHacker, "Kira", "Dana"),
            Facts(await EntryAsync(HackingLogEntryKind.HackOriginFound)));
    }

    private static (HackingTarget Target, string TargetName, string? Character) Facts(HackingLogEntry entry) =>
        (entry.Target, entry.TargetName, entry.Character?.Name);

    private async Task<HackingLogEntry> EntryAsync(HackingLogEntryKind kind) =>
        Assert.Single((await _log.PageAsync(new HackingLogQuery(AllEvents: true, Kind: kind))).Entries,
            entry => entry.Character?.Name == "Dana");

    private async Task OpenStorageAsync()
    {
        await _data.Files.FileAsync();
        await _data.Files.OpenStorageAsync();
    }

    private async Task<(SignedInCharacter Defender, BreachAlertDocument Alert)> AlertedAsync()
    {
        var defender = await _data.SignedInDefenderAsync();
        return (defender, await _data.RaisedForAsync(defender));
    }

    private async Task TrackedAsync()
    {
        await OpenStorageAsync();
        var (defender, alert) = await AlertedAsync();
        await _data.TrackAsync(defender, alert.Id);
    }

    private async Task<System.Text.Json.JsonElement> FirstFindingAsync()
    {
        var (defender, alert) = await AlertedAsync();
        await _data.TrackAsync(defender, alert.Id);
        return Assert.Single(await _data.FindingsAsync(defender));
    }

    /// <summary>The hacker unlocks a protected folder, and a defender finds it.</summary>
    private async Task<System.Text.Json.JsonElement> FoundFolderAsync()
    {
        var folder = await _data.Files.FolderAsync(level: 1);
        await _data.Files.OpenStorageAsync();
        await _data.Files.HackFolderAsync(folder);
        return await FirstFindingAsync();
    }

    private async Task<SignedInCharacter> AtLaterEventAsync(SignedInCharacter defender)
    {
        var larpEvent = await _data.SignIn.OpenLaterEventAsync(defender.Summary);
        return await _data.SignedInAsync(defender with
        {
            CardCode = await _data.SignIn.Cards.PrintCodeAsync(larpEvent, defender.Summary)
        });
    }
}
