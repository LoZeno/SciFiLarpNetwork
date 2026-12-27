using System.Net;
using Marten;
using Marten.Events;
using Marten.Events.Daemon.Coordination;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Tests.Integration.HackingPlugs;

/// <summary>The live updates of the hacking plugs, with the real SignalR client over long polling.</summary>
[Collection("HackingPlugs database")]
public sealed class HackingPlugLiveUpdatesTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private const string PlugsPath = "/local/api/v1/hacking-plugs";
    private const string LivePath = $"{PlugsPath}/live";
    private const string NotificationShard = "HackingPlugNotifications:All";
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    private readonly HackingPlugTestData _data = new(factory);
    private readonly HttpClient _client = factory.CreateClient();

    public static TheoryData<string> Changes => ["create", "edit", "print", "use", "archive", "unarchive"];

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <remarks>The reset restarts the subscription from the present, so a change made before it runs would be skipped.</remarks>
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
    public async Task CollectionLinksToTheLiveUpdates()
    {
        var token = await DeviceApi.ReaderTokenAsync(factory, _client);

        using var response = await DeviceApi.SendAsync(_client, HttpMethod.Get, PlugsPath, token);

        Assert.Equal(LivePath, (await DeviceApi.ReadAsync(response)).LinkHref(SirenRelations.LiveUpdates));
    }

    [Fact]
    public async Task NewConnectionIsToldToReload()
    {
        using var heard = new SemaphoreSlim(0);
        await using var connection = Connect(await DeviceApi.ReaderTokenAsync(factory, _client));

        Assert.True(await OpenAsync(connection, heard));
    }

    [Theory]
    [MemberData(nameof(Changes))]
    public async Task ReaderHearsOfEveryChange(string change)
    {
        var token = await DeviceApi.ReaderTokenAsync(factory, _client);
        var plug = await _data.CreateAsync();
        if (change == "unarchive")
        {
            await _data.Plugs.ArchivePlugAsync(plug.Plug.PlugId, Token);
        }

        await factory.Services.GetRequiredService<IDocumentStore>().WaitForNonStaleProjectionDataAsync(Patience);
        using var heard = new SemaphoreSlim(0);
        await using var connection = Connect(token);
        Assert.True(await OpenAsync(connection, heard));

        await MakeAsync(change, plug);

        Assert.True(await heard.WaitAsync(Patience, Token));
    }

    [Fact]
    public async Task AnonymousConnectionIsRefused()
    {
        await using var connection = Connect(token: null);

        var failure = await Assert.ThrowsAsync<HttpRequestException>(() => connection.StartAsync(Token));

        Assert.Equal(HttpStatusCode.Unauthorized, failure.StatusCode);
    }

    private Task MakeAsync(string change, PrintedPlug plug) =>
        change switch
        {
            "create" => _data.CreateWithoutCardAsync(HackingPlugTestData.Spike with { Name = "Needle" }),
            "edit" => _data.Plugs.UpdatePlugAsync(plug.Plug.PlugId, plug.Plug.Version,
                HackingPlugTestData.Spike with { RemainingUses = 9 }, Token),
            "print" => _data.PrintCodeAsync(plug.Plug.PlugId),
            "use" => _data.UseAsync(plug.Code),
            "archive" => _data.Plugs.ArchivePlugAsync(plug.Plug.PlugId, Token),
            _ => _data.Plugs.UnarchivePlugAsync(plug.Plug.PlugId, Token)
        };

    /// <returns>Whether the notice that every new connection gets arrived.</returns>
    private static async Task<bool> OpenAsync(HubConnection connection, SemaphoreSlim heard)
    {
        connection.On("plugsChanged", () => { heard.Release(); });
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
