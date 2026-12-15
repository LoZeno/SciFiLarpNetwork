using System.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Tests.Integration.Api.Fixtures;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Api;

/// <summary>Runs the built host as an operator does, because a test server never reaches the command line.</summary>
[Collection("Api database")]
public sealed class CommandLineTests(ApiApplicationFactory factory) : IClassFixture<ApiApplicationFactory>
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task AnOperatorCanListParkedDocumentsWithMartensCommandLine()
    {
        var (exitCode, output) = await RunHostAsync("projections", "parked");

        Assert.Equal(
            new { ExitCode = 0, AnswersTheQuestion = true },
            new { ExitCode = exitCode, AnswersTheQuestion = output.Contains("Nothing is parked.", StringComparison.Ordinal) });
    }

    /// <summary>
    /// The host's own output folder. The copy beside the tests cannot run Marten's commands: they scan every assembly in
    /// the folder, and the test assemblies need libraries the host does not load.
    /// </summary>
    private static string HostFolder()
    {
        var testOutput = new DirectoryInfo(AppContext.BaseDirectory);
        return Path.GetFullPath(Path.Combine(
            testOutput.FullName, "..", "..", "..", "..", "..", "src", "Host", "bin", testOutput.Parent!.Name, testOutput.Name));
    }

    private static string HostProgram() =>
        Path.Combine(HostFolder(), OperatingSystem.IsWindows() ? "SciFiLarpNetwork.Backend.exe" : "SciFiLarpNetwork.Backend");

    /// <summary>Runs beside the fixture's backend, on the database the fixture emptied, as an operator would.</summary>
    private async Task<(int ExitCode, string Output)> RunHostAsync(params string[] arguments)
    {
        var start = new ProcessStartInfo(HostProgram(), arguments)
        {
            WorkingDirectory = HostFolder(),
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        start.Environment["ConnectionStrings__EventStore"] =
            factory.Services.GetRequiredService<IConfiguration>().GetConnectionString("EventStore");
        using var process = Process.Start(start)!;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Token);
        timeout.CancelAfter(TimeSpan.FromSeconds(60));
        try
        {
            var output = process.StandardOutput.ReadToEndAsync(timeout.Token);
            var errors = process.StandardError.ReadToEndAsync(timeout.Token);
            await process.WaitForExitAsync(timeout.Token);
            return (process.ExitCode, await output + await errors);
        }
        finally
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }
    }
}
