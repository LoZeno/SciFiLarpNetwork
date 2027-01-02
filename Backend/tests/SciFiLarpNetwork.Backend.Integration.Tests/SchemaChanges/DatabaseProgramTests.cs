using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using SciFiLarpNetwork.Backend.Application.Administration;
using SciFiLarpNetwork.Backend.Tests.Integration.Api.Fixtures;

namespace SciFiLarpNetwork.Backend.Tests.Integration.SchemaChanges;

/// <summary>The program an operator changes the database with (SPEC-80).</summary>
[Collection("DatabaseProgram database")]
public sealed class DatabaseProgramTests : IAsyncLifetime
{
    private const string WrongPassword = "another-local-secret"; // NOSONAR S2068: a wrong password for a local throwaway test server
    private const string Administrators = "AdministratorAccountDocument";

    private TwoUserDatabase database = null!;

    public async ValueTask InitializeAsync() => database = await TwoUserDatabase.CreateAsync();

    public ValueTask DisposeAsync() => database.DisposeAsync();

    [Fact]
    public async Task TheBackendWorksAsTheRuntimeUserAfterApply()
    {
        var (exitCode, output) = await DatabaseProgram.RunAsync(database.MaintenanceConnection, "apply");
        Assert.True(exitCode == 0, output);

        await using var host = new ProductionHost(database.RuntimeConnection);
        Assert.Equal((AdministratorOperationResult.Succeeded, true), (await CreateAdministratorAsync(host.Services), await host.IsReadyAsync()));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ApplyWarnsWhenItsUserIsNotTheOwner(bool isAnotherUser)
    {
        var connection = isAnotherUser ? database.AdministratorConnection : database.MaintenanceConnection;

        var (exitCode, output) = await DatabaseProgram.RunAsync(connection, "apply");

        Assert.True(
            exitCode == 0 && isAnotherUser == output.Contains("belongs to another user", StringComparison.Ordinal), output);
    }

    [Fact]
    public async Task ApplyAsTheRuntimeUserChangesNothingAndNamesTheUserItNeeds()
    {
        var (exitCode, output) = await DatabaseProgram.RunAsync(database.RuntimeConnection, "apply");

        AssertStoppedWith("Use the maintenance user in ConnectionStrings:EventStoreMaintenance", exitCode, output);
    }

    [Fact]
    public async Task CheckSucceedsWhenTheSchemaIsUpToDate()
    {
        await TwoUserDatabase.ApplySchemaAsync(database.MaintenanceConnection);

        var (exitCode, output) = await DatabaseProgram.RunAsync(database.MaintenanceConnection, "check");

        Assert.Equal((0, "The database schema is up to date."), (exitCode, output.Trim()));
    }

    [Fact]
    public async Task CheckShowsWhatDiffers()
    {
        await TwoUserDatabase.ApplySchemaAsync(database.MaintenanceConnection);
        await DatabaseUsers.ExecuteAsync(database.MaintenanceConnection, "DROP TABLE mt_doc_playerdocument CASCADE");

        var (exitCode, output) = await DatabaseProgram.RunAsync(database.MaintenanceConnection, "check");

        AssertStoppedWith("mt_doc_playerdocument", exitCode, output);
    }

    [Fact]
    public async Task CheckChangesNothing()
    {
        await DatabaseProgram.RunAsync(database.MaintenanceConnection, "check");

        Assert.Empty(await database.SchemaObjectsAsync());
    }

    [Theory]
    [InlineData(Administrators)]
    [InlineData("--all")]
    public async Task RebuildBringsBackADeletedReadModel(string projection)
    {
        await CreateSchemaWithAnAdministratorAsync();
        await DatabaseUsers.ExecuteAsync(database.MaintenanceConnection, "DELETE FROM mt_doc_administratoraccountdocument");

        var (exitCode, output) = await DatabaseProgram.RunAsync(database.MaintenanceConnection, "rebuild", projection);

        Assert.True((exitCode, await CountAdministratorsAsync()) == (0, 1), output);
    }

    [Fact]
    public async Task RebuildAsTheRuntimeUserNamesTheUserItNeeds()
    {
        await TwoUserDatabase.ApplySchemaAsync(database.MaintenanceConnection);

        var (exitCode, output) = await DatabaseProgram.RunAsync(database.RuntimeConnection, "rebuild", Administrators);

        AssertStoppedWith("Use the maintenance user in ConnectionStrings:EventStoreMaintenance", exitCode, output);
    }

    [Fact]
    public async Task RebuildRefusesAnUnknownNameBeforeItChangesAnything()
    {
        await CreateSchemaWithAnAdministratorAsync();
        await DatabaseUsers.ExecuteAsync(database.MaintenanceConnection, "DELETE FROM mt_doc_administratoraccountdocument");

        var (exitCode, output) = await DatabaseProgram.RunAsync(
            database.MaintenanceConnection, "rebuild", Administrators, "Misspelt");

        AssertStoppedWith("There is no projection named Misspelt", exitCode, output);
        Assert.Equal(0, await CountAdministratorsAsync());
    }

    [Fact]
    public async Task ARebuildThatFailsNamesItsProjection()
    {
        await CreateSchemaWithAnAdministratorAsync();
        await DatabaseUsers.ExecuteAsync(database.MaintenanceConnection, "UPDATE mt_events SET data = '[]'");

        var (exitCode, output) = await DatabaseProgram.RunAsync(database.MaintenanceConnection, "rebuild", Administrators);

        AssertStoppedWith($"Rebuilding {Administrators} failed", exitCode, output);
    }

    [Fact]
    public async Task ARebuildThatFailsNamesTheProjectionsItDidNotReach()
    {
        await CreateSchemaWithAnAdministratorAsync();
        await DatabaseUsers.ExecuteAsync(database.MaintenanceConnection, "UPDATE mt_events SET data = '[]'");

        var (exitCode, output) = await DatabaseProgram.RunAsync(
            database.MaintenanceConnection, "rebuild", Administrators, "PlayerDocument", "SkillDocument");

        AssertStoppedWith("Not rebuilt yet, so rebuild them too: PlayerDocument, SkillDocument.", exitCode, output);
    }

    [Theory]
    [InlineData("rebuild", Administrators)]
    [InlineData("parked")]
    public async Task ACommandThatNeedsTheSchemaNamesApplyWithoutIt(params string[] command)
    {
        var (exitCode, output) = await DatabaseProgram.RunAsync(database.MaintenanceConnection, command);

        AssertStoppedWith("run the command 'SciFiLarpNetwork.Database apply'", exitCode, output);
    }

    [Theory]
    [InlineData]
    [InlineData("parked", "--bogus")]
    [InlineData("parked", "--help")]
    [InlineData("parked", "rebuild")]
    [InlineData("parked", "--projection")]
    [InlineData("parked", "--projection", "--replay")]
    [InlineData("parked", "--wait", "soon")]
    [InlineData("help")]
    [InlineData("describe")]
    [InlineData("db-apply")]
    [InlineData("marten", "--reset")]
    [InlineData("resources", "teardown")]
    [InlineData("projections", "rebuild")]
    [InlineData("apply", "now")]
    [InlineData("rebuild")]
    [InlineData("rebuild", Administrators, "--all")]
    public async Task AnythingElseShowsTheCommands(params string[] arguments)
    {
        var (exitCode, output) = await DatabaseProgram.RunAsync(database.MaintenanceConnection, arguments);

        AssertStoppedWith("Usage: SciFiLarpNetwork.Database <command>", exitCode, output);
    }

    [Theory]
    [InlineData("check")]
    [InlineData("apply")]
    [InlineData("rebuild", Administrators)]
    [InlineData("parked")]
    public async Task ACommandThatCannotReachTheServerShowsOnlyAMessage(params string[] command)
    {
        var unreachable = new NpgsqlConnectionStringBuilder(database.MaintenanceConnection)
        {
            Host = "127.0.0.1",
            Port = LateDatabaseServer.UnusedPort()
        };

        var (exitCode, output) = await DatabaseProgram.RunAsync(unreachable.ConnectionString, command);

        AssertStoppedWith("Check that PostgreSQL is running", exitCode, output);
    }

    [Theory]
    [InlineData("", "ConnectionStrings:EventStoreMaintenance is empty")]
    [InlineData("Host=127.0.0.1;Password=a;b", "cannot be read")]
    [InlineData("Database=scifilarp", "names no host")]
    public async Task AWrongConnectionStringShowsOnlyAMessage(string connectionString, string expectedMessage)
    {
        var (exitCode, output) = await DatabaseProgram.RunAsync(connectionString, "check");

        AssertStoppedWith(expectedMessage, exitCode, output);
    }

    [Fact]
    public async Task AWrongPasswordShowsOnlyAMessage()
    {
        var connection = new NpgsqlConnectionStringBuilder(database.MaintenanceConnection) { Password = WrongPassword };

        var (exitCode, output) = await DatabaseProgram.RunAsync(connection.ConnectionString, "check");

        AssertStoppedWith("refused the user or the password", exitCode, output);
    }

    [Theory]
    [InlineData(DatabaseUsers.Password, "", true)]
    [InlineData(null, DatabaseUsers.Password, true)]
    [InlineData(DatabaseUsers.Password, WrongPassword, true)]
    [InlineData(null, "", false)]
    public async Task ThePasswordComesFromTheVariableOrElseFromTheInput(string? variable, string input, bool connects)
    {
        await TwoUserDatabase.ApplySchemaAsync(database.MaintenanceConnection);
        var withoutPassword = new NpgsqlConnectionStringBuilder(database.MaintenanceConnection) { Password = null };

        var (exitCode, output) = await DatabaseProgram.RunAsync(
            new Dictionary<string, string?>
            {
                ["ConnectionStrings__EventStoreMaintenance"] = withoutPassword.ConnectionString,
                ["SCIFILARP_MAINTENANCE_PASSWORD"] = variable
            },
            input,
            "check");

        Assert.True(connects == (exitCode == 0) && !BuiltProgram.ShowsAStackTrace(output), output);
    }

    [Fact]
    public async Task TheConnectionOfTheBackendIsNotUsed()
    {
        var (exitCode, output) = await DatabaseProgram.RunAsync(
            new Dictionary<string, string?>
            {
                ["ConnectionStrings__EventStore"] = database.MaintenanceConnection,
                ["ConnectionStrings__EventStoreMaintenance"] = string.Empty
            },
            string.Empty,
            "apply");

        AssertStoppedWith("ConnectionStrings:EventStoreMaintenance is empty", exitCode, output);
    }

    [Theory]
    [InlineData("check")]
    [InlineData("apply")]
    [InlineData("parked")]
    public async Task NoOutputShowsThePassword(string command)
    {
        var (_, output) = await DatabaseProgram.RunAsync(database.MaintenanceConnection, command);

        Assert.DoesNotContain(DatabaseUsers.Password, output, StringComparison.Ordinal);
    }

    private static void AssertStoppedWith(string message, int exitCode, string output) =>
        Assert.True(
            exitCode == 1 && output.Contains(message, StringComparison.Ordinal) && !BuiltProgram.ShowsAStackTrace(output),
            output[..Math.Min(output.Length, 2000)]);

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

    private static async Task<AdministratorOperationResult> CreateAdministratorAsync(IServiceProvider services)
    {
        var provisioning = services.GetRequiredService<IAdministratorProvisioningService>();
        var credential = await provisioning.IssueBootstrapCredentialAsync(TestContext.Current.CancellationToken);
        return await provisioning.BootstrapAsync(
            credential, "local-admin", "local-admin-password-1", TestContext.Current.CancellationToken);
    }
}
