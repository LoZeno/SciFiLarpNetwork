using JasperFx.Events.Projections;
using Marten;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Api.Fixtures;

/// <summary>
/// A host with a projection and a subscription that fail on purpose, which Marten takes only at start-up. Every test of
/// <see cref="ProjectionFailureTests"/> shares it, because starting a host takes longer than the test itself.
/// </summary>
// ReSharper disable once ClassNeverInstantiated.Global
public sealed class FailingProbesFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly TestDatabase database = TestDatabase.Next();

    public ProbeProjection Projection { get; } = new();

    public ProbeSubscription Subscription { get; } = new();

    public async ValueTask InitializeAsync() => await database.CreateOrEmptyAsync();

    /// <summary>Makes both probes fail again and empties the database, with the failures the last test left.</summary>
    public async Task ResetAsync()
    {
        Projection.IsFixed = false;
        Subscription.Reset();
        await Services.ResetAllMartenDataAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("PathBase", "/local");
        builder.UseSetting("ConnectionStrings:EventStore", database.ConnectionString);
        builder.ConfigureTestServices(services => services.ConfigureMarten(options =>
        {
            options.Projections.Add(Projection, ProjectionLifecycle.Async);
            options.Events.Subscribe(Subscription);
        }));
    }
}
