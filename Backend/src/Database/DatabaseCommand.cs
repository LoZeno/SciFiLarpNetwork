using JasperFx;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

namespace SciFiLarpNetwork.Backend.Database;

/// <summary>One of the few things an operator does to the database. Marten's own commands stay out of reach, because some of
/// them delete every event or print the settings.</summary>
internal sealed class DatabaseCommand
{
    public const string Usage =
        """
        Usage: SciFiLarpNetwork.Database <command>

          check                     Says whether the database schema is up to date, and shows what differs.
          apply                     Creates or updates the database schema. Stop the backend first.
          rebuild <projection>...   Rebuilds stored read models from the events. Stop the backend first.
          rebuild --all             Rebuilds all of them.
          parked                    Lists the parked documents. Leave the backend running.
          parked --projection <name> --replay --all --wait 60
                                    Tries the parked documents of a projection again. Instead of --all it takes
                                    --identity <id> or --oldest <number>.
          parked --projection <name> --discard --identity <id>
                                    Gives up the events that fail in one parked document. Add --yes in a script.

        The connection is ConnectionStrings:EventStoreMaintenance in database-settings.json. The password is asked for, or
        taken from the environment variable SCIFILARP_MAINTENANCE_PASSWORD or the first line of the input.
        """;

    private const string AllProjections = "--all";

    private readonly Func<IHost, string[], Task<int>> run;

    private DatabaseCommand(Func<IHost, string[], Task<int>> run) => this.run = run;

    /// <returns><see langword="null"/> when the arguments are not a command.</returns>
    public static DatabaseCommand? Find(string[] arguments) => arguments switch
    {
        ["check"] => new DatabaseCommand((host, _) => CheckAsync(Maintenance(host))),
        ["apply"] => new DatabaseCommand((host, _) => ApplyAsync(Maintenance(host))),
        ["rebuild", AllProjections] => new DatabaseCommand((host, _) => RebuildAllAsync(Maintenance(host))),
        ["rebuild", _, ..] when !arguments.Any(argument => argument.StartsWith('-')) =>
            new DatabaseCommand((host, projections) => RebuildAsync(Maintenance(host), projections)),
        ["parked", ..] when ParkedOptions.AreValid(arguments.AsSpan(1)) => new DatabaseCommand(ParkedAsync),
        _ => null
    };

    /// <param name="options">What follows the command.</param>
    public Task<int> RunAsync(IHost host, string[] options) => run(host, options);

    private static async Task<int> CheckAsync(IEventStoreMaintenance maintenance)
    {
        if (await maintenance.FindDifferencesAsync(CancellationToken.None) is not { } differences)
        {
            Console.WriteLine("The database schema is up to date.");
            return 0;
        }

        Console.WriteLine(differences);
        await Console.Error.WriteLineAsync("The database schema is not up to date. Nothing was changed.");
        return 1;
    }

    private static async Task<int> ApplyAsync(IEventStoreMaintenance maintenance)
    {
        var ownsSchema = await maintenance.ApplyAsync(CancellationToken.None);
        Console.WriteLine("The database schema is up to date.");
        if (!ownsSchema)
        {
            Console.WriteLine(
                "Warning: the schema 'public' belongs to another user than the one of this command, who owns the new tables. " +
                "If the backend has no rights on them, run prepare-database.sql again.");
        }

        return 0;
    }

    private static Task<int> RebuildAllAsync(IEventStoreMaintenance maintenance) =>
        RebuildAsync(maintenance, maintenance.Projections);

    private static async Task<int> RebuildAsync(IEventStoreMaintenance maintenance, IReadOnlyList<string> projections)
    {
        await maintenance.EnsureCanRebuildAsync(projections, CancellationToken.None);
        for (var index = 0; index < projections.Count; index++)
        {
            try
            {
                await maintenance.RebuildAsync(projections[index], CancellationToken.None);
            }
            catch (EventStoreStartException exception)
            {
                await Console.Error.WriteLineAsync(exception.Message);
                await WriteNotReachedAsync([.. projections.Skip(index + 1)]);
                return 1;
            }

            Console.WriteLine($"Rebuilt {projections[index]}.");
        }

        return 0;
    }

    private static async Task WriteNotReachedAsync(IReadOnlyList<string> projections)
    {
        if (projections.Count > 0)
        {
            await Console.Error.WriteLineAsync($"Not rebuilt yet, so rebuild them too: {string.Join(", ", projections)}.");
        }
    }

    /// <remarks>Marten's own command asks the running backend to try a parked document again.</remarks>
    private static async Task<int> ParkedAsync(IHost host, string[] options)
    {
        await Maintenance(host).EnsureSchemaIsUpToDateAsync(CancellationToken.None);
        return await host.RunJasperFxCommands(["projections", "parked", .. options]);
    }

    private static IEventStoreMaintenance Maintenance(IHost host) => host.Services.GetRequiredService<IEventStoreMaintenance>();
}
