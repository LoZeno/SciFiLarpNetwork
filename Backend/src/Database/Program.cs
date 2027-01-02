using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using SciFiLarpNetwork.Backend.Database;
using SciFiLarpNetwork.Backend.Infrastructure;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

var command = DatabaseCommand.Find(args);
if (command is null)
{
    await Console.Error.WriteLineAsync(DatabaseCommand.Usage);
    return 1;
}

try
{
    // Not the host's defaults, which would read the settings of the backend in the same folder.
    var configuration = new ConfigurationBuilder()
        .AddJsonFile(Path.Combine(AppContext.BaseDirectory, "database-settings.json"), optional: true)
        .AddEnvironmentVariables()
        .Build();
    using var host = new HostBuilder()
        .ConfigureServices(services => services.AddEventStoreMaintenance(configuration, MaintenancePassword.Read))
        .Build();
    return await command.RunAsync(host, args[1..]);
}
catch (EventStoreStartException exception)
{
    await Console.Error.WriteLineAsync(exception.Message);
    return 1;
}
catch (InvalidDataException)
{
    await Console.Error.WriteLineAsync("The file database-settings.json cannot be read. Check that it is valid JSON.");
    return 1;
}
