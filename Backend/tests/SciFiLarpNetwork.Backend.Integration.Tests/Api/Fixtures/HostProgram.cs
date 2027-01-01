using System.Diagnostics;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Api.Fixtures;

/// <summary>Runs the built host as an operator does, because a test server never reaches the command line.</summary>
public static class HostProgram
{
    /// <summary>
    /// The host's own output folder. The copy beside the tests cannot run Marten's commands: they scan every assembly in
    /// the folder, and the test assemblies need libraries the host does not load.
    /// </summary>
    private static string Folder()
    {
        var testOutput = new DirectoryInfo(AppContext.BaseDirectory);
        return Path.GetFullPath(Path.Combine(
            testOutput.FullName, "..", "..", "..", "..", "..", "src", "Host", "bin", testOutput.Parent!.Name, testOutput.Name));
    }

    private static string FileName() =>
        Path.Combine(Folder(), OperatingSystem.IsWindows() ? "SciFiLarpNetwork.Backend.exe" : "SciFiLarpNetwork.Backend");

    /// <summary>Runs the program until it ends, without a console to type in and with only the given settings.</summary>
    public static async Task<(int ExitCode, string Output)> RunAsync(
        IReadOnlyDictionary<string, string?> environment, params string[] arguments)
    {
        var start = new ProcessStartInfo(FileName(), arguments)
        {
            WorkingDirectory = Folder(),
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        // CI sets the connection string of the test database, which would hide a missing setting.
        start.Environment.Remove("ConnectionStrings__EventStore");
        foreach (var (name, value) in environment)
        {
            start.Environment[name] = value;
        }

        using var process = Process.Start(start)!;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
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
