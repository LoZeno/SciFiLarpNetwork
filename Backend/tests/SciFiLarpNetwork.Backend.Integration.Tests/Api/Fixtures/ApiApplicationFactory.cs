using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Marten;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Tests.Integration.Api.ContractProbes;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Api.Fixtures;

// xUnit creates this fixture through IClassFixture<ApiApplicationFactory>.
// ReSharper disable once ClassNeverInstantiated.Global
public sealed class ApiApplicationFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly TestDatabase database = TestDatabase.Next();

    // Database numbers depend on the order hosts are built, so this one may hold another host's data from a past run.
    public async ValueTask InitializeAsync()
    {
        await database.EnsureCreatedAsync();
        await Services.ResetAllMartenDataAsync();
    }

    /// <summary>
    /// Builds a second host for a test that must register a service at start-up. It has its own emptied database, so
    /// its projection daemon never shares this fixture's and no past run's data is left in it.
    /// </summary>
    public async Task<WebApplicationFactory<Program>> HostOnItsOwnDatabaseAsync(Action<IServiceCollection> configureServices)
    {
        var ownDatabase = TestDatabase.Next();
        await ownDatabase.EnsureCreatedAsync();
        var host = WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:EventStore", ownDatabase.ConnectionString);
            builder.ConfigureTestServices(configureServices);
        });
        await host.Services.ResetAllMartenDataAsync();
        return host;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("PathBase", "/local");
        // Every test signs in from the same loopback address, so the per-address sign-in and device registration limits would refuse later tests.
        builder.UseSetting("AdministratorSignIn:RateLimit:PermitLimit", "1000000");
        builder.UseSetting("DeviceRegistration:RateLimit:PermitLimit", "1000000");
        builder.UseSetting("ConnectionStrings:EventStore", database.ConnectionString);
        builder.ConfigureTestServices(services =>
        {
            services
                .AddControllers()
                .PartManager.ApplicationParts.Add(new AssemblyPart(typeof(ApiContractProbeController).Assembly));

            services.AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = TestAuthenticationHandler.SchemeName;
                options.DefaultChallengeScheme = TestAuthenticationHandler.SchemeName;
                options.DefaultForbidScheme = TestAuthenticationHandler.SchemeName;
            }).AddScheme<AuthenticationSchemeOptions, TestAuthenticationHandler>(
                TestAuthenticationHandler.SchemeName,
                _ => { });
            services.AddAuthorization(options =>
            {
                options.AddPolicy(
                    "ContractAdmin",
                    policy => policy.RequireClaim(ClaimTypes.Role, "admin"));
            });
        });
    }

}
