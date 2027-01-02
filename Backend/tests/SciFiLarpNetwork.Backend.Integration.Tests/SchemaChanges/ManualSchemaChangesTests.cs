using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using SciFiLarpNetwork.Backend.Application.Administration;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;
using SciFiLarpNetwork.Backend.Tests.Integration.Api.Fixtures;

namespace SciFiLarpNetwork.Backend.Tests.Integration.SchemaChanges;

/// <summary>The backend as in production: an operator applies the schema with one user, and it runs as another (SPEC-80).</summary>
[Collection("SchemaChanges database")]
public sealed class ManualSchemaChangesTests : IAsyncLifetime
{
    private const string EveryGrant =
        $"""
         DO $$ BEGIN EXECUTE format('GRANT ALL ON DATABASE %I TO {DatabaseUsers.Runtime}', current_database()); END $$;
         GRANT ALL ON SCHEMA public TO {DatabaseUsers.Runtime};
         GRANT ALL ON ALL TABLES IN SCHEMA public TO {DatabaseUsers.Runtime};
         """;

    private TwoUserDatabase database = null!;

    public async ValueTask InitializeAsync() => database = await TwoUserDatabase.CreateAsync();

    public ValueTask DisposeAsync() => database.DisposeAsync();

    [Fact]
    public async Task AnEmptyDatabaseStopsTheServerWithTheCommandToRun()
    {
        var (exitCode, output) = await HostProgram.RunAsync(Settings(database.RuntimeConnection));

        Assert.Equal(
            (1, true, false),
            (exitCode, output.Contains("run the command 'db-apply'", StringComparison.Ordinal),
                HostProgram.ShowsAStackTrace(output)));
    }

    [Fact]
    public async Task TheLogHoldsTheReasonOfAStoppedStart()
    {
        await using var host = new ProductionHost(database.RuntimeConnection);

        Record.Exception(() => host.Services);

        Assert.Single(host.LogMessages.Messages, message => message.Contains("run the command 'db-apply'", StringComparison.Ordinal));
    }

    /// <remarks>The maintenance user could create the schema, so only the mode keeps the server from doing it.</remarks>
    [Fact]
    public async Task StartingChangesNothingInAnEmptyDatabase()
    {
        await HostProgram.RunAsync(Settings(database.MaintenanceConnection));

        Assert.Empty(await database.SchemaObjectsAsync());
    }

    [Fact]
    public async Task AnOutdatedDatabaseStopsTheServer()
    {
        await MakeOutdatedAsync();

        var (exitCode, output) = await HostProgram.RunAsync(Settings(database.RuntimeConnection));

        Assert.Equal((1, true), (exitCode, output.Contains("run the command 'db-apply'", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task AnIndexOfTheOperatorStopsTheServerWithTheCommandThatShowsIt()
    {
        await TwoUserDatabase.ApplySchemaAsync(database.MaintenanceConnection);
        await DatabaseUsers.ExecuteAsync(
            database.MaintenanceConnection, "CREATE INDEX faster ON mt_doc_playerdocument (mt_last_modified)");
        await using var host = new ProductionHost(database.RuntimeConnection);

        Record.Exception(() => host.Services);

        Assert.Single(
            host.LogMessages.Messages,
            message => message.Contains("'db-assert' shows what differs", StringComparison.Ordinal));
    }

    [Fact]
    public async Task StartingLeavesAnOutdatedDatabaseAsItIs()
    {
        await MakeOutdatedAsync();

        await HostProgram.RunAsync(Settings(database.MaintenanceConnection));

        Assert.DoesNotContain(await database.SchemaObjectsAsync(), schemaObject => schemaObject.Name == "mt_doc_playerdocument");
    }

    [Theory]
    [InlineData("--bootstrap-admin")]
    [InlineData("--recover-admin")]
    public async Task AnAdministratorCommandStopsAtAnEmptyDatabase(string command)
    {
        var (exitCode, output) = await HostProgram.RunAsync(Settings(database.MaintenanceConnection), command);

        Assert.Equal(
            (1, true, 0),
            (exitCode, output.Contains("'db-apply'", StringComparison.Ordinal), (await database.SchemaObjectsAsync()).Count));
    }

    [Fact]
    public async Task TheServerWorksAsTheRuntimeUserAfterDbApplyAsTheMaintenanceUser()
    {
        var (exitCode, _) = await HostProgram.RunAsync(
            new Dictionary<string, string?> { ["ConnectionStrings__EventStoreMaintenance"] = database.MaintenanceConnection },
            "db-apply");
        await using var host = new ProductionHost(database.RuntimeConnection);

        var created = await CreateAdministratorAsync(host.Services);

        Assert.Equal((0, AdministratorOperationResult.Succeeded, true), (exitCode, created, await host.IsReadyAsync()));
    }

    [Theory]
    [InlineData("ALL ON ALL TABLES IN SCHEMA public")]
    [InlineData("INSERT ON ALL TABLES IN SCHEMA public")]
    [InlineData("UPDATE ON ALL TABLES IN SCHEMA public")]
    [InlineData("DELETE ON ALL TABLES IN SCHEMA public")]
    [InlineData("ALL ON ALL SEQUENCES IN SCHEMA public")]
    [InlineData("ALL ON ALL ROUTINES IN SCHEMA public")]
    [InlineData("USAGE ON SCHEMA public")]
    public async Task MissingRightsStopTheServerWithTheirOwnReason(string rights)
    {
        await TwoUserDatabase.ApplySchemaAsync(database.MaintenanceConnection);
        await DatabaseUsers.ExecuteAsync(
            database.MaintenanceConnection, $"REVOKE {rights} FROM PUBLIC, {DatabaseUsers.Runtime}");
        await using var host = new ProductionHost(database.RuntimeConnection);

        Record.Exception(() => host.Services);

        Assert.Single(
            host.LogMessages.Messages,
            message => message.Contains("lacks rights on the schema", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(DatabaseUsers.Maintenance, false)]
    [InlineData(null, true)]
    public async Task ApplyingAsAnotherUserThanTheOwnerWarns(string? user, bool warns)
    {
        var connection = user is null ? database.AdministratorConnection : database.MaintenanceConnection;

        var (exitCode, output) = await HostProgram.RunAsync(Settings(connection), "db-apply");

        Assert.True(
            exitCode == 0 && warns == output.Contains("belongs to another user", StringComparison.Ordinal),
            output[..Math.Min(output.Length, 2000)]);
    }

    [Theory]
    [InlineData("db-apply")]
    [InlineData("resources")]
    [InlineData("resources", "setup")]
    public async Task ApplyingAsTheRuntimeUserNamesTheMissingConnection(params string[] command)
    {
        var (exitCode, output) = await HostProgram.RunAsync(Settings(database.RuntimeConnection), command);

        Assert.True(
            exitCode == 1 && output.Contains("Set ConnectionStrings:EventStoreMaintenance", StringComparison.Ordinal) &&
            !output.Contains("CREATE TABLE", StringComparison.Ordinal) && !HostProgram.ShowsAStackTrace(output),
            output[..Math.Min(output.Length, 2000)]);
    }

    [Theory]
    [InlineData("db-assert")]
    [InlineData("db-list")]
    public async Task ASchemaCommandUsesTheMaintenanceUser(string command)
    {
        await TwoUserDatabase.ApplySchemaAsync(database.MaintenanceConnection);

        var (exitCode, output) = await HostProgram.RunAsync(new Dictionary<string, string?>
        {
            ["ConnectionStrings__EventStore"] = "Host=127.0.0.1;Port=1;Database=not_used",
            ["ConnectionStrings__EventStoreMaintenance"] = database.MaintenanceConnection
        }, command);

        Assert.True(exitCode == 0 && !output.Contains("not_used", StringComparison.Ordinal), output);
    }

    [Theory]
    [InlineData("CREATE TABLE another (id int)")]
    [InlineData("ALTER TABLE mt_events ADD COLUMN another int")]
    [InlineData("DROP TABLE mt_events CASCADE")]
    public async Task TheRuntimeUserMayNotChangeTheSchema(string statement)
    {
        await TwoUserDatabase.ApplySchemaAsync(database.MaintenanceConnection);

        var exception = await Assert.ThrowsAsync<PostgresException>(
            () => DatabaseUsers.ExecuteAsync(database.RuntimeConnection, statement));

        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, exception.SqlState);
    }

    [Fact]
    public async Task TheRuntimeUserCanUseATableOfALaterUpdate()
    {
        await TwoUserDatabase.ApplySchemaAsync(database.MaintenanceConnection);
        await TwoUserDatabase.ApplySchemaAsync(
            database.MaintenanceConnection, options => options.Schema.For<LaterDocument>().Identity(document => document.Name));

        var exception = await Record.ExceptionAsync(() => DatabaseUsers.ExecuteAsync(
            database.RuntimeConnection,
            "INSERT INTO mt_doc_manualschemachangestests_laterdocument (id, data) VALUES ('first', '{}')"));

        Assert.Null(exception);
    }

    /// <remarks>So it is on a server upgraded from PostgreSQL 14 or older.</remarks>
    [Fact]
    public async Task TheMaintenanceUserCanApplyTheSchemaWhenAnotherUserOwnsPublic()
    {
        await using var upgraded = await TwoUserDatabase.CreateWithOneUserAsync();
        await DatabaseUsers.ExecuteAsync(upgraded.AdministratorConnection, "ALTER SCHEMA public OWNER TO CURRENT_USER");
        await DatabaseUsers.GiveRightsAsync(upgraded.AdministratorConnection);

        var exception = await Record.ExceptionAsync(() => TwoUserDatabase.ApplySchemaAsync(upgraded.MaintenanceConnection));

        Assert.Null(exception);
    }

    [Theory]
    [InlineData(EveryGrant, "CREATE TABLE another (id int)")]
    [InlineData(EveryGrant, "CREATE SCHEMA another")]
    [InlineData(EveryGrant, "CREATE TEMPORARY TABLE another (id int)")]
    [InlineData(EveryGrant, "TRUNCATE mt_events CASCADE")]
    [InlineData("GRANT ALL ON ALL TABLES IN SCHEMA public TO PUBLIC", "TRUNCATE mt_events CASCADE")]
    [InlineData("ALTER SCHEMA public OWNER TO " + DatabaseUsers.Runtime, "CREATE TABLE another (id int)")]
    public async Task ARuntimeUserLosesTheRightsItHadBefore(string earlierRights, string statement)
    {
        await using var earlier = await TwoUserDatabase.CreateWithOneUserAsync();
        await TwoUserDatabase.ApplySchemaAsync(earlier.AdministratorConnection);
        await DatabaseUsers.ExecuteAsync(earlier.AdministratorConnection, earlierRights);
        await DatabaseUsers.GiveRightsAsync(earlier.AdministratorConnection);

        var exception = await Assert.ThrowsAsync<PostgresException>(
            () => DatabaseUsers.ExecuteAsync(earlier.RuntimeConnection, statement));

        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, exception.SqlState);
    }

    [Theory]
    [InlineData("", DatabaseUsers.Runtime)]
    [InlineData("IN SCHEMA public", DatabaseUsers.Runtime)]
    [InlineData("", "PUBLIC")]
    [InlineData("IN SCHEMA public", "PUBLIC")]
    public async Task ARuntimeUserLosesTheRightsItWouldGetOnLaterTables(string scope, string user)
    {
        await using var earlier = await TwoUserDatabase.CreateWithOneUserAsync();
        await DatabaseUsers.ExecuteAsync(
            earlier.AdministratorConnection,
            $"ALTER DEFAULT PRIVILEGES FOR ROLE {DatabaseUsers.Maintenance} {scope} GRANT ALL ON TABLES TO {user}");
        await DatabaseUsers.GiveRightsAsync(earlier.AdministratorConnection);
        await TwoUserDatabase.ApplySchemaAsync(earlier.MaintenanceConnection);

        var exception = await Assert.ThrowsAsync<PostgresException>(
            () => DatabaseUsers.ExecuteAsync(earlier.RuntimeConnection, "TRUNCATE mt_events CASCADE"));

        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, exception.SqlState);
    }

    [Fact]
    public async Task ADatabaseOfOneUserCanMoveToTwo()
    {
        await using var oneUser = await TwoUserDatabase.CreateWithOneUserAsync();
        await TwoUserDatabase.ApplySchemaAsync(oneUser.AdministratorConnection);

        await DatabaseUsers.GiveRightsAsync(oneUser.AdministratorConnection);

        await using var host = new ProductionHost(oneUser.RuntimeConnection);
        var isReady = await host.IsReadyAsync();
        var owners = (await oneUser.SchemaObjectsAsync()).Select(schemaObject => schemaObject.Owner).Distinct();
        Assert.Equal((true, DatabaseUsers.Maintenance), (isReady, string.Join(", ", owners)));
    }

    [Fact]
    public async Task TheServerWarnsAboutTheMaintenanceConnectionInItsConfiguration()
    {
        await TwoUserDatabase.ApplySchemaAsync(database.MaintenanceConnection);
        await using var host = new ProductionHost(
            database.RuntimeConnection, maintenanceConnection: database.MaintenanceConnection);

        _ = host.Services;

        Assert.Single(host.LogMessages.Messages, message => message.Contains("EventStoreMaintenance", StringComparison.Ordinal));
    }

    [Fact]
    public async Task TheMaintenanceUserCanRebuildProjections()
    {
        await CreateSchemaWithAnAdministratorAsync();
        await DatabaseUsers.ExecuteAsync(database.MaintenanceConnection, "DELETE FROM mt_doc_administratoraccountdocument");

        var (exitCode, output) = await RebuildAdministratorsAsync(database.MaintenanceConnection);

        Assert.True((exitCode, await CountAdministratorsAsync()) == (0, 1), output);
    }

    /// <summary>Rebuilding empties the tables of a projection first, a right the running backend does not have.</summary>
    [Theory]
    [InlineData("projections", "rebuild", "-p", "AdministratorAccountDocument")]
    [InlineData("marten", "--reset")]
    public async Task ACommandThatEmptiesTablesNamesTheUserItNeeds(params string[] command)
    {
        await TwoUserDatabase.ApplySchemaAsync(database.MaintenanceConnection);

        var (exitCode, output) = await HostProgram.RunAsync(Settings(database.RuntimeConnection), command);

        Assert.True(
            exitCode == 1 && output.Contains("needs the maintenance user", StringComparison.Ordinal) &&
            !HostProgram.ShowsAStackTrace(output),
            output);
    }

    private static Task<(int ExitCode, string Output)> RebuildAdministratorsAsync(string connectionString) =>
        HostProgram.RunAsync(Settings(connectionString), "projections", "rebuild", "-p", "AdministratorAccountDocument");

    private async Task<long> CountAdministratorsAsync()
    {
        await using var connection = new NpgsqlConnection(database.MaintenanceConnection);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var count = new NpgsqlCommand("SELECT count(*) FROM mt_doc_administratoraccountdocument", connection);
        return (long)(await count.ExecuteScalarAsync(TestContext.Current.CancellationToken))!;
    }

    private async Task CreateSchemaWithAnAdministratorAsync()
    {
        await TwoUserDatabase.ApplySchemaAsync(database.MaintenanceConnection);
        await using var services = TwoUserDatabase.Services(database.RuntimeConnection);
        await CreateAdministratorAsync(services);
    }

    private async Task MakeOutdatedAsync()
    {
        await TwoUserDatabase.ApplySchemaAsync(database.MaintenanceConnection);
        await DatabaseUsers.ExecuteAsync(database.MaintenanceConnection, "DROP TABLE mt_doc_playerdocument CASCADE");
    }

    private static async Task<AdministratorOperationResult> CreateAdministratorAsync(IServiceProvider services)
    {
        var provisioning = services.GetRequiredService<IAdministratorProvisioningService>();
        var credential = await provisioning.IssueBootstrapCredentialAsync(TestContext.Current.CancellationToken);
        return await provisioning.BootstrapAsync(
            credential, "local-admin", "local-admin-password-1", TestContext.Current.CancellationToken);
    }

    private static Dictionary<string, string?> Settings(string connectionString) =>
        new() { ["ConnectionStrings__EventStore"] = connectionString };

    private sealed record LaterDocument(string Name);
}
