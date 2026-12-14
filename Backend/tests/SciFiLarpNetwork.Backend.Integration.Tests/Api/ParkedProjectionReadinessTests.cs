using System.Diagnostics;
using System.Text.Json;
using JasperFx.Events;
using JasperFx.Events.Projections;
using Marten;
using Marten.Events.Aggregation;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Tests.Integration.Api.Fixtures;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Api;

[Collection("Api database")]
public sealed class ParkedProjectionReadinessTests(ApiApplicationFactory factory) : IClassFixture<ApiApplicationFactory>
{
    private static readonly TimeSpan ParkingTimeout = TimeSpan.FromSeconds(30);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ReadinessIsDegradedWhileAProjectionIsParked()
    {
        var database = TestDatabase.Next();
        await database.EnsureCreatedAsync();
        await using var host = HostWithFailingProjection(database);
        using var client = host.CreateClient();

        await AppendFailingEventAsync(host.Services.GetRequiredService<IDocumentStore>());

        Assert.Equal(
            new { Overall = "Degraded", Projections = "Degraded" },
            await ReadinessOncePastHealthyAsync(client));
    }

    private WebApplicationFactory<Program> HostWithFailingProjection(TestDatabase database) =>
        factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:EventStore", database.ConnectionString);
            builder.ConfigureTestServices(services => services.ConfigureMarten(options =>
                options.Projections.Add<FailingProbeProjection>(ProjectionLifecycle.Async)));
        });

    private static async Task AppendFailingEventAsync(IDocumentStore store)
    {
        await using var session = store.LightweightSession();
        session.Events.StartStream<FailingProbeDocument>(Guid.NewGuid(), new FailingProbeEvent());
        await session.SaveChangesAsync(Token);
    }

    private static async Task<object> ReadinessOncePastHealthyAsync(HttpClient client)
    {
        var waited = Stopwatch.StartNew();
        while (true)
        {
            var (overall, projections) = await ReadinessAsync(client);
            if (projections != "Healthy" || waited.Elapsed > ParkingTimeout)
            {
                return new { Overall = overall, Projections = projections };
            }

            await Task.Delay(TimeSpan.FromMilliseconds(250), Token);
        }
    }

    private static async Task<(string Overall, string Projections)> ReadinessAsync(HttpClient client)
    {
        using var response = await client.GetAsync("/local/health/ready", Token);
        using var body = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(Token), cancellationToken: Token);
        var projections = body.RootElement.GetProperty("checks").TryGetProperty("projections", out var check)
            ? check.GetProperty("status").GetString() ?? string.Empty
            : "Healthy";
        return (body.RootElement.GetProperty("status").GetString() ?? string.Empty, projections);
    }
}

public sealed record FailingProbeEvent;

public sealed record FailingProbeDocument(Guid Id);

public partial class FailingProbeProjection : SingleStreamProjection<FailingProbeDocument, Guid>
{
    public FailingProbeProjection()
    {
        IncludeType<FailingProbeEvent>();
    }

    public override FailingProbeDocument? Evolve(FailingProbeDocument? snapshot, Guid id, IEvent e) =>
        throw new InvalidOperationException("The probe projection always fails, so the daemon parks its stream.");
}
