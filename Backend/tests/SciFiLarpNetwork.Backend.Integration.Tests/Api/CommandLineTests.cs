using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Tests.Integration.Api.Fixtures;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Api;

[Collection("Api database")]
public sealed class CommandLineTests(ApiApplicationFactory factory) : IClassFixture<ApiApplicationFactory>
{
    /// <remarks>Runs beside the fixture's backend, on the database the fixture emptied, as an operator would.</remarks>
    [Fact]
    public async Task AnOperatorCanListParkedDocumentsWithMartensCommandLine()
    {
        var connectionString = factory.Services.GetRequiredService<IConfiguration>().GetConnectionString("EventStore");

        var (exitCode, output) = await HostProgram.RunAsync(
            new Dictionary<string, string?> { ["ConnectionStrings__EventStore"] = connectionString }, "projections", "parked");

        Assert.Equal(
            new { ExitCode = 0, AnswersTheQuestion = true },
            new { ExitCode = exitCode, AnswersTheQuestion = output.Contains("Nothing is parked.", StringComparison.Ordinal) });
    }
}
