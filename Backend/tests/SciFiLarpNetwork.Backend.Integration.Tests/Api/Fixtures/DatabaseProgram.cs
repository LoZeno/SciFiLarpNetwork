namespace SciFiLarpNetwork.Backend.Tests.Integration.Api.Fixtures;

/// <summary>Runs the built database program as an operator does (SPEC-80).</summary>
public static class DatabaseProgram
{
    private static readonly BuiltProgram Program = new("Database", "SciFiLarpNetwork.Database");

    /// <param name="maintenanceConnection">The one connection string the program uses.</param>
    public static Task<(int ExitCode, string Output)> RunAsync(string maintenanceConnection, params string[] arguments) =>
        RunAsync(
            new Dictionary<string, string?> { ["ConnectionStrings__EventStoreMaintenance"] = maintenanceConnection },
            string.Empty,
            arguments);

    /// <param name="input">What a script gives the program to read.</param>
    public static Task<(int ExitCode, string Output)> RunAsync(
        IReadOnlyDictionary<string, string?> environment, string input, params string[] arguments) =>
        Program.RunAsync(environment, input, arguments);
}
