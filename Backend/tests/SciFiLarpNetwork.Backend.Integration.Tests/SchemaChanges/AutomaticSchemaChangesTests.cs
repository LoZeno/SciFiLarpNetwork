using SciFiLarpNetwork.Backend.Tests.Integration.Api.Fixtures;

namespace SciFiLarpNetwork.Backend.Tests.Integration.SchemaChanges;

/// <summary>A backend that changes its own schema, as in development (SPEC-80).</summary>
[Collection("SchemaChanges database")]
public sealed class AutomaticSchemaChangesTests : IAsyncLifetime
{
    private TwoUserDatabase database = null!;

    public async ValueTask InitializeAsync() => database = await TwoUserDatabase.CreateWithOneUserAsync();

    public ValueTask DisposeAsync() => database.DisposeAsync();

    [Fact]
    public async Task ADevelopmentServerCreatesTheSchema()
    {
        await using var host = new ProductionHost(database.AdministratorConnection, "Development");

        Assert.True(await host.IsReadyAsync());
    }

    /// <remarks>The command needs a console for the password, so here it stops right after it prepared the database.</remarks>
    [Fact]
    public async Task AnAdministratorCommandCreatesTheSchema()
    {
        await HostProgram.RunAsync(new Dictionary<string, string?>
        {
            ["ConnectionStrings__EventStore"] = database.AdministratorConnection,
            ["EventStore__SchemaChanges"] = "Automatic"
        }, "--bootstrap-admin");

        Assert.NotEmpty(await database.SchemaObjectsAsync());
    }
}
