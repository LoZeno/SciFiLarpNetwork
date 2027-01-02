namespace SciFiLarpNetwork.Backend.Tests.Integration.Api.Fixtures;

/// <summary>Runs the built backend as an operator does, because a test server never reaches the command line.</summary>
public static class HostProgram
{
    private static readonly BuiltProgram Program = new("Host", "SciFiLarpNetwork.Backend");

    public static Task<(int ExitCode, string Output)> RunAsync(
        IReadOnlyDictionary<string, string?> environment, params string[] arguments) =>
        Program.RunAsync(environment, string.Empty, arguments);
}
