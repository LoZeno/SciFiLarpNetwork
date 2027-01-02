using System.Diagnostics;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Api.Fixtures;

/// <summary>Runs a built program as an operator does, from its own output folder.</summary>
/// <param name="project">The folder of the program's project.</param>
/// <param name="name">The name of the program.</param>
internal sealed class BuiltProgram(string project, string name)
{
    /// <summary>What CI or the shell of a developer may set, which would change or hide what a test checks.</summary>
    private static readonly string[] InheritedSettings =
    [
        "ConnectionStrings__EventStore",
        "ConnectionStrings__EventStoreMaintenance",
        "EventStore__SchemaChanges",
        "SCIFILARP_MAINTENANCE_PASSWORD",
        "PGPASSWORD",
        "DOTNET_ENVIRONMENT",
        "ASPNETCORE_ENVIRONMENT"
    ];

    private static readonly string[] SignsOfAStackTrace = ["Unhandled exception", "Hosting failed to start", "   at "];

    /// <summary>Whether the output holds more than messages: a crash, or an error the host logged with its stack trace.</summary>
    public static bool ShowsAStackTrace(string output) =>
        SignsOfAStackTrace.Any(text => output.Contains(text, StringComparison.Ordinal));

    /// <remarks>The copy of the backend beside the tests is not the one an operator gets: it shares their libraries.</remarks>
    private string Folder()
    {
        var testOutput = new DirectoryInfo(AppContext.BaseDirectory);
        return Path.GetFullPath(Path.Combine(
            testOutput.FullName, "..", "..", "..", "..", "..", "src", project, "bin", testOutput.Parent!.Name, testOutput.Name));
    }

    private string FileName() => Path.Combine(Folder(), OperatingSystem.IsWindows() ? $"{name}.exe" : name);

    /// <summary>Runs the program until it ends, without a console to type in and with only the given settings.</summary>
    public async Task<(int ExitCode, string Output)> RunAsync(
        IReadOnlyDictionary<string, string?> environment, string input, params string[] arguments)
    {
        var start = new ProcessStartInfo(FileName(), arguments)
        {
            WorkingDirectory = Folder(),
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        foreach (var setting in InheritedSettings)
        {
            start.Environment.Remove(setting);
        }

        foreach (var (setting, value) in environment)
        {
            start.Environment[setting] = value;
        }

        using var process = Process.Start(start)!;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(60));
        try
        {
            var output = process.StandardOutput.ReadToEndAsync(timeout.Token);
            var errors = process.StandardError.ReadToEndAsync(timeout.Token);
            await GiveInputAsync(process, input);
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

    private static async Task GiveInputAsync(Process process, string input)
    {
        try
        {
            await process.StandardInput.WriteLineAsync(input);
            process.StandardInput.Close();
        }
        catch (IOException)
        {
            // The program ended without reading its input.
        }
    }
}
