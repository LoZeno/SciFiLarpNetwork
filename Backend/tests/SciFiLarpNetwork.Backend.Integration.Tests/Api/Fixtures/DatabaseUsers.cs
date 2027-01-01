using System.Text.RegularExpressions;
using Npgsql;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Api.Fixtures;

/// <summary>
/// The two PostgreSQL users of a production database, with the rights that <c>deployment/Database/database-rights.sql</c>
/// gives them. The tests run that very file, so a right it lacks fails a test.
/// </summary>
public static partial class DatabaseUsers
{
    public const string Maintenance = "scifilarp_tests_maintenance";
    public const string Runtime = "scifilarp_tests_runtime";

    /// <summary>A password that no message may show, so it must not look like any other text.</summary>
    public const string Password = "local-test-secret"; // NOSONAR S2068: users of a local throwaway test server

    private static readonly Lazy<Task> Created = new(CreateAsync);

    /// <summary>The connection string of one of the two users.</summary>
    public static string ConnectAs(string user, string connectionString) =>
        new NpgsqlConnectionStringBuilder(connectionString) { Username = user, Password = Password }.ConnectionString;

    /// <summary>Gives the database to the maintenance user, and the runtime user its rights in it.</summary>
    public static async Task GiveRightsAsync(string administratorConnectionString)
    {
        await Created.Value;
        var script = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "database-rights.sql"));
        var values = new Dictionary<string, string>
        {
            ["database"] = new NpgsqlConnectionStringBuilder(administratorConnectionString).Database!,
            ["maintenance_user"] = Maintenance,
            ["runtime_user"] = Runtime
        };
        await ExecuteAsync(administratorConnectionString, PsqlVariable().Replace(script, variable =>
            variable.Groups["quote"].Value + values[variable.Groups["name"].Value] + variable.Groups["quote"].Value));
    }

    public static async Task ExecuteAsync(string connectionString, string sql)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection); // NOSONAR S2077: fixed statements of the tests
        await command.ExecuteNonQueryAsync();
    }

    private static Task CreateAsync() => ExecuteAsync(
        TestDatabase.BaseConnectionString,
        string.Join('\n', new[] { Maintenance, Runtime }.Select(user =>
            $"""
             DO $$ BEGIN CREATE ROLE {user} LOGIN; EXCEPTION WHEN duplicate_object OR unique_violation THEN NULL; END $$;
             ALTER ROLE {user} PASSWORD '{Password}';
             """)));

    /// <summary>A variable of psql, which writes its value as a quoted name or as a quoted text.</summary>
    [GeneratedRegex("""(?<!:):(?<quote>["'])(?<name>\w+)\k<quote>""")]
    private static partial Regex PsqlVariable();
}
