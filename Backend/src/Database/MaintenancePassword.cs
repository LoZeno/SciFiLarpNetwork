using SciFiLarpNetwork.Backend.Infrastructure;

namespace SciFiLarpNetwork.Backend.Database;

internal static class MaintenancePassword
{
    /// <summary>The variable that prepare-database.sql reads too.</summary>
    private const string Variable = "SCIFILARP_MAINTENANCE_PASSWORD";

    /// <returns>An empty text when nobody gives one; the server then decides whether it needs it.</returns>
    public static string Read()
    {
        if (Environment.GetEnvironmentVariable(Variable) is { Length: > 0 } password)
        {
            return password;
        }

        return Console.IsInputRedirected
            ? Console.ReadLine() ?? string.Empty
            : OperatorConsole.ReadPassword("Password of the maintenance user: ");
    }
}
