using System.Net;
using Marten;
using Marten.Events;
using Marten.Events.Daemon.Coordination;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.Workbenches;
using SciFiLarpNetwork.Backend.Domain.Workbenches;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Messages;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Workbenches;

/// <summary>The live updates of the workbench products, with the real SignalR client over long polling.</summary>
[Collection("Workbenches database")]
public sealed class WorkbenchProductLiveUpdatesTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private const string LivePath = $"{WorkbenchTestData.ProductsPath}/live";
    private const string NotificationShard = "WorkbenchProductNotifications:All";
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    private readonly WorkbenchTestData data = new(factory);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <remarks>The reset restarts the subscription from the present, so a change made before it runs would be skipped.</remarks>
    public async ValueTask InitializeAsync()
    {
        await factory.ResetAsync();
        await factory.Services.GetRequiredService<IProjectionCoordinator>().DaemonForMainDatabase()
            .WaitForShardToBeRunning(NotificationShard, Patience);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task CollectionLinksToTheLiveUpdates()
    {
        await factory.BootstrapAdministratorAsync();

        Assert.Equal(LivePath, (await data.ProductsAsync()).LinkHref(SirenRelations.LiveUpdates));
    }

    [Fact]
    public async Task ReaderHearsOfAMadeProduct()
    {
        await using var connection = Connect(await ReaderAsync());
        var heard = Listen(connection);
        await connection.StartAsync(Token);

        await MakeProductAsync();

        await heard.WaitAsync(Patience, Token);
    }

    [Fact]
    public async Task ReaderHearsOfACancelledProduct()
    {
        var token = await ReaderAsync();
        var productId = await MakeProductAsync();
        await factory.Services.GetRequiredService<IDocumentStore>().WaitForNonStaleProjectionDataAsync(Patience);
        await using var connection = Connect(token);
        var heard = Listen(connection);
        await connection.StartAsync(Token);

        using var response = await data.CancelAsync(productId);

        await heard.WaitAsync(Patience, Token);
    }

    [Fact]
    public async Task AnonymousConnectionIsRefused()
    {
        await using var connection = Connect(token: null);

        var failure = await Assert.ThrowsAsync<HttpRequestException>(() => connection.StartAsync(Token));

        Assert.Equal(HttpStatusCode.Unauthorized, failure.StatusCode);
    }

    private async Task<string> ReaderAsync()
    {
        await factory.BootstrapAdministratorAsync();
        return await data.ReaderAsync();
    }

    /// <summary>
    /// Makes a product without a signed-in player: signing one in moves the test clock to the event day, and SignalR,
    /// which uses the real clock, then closes the connection because the token looks expired.
    /// </summary>
    private async Task<Guid> MakeProductAsync()
    {
        var workbenches = factory.Services.GetRequiredService<IWorkbenchService>();
        var characterId = (await new MessageTestData(factory).CreateCharacterAsync("Kira")).CharacterId;
        await data.SaveWaitAsync(0);
        var cards = await data.CardsForAsync(await data.RecipeAsync());
        var started = await workbenches.StartAsync(characterId, Workbench.BiochemistryLab, Guid.NewGuid(), cards, false, Token);
        var made = await workbenches.FinishAsync(
            characterId, Workbench.BiochemistryLab, started.Attempt!.AttemptId, Token);
        return await data.ProductIdAsync(made.Attempt!.Result!.Product!.PickupCode);
    }

    private static Task Listen(HubConnection connection)
    {
        var heard = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        connection.On("productsChanged", () => { heard.TrySetResult(); });
        return heard.Task;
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
