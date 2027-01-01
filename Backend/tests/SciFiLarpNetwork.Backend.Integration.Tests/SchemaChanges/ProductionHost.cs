using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Logging;
using SciFiLarpNetwork.Backend.Tests.Integration.TestDoubles;

namespace SciFiLarpNetwork.Backend.Tests.Integration.SchemaChanges;

/// <summary>A backend with the settings of a production server, or of a development one.</summary>
internal sealed class ProductionHost(
    string connectionString,
    string environment = "Production",
    string? maintenanceConnection = null) : WebApplicationFactory<Program>
{
    public CapturingLoggerProvider LogMessages { get; } = new();

    public async Task<bool> IsReadyAsync()
    {
        using var client = CreateClient();
        using var response = await client.GetAsync("/health/ready", TestContext.Current.CancellationToken);
        return response.IsSuccessStatusCode;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(environment);
        builder.UseSetting("ConnectionStrings:EventStore", connectionString);
        builder.UseSetting("ConnectionStrings:EventStoreMaintenance", maintenanceConnection);
        builder.ConfigureLogging(logging =>
        {
            logging.ClearProviders();
            logging.AddProvider(LogMessages);
        });
    }
}
