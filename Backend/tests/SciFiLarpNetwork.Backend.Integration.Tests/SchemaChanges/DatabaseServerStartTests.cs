using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;
using SciFiLarpNetwork.Backend.Tests.Integration.Api.Fixtures;

namespace SciFiLarpNetwork.Backend.Tests.Integration.SchemaChanges;

/// <summary>What the backend does when PostgreSQL does not answer, or refuses it (SPEC-80).</summary>
[Collection("DatabaseServerStart database")]
public sealed class DatabaseServerStartTests : IAsyncLifetime
{
    private const string WrongPassword = "another-local-secret"; // NOSONAR S2068: a wrong password for a local throwaway test server

    private TwoUserDatabase database = null!;

    public async ValueTask InitializeAsync() => database = await TwoUserDatabase.CreateAsync();

    public ValueTask DisposeAsync() => database.DisposeAsync();

    [Fact]
    public async Task AServerStartedBeforePostgreSqlWorksOnceItAnswers()
    {
        await TwoUserDatabase.ApplySchemaAsync(database.MaintenanceConnection);
        await using var postgreSql = new LateDatabaseServer(database.RuntimeConnection);
        await using var host = new ProductionHost(postgreSql.ConnectionString);
        var isReady = Task.Run(host.IsReadyAsync, TestContext.Current.CancellationToken);
        await WaitUntilAsync(() => host.LogMessages.Messages.Any(message =>
            message.Contains("(ConnectionRefused)", StringComparison.Ordinal) &&
            message.Contains("Trying again", StringComparison.Ordinal)));

        postgreSql.Start();

        Assert.True(await isReady);
    }

    [Theory]
    [InlineData("Production", "Manual")]
    [InlineData("Production", "Automatic")]
    [InlineData("Development", "Automatic")]
    public async Task AWrongPasswordStopsTheServerAtOnce(string environment, string schemaChanges)
    {
        var (exitCode, output) = await HostProgram.RunAsync(
            Settings(WithWrongPassword(database.RuntimeConnection), environment, schemaChanges));

        Assert.Equal(
            (1, true, false),
            (exitCode, output.Contains("refused the user or the password", StringComparison.Ordinal),
                output.Contains("Trying again", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task ASchemaChangeThatTakesTooLongStopsTheServerAtOnce()
    {
        await TwoUserDatabase.ApplySchemaAsync(database.MaintenanceConnection);
        await DatabaseUsers.ExecuteAsync(database.MaintenanceConnection, "ALTER TABLE mt_streams DROP COLUMN is_archived CASCADE");
        await using var otherProgram = new NpgsqlConnection(database.MaintenanceConnection);
        await otherProgram.OpenAsync(TestContext.Current.CancellationToken);
        await using var transaction = await otherProgram.BeginTransactionAsync(TestContext.Current.CancellationToken);
        await using var use = new NpgsqlCommand("LOCK TABLE mt_streams IN ROW EXCLUSIVE MODE", otherProgram, transaction);
        await use.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);

        var (exitCode, output) = await HostProgram.RunAsync(
            Settings(database.MaintenanceConnection + ";Command Timeout=1", schemaChanges: "Automatic"));

        Assert.True(
            exitCode == 1 && output.Contains("took too long", StringComparison.Ordinal) &&
            !output.Contains("Trying again", StringComparison.Ordinal),
            output);
    }

    [Fact]
    public async Task StoppingDuringTheSchemaCheckIsNotAnError()
    {
        await TwoUserDatabase.ApplySchemaAsync(database.MaintenanceConnection);
        await using var services = TwoUserDatabase.Services(database.RuntimeConnection);
        var schema = services.GetRequiredService<IEventStoreSchema>();
        // The first connection also loads the types of the database, which the lock below would stop before the check starts.
        await schema.PrepareAsync(TestContext.Current.CancellationToken);
        await using var otherProgram = new NpgsqlConnection(database.AdministratorConnection);
        await otherProgram.OpenAsync(TestContext.Current.CancellationToken);
        await using var transaction = await otherProgram.BeginTransactionAsync(TestContext.Current.CancellationToken);
        await using var block = new NpgsqlCommand("LOCK TABLE pg_constraint IN ACCESS EXCLUSIVE MODE", otherProgram, transaction);
        await block.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
        using var stopping = new CancellationTokenSource();
        var check = schema.PrepareAsync(stopping.Token);
        await WaitUntilTheCheckIsBlockedAsync(otherProgram, transaction);

        await stopping.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => check);
    }

    [Fact]
    public async Task AMissingDatabaseStopsTheServerAtOnce()
    {
        var missing = new NpgsqlConnectionStringBuilder(database.RuntimeConnection) { Database = "scifilarp_missing" };

        var (exitCode, output) = await HostProgram.RunAsync(Settings(missing.ConnectionString));

        Assert.Equal(
            (1, true),
            (exitCode, output.Contains("The database named in the connection string does not exist.", StringComparison.Ordinal)));
    }

    [Theory]
    [InlineData("Host=127.0.0.1;Password=a;b", null, "", "cannot be read")]
    [InlineData("Host=127.0.0.1;Password=a;b", null, "db-apply", "cannot be read")]
    [InlineData("Host=127.0.0.1;Password=a;b", null, "--bootstrap-admin", "cannot be read")]
    [InlineData("Host=127.0.0.1", "Sometimes", "", "must be Automatic or Manual")]
    [InlineData("", null, "", "ConnectionStrings:EventStore is empty")]
    [InlineData("Database=scifilarp", null, "", "names no host")]
    public async Task AWrongSettingStopsTheServerWithOnlyItsMessage(
        string connectionString, string? schemaChanges, string command, string expectedMessage)
    {
        var (exitCode, output) = await HostProgram.RunAsync(
            Settings(connectionString, schemaChanges: schemaChanges), command.Length == 0 ? [] : [command]);

        Assert.True(
            exitCode == 1 && output.Contains(expectedMessage, StringComparison.Ordinal) &&
            !HostProgram.ShowsAStackTrace(output),
            output);
    }

    [Theory]
    [InlineData("SELECT 1", "Automatic", "")]
    [InlineData("SELECT 1", "Automatic", "--bootstrap-admin")]
    [InlineData("REVOKE CONNECT ON DATABASE {0} FROM " + DatabaseUsers.Runtime, "Manual", "")]
    public async Task AUserWithoutTheNeededRightsStopsTheServerWithOnlyAMessage(
        string earlierChange, string schemaChanges, string command)
    {
        var name = new NpgsqlConnectionStringBuilder(database.AdministratorConnection).Database;
        await DatabaseUsers.ExecuteAsync(
            database.AdministratorConnection, earlierChange.Replace("{0}", name, StringComparison.Ordinal));

        var (exitCode, output) = await HostProgram.RunAsync(
            Settings(database.RuntimeConnection, schemaChanges: schemaChanges), command.Length == 0 ? [] : [command]);

        Assert.True(
            exitCode == 1 && output.Contains("does not have the rights", StringComparison.Ordinal) &&
            !HostProgram.ShowsAStackTrace(output),
            output);
    }

    [Theory]
    [InlineData("")]
    [InlineData("--bootstrap-admin")]
    [InlineData("db-apply")]
    public async Task AMissingPasswordStopsTheServerWithOnlyAMessage(string command)
    {
        var withoutPassword = new NpgsqlConnectionStringBuilder(database.RuntimeConnection) { Password = null };

        var (exitCode, output) = await HostProgram.RunAsync(
            Settings(withoutPassword.ConnectionString), command.Length == 0 ? [] : [command]);

        Assert.True(
            exitCode == 1 && output.Contains("holds a user and a password", StringComparison.Ordinal) &&
            !HostProgram.ShowsAStackTrace(output),
            output);
    }

    [Fact]
    public async Task AUserWhoMayNotLogInStopsTheServerWithItsOwnMessage()
    {
        const string user = "scifilarp_tests_no_login";
        await DatabaseUsers.ExecuteAsync(
            database.AdministratorConnection,
            $"DROP ROLE IF EXISTS {user}; CREATE ROLE {user} NOLOGIN PASSWORD '{DatabaseUsers.Password}'");

        var (exitCode, output) = await HostProgram.RunAsync(
            Settings(DatabaseUsers.ConnectAs(user, database.AdministratorConnection)));

        Assert.True(
            exitCode == 1 && output.Contains("does not accept this connection (28000)", StringComparison.Ordinal) &&
            !output.Contains("password", StringComparison.Ordinal),
            output);
    }

    [Fact]
    public async Task AServerWaitsForAFreeConnection()
    {
        const string user = "scifilarp_tests_no_connection";
        await TwoUserDatabase.ApplySchemaAsync(database.MaintenanceConnection);
        await DatabaseUsers.ExecuteAsync(
            database.AdministratorConnection,
            $"""
             DROP ROLE IF EXISTS {user};
             CREATE ROLE {user} LOGIN PASSWORD '{DatabaseUsers.Password}' CONNECTION LIMIT 0 IN ROLE {DatabaseUsers.Runtime};
             """);
        await using var host = new ProductionHost(DatabaseUsers.ConnectAs(user, database.AdministratorConnection));
        var isReady = Task.Run(host.IsReadyAsync, TestContext.Current.CancellationToken);
        await WaitUntilAsync(() => host.LogMessages.Messages.Any(message =>
            message.Contains("no free connection for this user (53300). Trying again", StringComparison.Ordinal)));

        await DatabaseUsers.ExecuteAsync(database.AdministratorConnection, $"ALTER ROLE {user} CONNECTION LIMIT -1");

        Assert.True(await isReady);
    }

    [Fact]
    public async Task ADevelopmentServerDoesNotWaitForPostgreSql()
    {
        var (exitCode, output) = await HostProgram.RunAsync(Settings(Unreachable(database.RuntimeConnection), "Development"));

        Assert.Equal((1, true), (exitCode, output.Contains("Check that PostgreSQL is running", StringComparison.Ordinal)));
    }

    [Theory]
    [InlineData("db-assert")]
    [InlineData("db-patch", "changes.sql")]
    [InlineData("resources", "check")]
    [InlineData("projections", "rebuild")]
    [InlineData("marten", "--advance")]
    [InlineData("event-query")]
    public async Task ACommandThatCannotReachTheServerShowsOnlyAMessage(params string[] command)
    {
        var (exitCode, output) = await HostProgram.RunAsync(Settings(Unreachable(database.MaintenanceConnection)), command);

        Assert.True(
            exitCode == 1 && output.Contains("Check that PostgreSQL is running", StringComparison.Ordinal) &&
            !HostProgram.ShowsAStackTrace(output),
            output);
    }

    [Fact]
    public async Task ACommandWithAWrongPasswordShowsOnlyAMessage()
    {
        var (exitCode, output) = await HostProgram.RunAsync(
            Settings(WithWrongPassword(database.MaintenanceConnection)), "db-assert");

        Assert.True(
            exitCode == 1 && output.Contains("refused the user or the password", StringComparison.Ordinal) &&
            !HostProgram.ShowsAStackTrace(output),
            output);
    }

    [Fact]
    public async Task AnAdministratorCommandDoesNotWaitForPostgreSql()
    {
        var (exitCode, output) = await HostProgram.RunAsync(
            Settings(Unreachable(database.RuntimeConnection)), "--bootstrap-admin");

        Assert.Equal((1, true), (exitCode, output.Contains("Check that PostgreSQL is running", StringComparison.Ordinal)));
    }

    [Theory]
    [InlineData("wrong password", "")]
    [InlineData("wrong password", "--bootstrap-admin")]
    [InlineData("wrong password", "db-apply")]
    [InlineData("unreachable", "db-apply")]
    [InlineData("unreachable", "--bootstrap-admin")]
    [InlineData("empty database", "")]
    [InlineData("empty database", "db-assert")]
    [InlineData("empty database", "db-apply")]
    [InlineData("empty database", "describe")]
    [InlineData("unknown option", "")]
    public async Task NoOutputShowsAPasswordOrAConnectionString(string problem, string command)
    {
        var connectionString = problem switch
        {
            "wrong password" => WithWrongPassword(database.MaintenanceConnection),
            "unreachable" => Unreachable(database.MaintenanceConnection),
            "unknown option" => database.MaintenanceConnection + ";Colour=blue",
            _ => database.MaintenanceConnection
        };

        var (_, output) = await HostProgram.RunAsync(
            Settings(connectionString), command.Length == 0 ? [] : [command]);

        Assert.DoesNotContain(
            [DatabaseUsers.Password, WrongPassword, "Password="],
            secret => output.Contains(secret, StringComparison.OrdinalIgnoreCase));
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var waited = Stopwatch.StartNew();
        while (!condition())
        {
            Assert.True(waited.Elapsed < TimeSpan.FromSeconds(30), "The server never said that it waits.");
            await Task.Delay(50, TestContext.Current.CancellationToken);
        }
    }

    private static async Task WaitUntilTheCheckIsBlockedAsync(NpgsqlConnection connection, NpgsqlTransaction transaction)
    {
        await using var isBlocked = new NpgsqlCommand(
            "SELECT EXISTS (SELECT FROM pg_locks WHERE relation = 'pg_constraint'::regclass AND NOT granted)", connection, transaction);
        var waited = Stopwatch.StartNew();
        while (await isBlocked.ExecuteScalarAsync(TestContext.Current.CancellationToken) is not true)
        {
            Assert.True(waited.Elapsed < TimeSpan.FromSeconds(20), "The schema check never read the locked table.");
            await Task.Delay(50, TestContext.Current.CancellationToken);
        }
    }

    private static string WithWrongPassword(string connectionString) =>
        new NpgsqlConnectionStringBuilder(connectionString) { Password = WrongPassword }.ConnectionString;

    private static string Unreachable(string connectionString) => new NpgsqlConnectionStringBuilder(connectionString)
    {
        Host = "127.0.0.1",
        Port = LateDatabaseServer.UnusedPort()
    }.ConnectionString;

    private static Dictionary<string, string?> Settings(
        string connectionString, string environment = "Production", string? schemaChanges = null) => new()
        {
            ["ConnectionStrings__EventStore"] = connectionString,
            ["DOTNET_ENVIRONMENT"] = environment,
            ["EventStore__SchemaChanges"] = schemaChanges
        };
}
