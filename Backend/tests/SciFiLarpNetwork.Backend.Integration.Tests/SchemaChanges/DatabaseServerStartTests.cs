using System.Diagnostics;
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
            (true, true, false),
            (exitCode != 0, output.Contains("refused the user or the password", StringComparison.Ordinal),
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
            exitCode != 0 && output.Contains("took too long", StringComparison.Ordinal) &&
            !output.Contains("Trying again", StringComparison.Ordinal),
            output);
    }

    [Fact]
    public async Task AMissingDatabaseStopsTheServerAtOnce()
    {
        await using var host = new ProductionHost(
            new NpgsqlConnectionStringBuilder(database.RuntimeConnection) { Database = "scifilarp_missing" }.ConnectionString);

        var exception = Assert.Throws<EventStoreStartException>(() => host.Services);

        Assert.Equal("The database named in the connection string does not exist.", exception.Message);
    }

    [Fact]
    public async Task ADevelopmentServerDoesNotWaitForPostgreSql()
    {
        await using var host = new ProductionHost(Unreachable(database.RuntimeConnection), "Development");

        var exception = Assert.Throws<EventStoreStartException>(() => host.Services);

        Assert.True(exception.ServerIsUnavailable);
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
