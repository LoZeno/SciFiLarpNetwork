using System.Net;
using Marten;
using Marten.Events;
using Marten.Events.Daemon.Coordination;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Breaches;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using SciFiLarpNetwork.Backend.Tests.Integration.HackingChallenges;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Tests.Integration.HackingLog;

/// <summary>The live updates of the hacking log, with the real SignalR client over long polling.</summary>
[Collection("HackingLog database")]
public sealed class HackingLogLiveUpdatesTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private const string LogPath = "/local/api/v1/hacking-log";
    private const string LivePath = $"{LogPath}/live";
    private const string NotificationShard = "HackingLogNotifications:All";
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    private readonly HackingChallengeTestData _challenges = new(factory);
    private readonly HttpClient _client = factory.CreateClient();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <remarks>The reset restarts the subscription from the present, so an entry made before it runs would be skipped.</remarks>
    public async ValueTask InitializeAsync()
    {
        await factory.ResetAsync();
        await factory.Services.GetRequiredService<IProjectionCoordinator>().DaemonForMainDatabase()
            .WaitForShardToBeRunning(NotificationShard, Patience);
    }

    public ValueTask DisposeAsync()
    {
        _client.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task LogLinksToTheLiveUpdates()
    {
        var token = await DeviceApi.ReaderTokenAsync(factory, _client);

        using var response = await DeviceApi.SendAsync(_client, HttpMethod.Get, LogPath, token);

        Assert.Equal(LivePath, (await DeviceApi.ReadAsync(response)).LinkHref(SirenRelations.LiveUpdates));
    }

    [Fact]
    public async Task NewConnectionIsToldToReload()
    {
        using var heard = new SemaphoreSlim(0);
        await using var connection = Connect(await DeviceApi.ReaderTokenAsync(factory, _client));

        Assert.True(await OpenAsync(connection, heard));
    }

    [Fact]
    public async Task ReaderHearsOfAStartedChallenge()
    {
        var hacker = await _challenges.HackerAsync();
        using var heard = new SemaphoreSlim(0);
        await using var connection = Connect(await AdministratorTokenAsync());
        Assert.True(await OpenAsync(connection, heard));

        await _challenges.StartedAsync(hacker, _challenges.Targets.Add(1));

        Assert.True(await heard.WaitAsync(Patience, Token));
    }

    [Fact]
    public async Task ReaderHearsOfAnEndedChallenge()
    {
        var hacker = await _challenges.HackerAsync();
        var challenge = await _challenges.StartedAsync(hacker, _challenges.Targets.Add(1));
        await factory.Services.GetRequiredService<IDocumentStore>().WaitForNonStaleProjectionDataAsync(Patience);
        using var heard = new SemaphoreSlim(0);
        await using var connection = Connect(await AdministratorTokenAsync());
        Assert.True(await OpenAsync(connection, heard));

        (await _challenges.GiveUpAsync(hacker, challenge)).Dispose();

        Assert.True(await heard.WaitAsync(Patience, Token));
    }

    [Fact]
    public async Task ReaderHearsOfAPlantedStory()
    {
        var planting = new PlantingTestData(factory);
        await planting.StartAsync();
        await planting.UnlockAsync();
        await factory.Services.GetRequiredService<IDocumentStore>().WaitForNonStaleProjectionDataAsync(Patience);
        using var heard = new SemaphoreSlim(0);
        await using var connection = Connect(await AdministratorTokenAsync());
        Assert.True(await OpenAsync(connection, heard));

        await planting.SavedAsync();

        Assert.True(await heard.WaitAsync(Patience, Token));
    }

    [Fact]
    public async Task ReaderHearsOfACheckThatFoundNoProof()
    {
        var planting = new PlantingTestData(factory);
        await planting.StartAsync(hackingLevel: 4);
        var story = await planting.PlantedAsync();
        var defender = await planting.DefenderAsync(level: 3);
        await factory.Services.GetRequiredService<IDocumentStore>().WaitForNonStaleProjectionDataAsync(Patience);
        using var heard = new SemaphoreSlim(0);
        await using var connection = Connect(await AdministratorTokenAsync());
        Assert.True(await OpenAsync(connection, heard));

        (await planting.CheckAsync(defender, story.StoryId)).Dispose();

        Assert.True(await heard.WaitAsync(Patience, Token));
    }

    [Fact]
    public async Task AnonymousConnectionIsRefused()
    {
        await using var connection = Connect(token: null);

        var failure = await Assert.ThrowsAsync<HttpRequestException>(() => connection.StartAsync(Token));

        Assert.Equal(HttpStatusCode.Unauthorized, failure.StatusCode);
    }

    /// <remarks>
    /// Signing the hacker in already made the administrator account. SignalR closes a connection by the real clock, so the
    /// session is opened at the real time and not on the hacker's game day.
    /// </remarks>
    private async Task<string> AdministratorTokenAsync()
    {
        var gameTime = factory.Clock.GetLocalNow().DateTime;
        factory.Clock.SetLocalNow(TimeProvider.System.GetLocalNow().DateTime);
        var token = await AdministratorAuthenticationFactory.SignInAsync(_client, "local-admin-password-1");
        factory.Clock.SetLocalNow(gameTime);
        return token;
    }

    /// <returns>Whether the notice that every new connection gets arrived.</returns>
    private static async Task<bool> OpenAsync(HubConnection connection, SemaphoreSlim heard)
    {
        connection.On("entriesAdded", () => { heard.Release(); });
        await connection.StartAsync(Token);
        return await heard.WaitAsync(Patience, Token);
    }

    private HubConnection Connect(string? token) =>
        new HubConnectionBuilder()
            .WithUrl(new Uri(factory.Server.BaseAddress, LivePath), options =>
            {
                options.Transports = HttpTransportType.LongPolling;
                options.HttpMessageHandlerFactory = _ => factory.Server.CreateHandler();
                options.AccessTokenProvider = () => Task.FromResult(token);
            })
            .Build();
}
