using System.Diagnostics;
using JasperFx.Events.Projections;
using Marten;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Infrastructure.Administration.AdministratorDocuments;
using SciFiLarpNetwork.Backend.Tests.Integration.Api.Fixtures;
using IProjectionCoordinator = Marten.Events.Daemon.Coordination.IProjectionCoordinator;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Api;

/// <summary>The command 'parked' of the database program, which works beside a running backend (SPEC-80).</summary>
[Collection("Api database")]
public sealed class ParkedDocumentCommandTests(ApiApplicationFactory factory) : IClassFixture<ApiApplicationFactory>
{
    /// <summary>The database program only takes the names of real projections.</summary>
    private const string RealProjection = nameof(AdministratorAuditDocument);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task AnOperatorCanListParkedDocuments()
    {
        var (exitCode, output) = await DatabaseProgram.RunAsync(ConnectionOf(factory.Services), "parked");

        Assert.Equal((0, true), (exitCode, output.Contains("Nothing is parked.", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task AnOperatorCanReplayAParkedDocumentInTheRunningBackend()
    {
        var projection = new ProbeProjection { Name = RealProjection };
        await using var host = await factory.HostOnItsOwnDatabaseAsync(services => services.ConfigureMarten(options =>
        {
            options.Projections.All.RemoveAll(source => source.Name == RealProjection);
            options.Projections.Add(projection, ProjectionLifecycle.Async);
        }));
        var streamId = await StartParkedStreamAsync(host.Services);
        projection.IsFixed = true;

        var (_, output) = await DatabaseProgram.RunAsync(
            ConnectionOf(host.Services), "parked", "--projection", RealProjection, "--replay", "--all", "--wait", "30", "--yes");

        await using var session = host.Services.GetRequiredService<IDocumentStore>().QuerySession();
        var replayed = await session.LoadAsync<ProbeDocument>(streamId, Token);
        Assert.True(replayed == new ProbeDocument(streamId, "recovered"), output);
    }

    private static string ConnectionOf(IServiceProvider services) =>
        services.GetRequiredService<IConfiguration>().GetConnectionString("EventStore")!;

    private static async Task<Guid> StartParkedStreamAsync(IServiceProvider services)
    {
        var streamId = Guid.NewGuid();
        await using var session = services.GetRequiredService<IDocumentStore>().LightweightSession();
        session.Events.StartStream<ProbeDocument>(streamId, new ProbeFailed(), new ProbeRecovered());
        await session.SaveChangesAsync(Token);

        var daemon = services.GetRequiredService<IProjectionCoordinator>().DaemonForMainDatabase();
        var waited = Stopwatch.StartNew();
        while ((await daemon.FetchParkedIdentitiesAsync(RealProjection, null, Token)).Count == 0)
        {
            Assert.True(waited.Elapsed < TimeSpan.FromSeconds(30), "The probe document was never parked.");
            await Task.Delay(TimeSpan.FromMilliseconds(250), Token);
        }

        return streamId;
    }
}
