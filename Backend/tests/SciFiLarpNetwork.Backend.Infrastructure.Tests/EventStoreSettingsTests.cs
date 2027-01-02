using JasperFx;
using Marten;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using SciFiLarpNetwork.Backend.Infrastructure;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

namespace SciFiLarpNetwork.Backend.Tests.Infrastructure;

public sealed class EventStoreSettingsTests
{
    private const string Runtime = "Host=127.0.0.1;Port=1;Database=runtime";
    private const string Maintenance = "Host=127.0.0.1;Port=1;Database=maintenance";

    [Theory]
    [InlineData("Development", null, AutoCreate.CreateOrUpdate)]
    [InlineData("Production", null, AutoCreate.None)]
    [InlineData("Staging", null, AutoCreate.None)]
    [InlineData("Production", "", AutoCreate.None)]
    [InlineData("Development", "Manual", AutoCreate.None)]
    [InlineData("Production", "Automatic", AutoCreate.CreateOrUpdate)]
    [InlineData("Production", "automatic", AutoCreate.CreateOrUpdate)]
    public void TheEnvironmentDecidesWhoChangesTheSchemaUnlessTheSettingDoes(
        string environment, string? schemaChanges, AutoCreate expected)
    {
        using var provider = CreateProvider(environment, schemaChanges);

        var options = (StoreOptions)provider.GetRequiredService<IDocumentStore>().Options;

        Assert.Equal(expected, options.AutoCreateSchemaObjects);
    }

    [Theory]
    [InlineData("None")]
    [InlineData("1")]
    public void AnotherValueStopsTheStart(string schemaChanges)
    {
        var exception = Assert.Throws<EventStoreStartException>(() => CreateProvider("Production", schemaChanges));

        Assert.Equal(
            $"The setting EventStore:SchemaChanges must be Automatic or Manual; it is '{schemaChanges}'.", exception.Message);
    }

    [Theory]
    [InlineData("db-apply", EventStoreConnection.Maintenance)]
    [InlineData("db-assert", EventStoreConnection.Maintenance)]
    [InlineData("db-patch", EventStoreConnection.Maintenance)]
    [InlineData("db-dump", EventStoreConnection.Maintenance)]
    [InlineData("db-list", EventStoreConnection.Maintenance)]
    [InlineData("resources", EventStoreConnection.Maintenance)]
    [InlineData("run", EventStoreConnection.Runtime)]
    [InlineData("projections", EventStoreConnection.Runtime)]
    public void OnlySchemaCommandsUseTheMaintenanceConnection(string command, EventStoreConnection expected) =>
        Assert.Equal(expected, SchemaCommands.ConnectionOf(command));

    [Theory]
    [InlineData("db-apply", CommandRight.ChangeSchema)]
    [InlineData("DB-APPLY", CommandRight.ChangeSchema)]
    [InlineData("resources", CommandRight.ChangeSchema)]
    [InlineData("resources teardown", CommandRight.ChangeSchema)]
    [InlineData("resources --timeout 10 setup", CommandRight.ChangeSchema)]
    [InlineData("resources list", CommandRight.Connect)]
    [InlineData("resources check", CommandRight.Connect)]
    [InlineData("resources statistics", CommandRight.Connect)]
    [InlineData("db-assert", CommandRight.Connect)]
    [InlineData("projections rebuild -p Name", CommandRight.EmptyTables)]
    [InlineData("projections parked --replay", CommandRight.Connect)]
    [InlineData("marten --reset", CommandRight.EmptyTables)]
    [InlineData("marten -r", CommandRight.EmptyTables)]
    [InlineData("marten --advance", CommandRight.Connect)]
    [InlineData("db-dump", null)]
    [InlineData("help", null)]
    [InlineData("run", null)]
    public void ACommandNeedsTheRightForWhatItDoes(string arguments, CommandRight? expected) =>
        Assert.Equal(expected, SchemaCommands.RightNeededBy(arguments.Split(' ')));

    [Theory]
    [InlineData(EventStoreConnection.Runtime, Maintenance, "runtime")]
    [InlineData(EventStoreConnection.Maintenance, Maintenance, "maintenance")]
    [InlineData(EventStoreConnection.Maintenance, null, "runtime")]
    public void EachUseGetsItsOwnConnectionAndAMissingMaintenanceOneFallsBack(
        EventStoreConnection connection, string? maintenance, string expectedDatabase)
    {
        using var provider = CreateProvider("Production", maintenance: maintenance, connection: connection);

        using var databaseConnection = provider.GetRequiredService<IDocumentStore>().Storage.Database.CreateConnection();

        Assert.Equal(expectedDatabase, databaseConnection.Database);
    }

    [Fact]
    public async Task TheWaitForTheDatabaseServerGrowsToThirtySeconds()
    {
        using var stopping = new CancellationTokenSource();
        var clock = new HastyTimeProvider(stopsAfter: 7, stopping);
        await using var provider = CreateProvider("Production", clock: clock);
        var start = provider.GetServices<IHostedService>().Single(service => service.GetType().Name == "EventStoreSchemaInitializer");

        await Record.ExceptionAsync(() => start.StartAsync(stopping.Token));

        Assert.Equal([1, 2, 4, 8, 16, 30, 30], clock.Delays);
    }

    /// <remarks>Marten would create the table of a forgotten one on first use, which only works when the backend may change the
    /// schema. The data of a card template is also called a document, and is not stored.</remarks>
    [Fact]
    public void EveryStoredDocumentIsPartOfTheSchema()
    {
        using var provider = CreateProvider("Production");
        var known = provider.GetRequiredService<IDocumentStore>().Options.AllKnownDocumentTypes()
            .Select(document => document.DocumentType);

        var documents = typeof(EventStoreConnection).Assembly.GetTypes().Where(type =>
            type.Name.EndsWith("Document", StringComparison.Ordinal)
            && !type.Name.StartsWith("Template", StringComparison.Ordinal)
            && type is { IsClass: true, IsAbstract: false });

        Assert.Empty(documents.Except(known));
    }

    [Theory]
    [InlineData("first;second=third")]
    [InlineData("first;second")]
    [InlineData("\"first")]
    public void AnUnquotedPasswordIsNotShownWhenItBreaksTheConnectionString(string password)
    {
        var exception = Assert.Throws<EventStoreStartException>(
            () => CreateProvider("Production", maintenance: $"{Maintenance};Password={password}", connection: EventStoreConnection.Maintenance));

        Assert.DoesNotMatch("first|second|third", exception.ToString());
    }

    private static ServiceProvider CreateProvider(
        string environment,
        string? schemaChanges = null,
        string? maintenance = null,
        EventStoreConnection connection = EventStoreConnection.Runtime,
        TimeProvider? clock = null)
    {
        var configuration = new ConfigurationManager
        {
            ["ConnectionStrings:EventStore"] = Runtime,
            ["ConnectionStrings:EventStoreMaintenance"] = maintenance,
            ["EventStore:SchemaChanges"] = schemaChanges
        };
        var services = new ServiceCollection();
        services.AddSingleton(clock ?? TimeProvider.System);
        services.AddEventStore(configuration, new HostingEnvironment { EnvironmentName = environment }, connection);
        return services.BuildServiceProvider();
    }

    /// <summary>Ends every wait at once, notes how long it should have been, and cancels after a number of them.</summary>
    private sealed class HastyTimeProvider(int stopsAfter, CancellationTokenSource stopping) : TimeProvider
    {
        public List<double> Delays { get; } = [];

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            Delays.Add(dueTime.TotalSeconds);
            if (Delays.Count == stopsAfter)
            {
                stopping.Cancel();
            }

            return base.CreateTimer(callback, state, TimeSpan.Zero, period);
        }
    }
}
