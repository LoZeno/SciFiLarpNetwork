using Microsoft.Extensions.Logging;

namespace SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

/// <summary>
/// Keeps the .NET host from logging a start that the event store ended on purpose. The host logs every such exception with
/// its stack trace, which makes a schema that only needs <c>db-apply</c> look like a broken program.
/// </summary>
internal sealed class HostStartLog
{
    private const string HostCategory = "Microsoft.Extensions.Hosting.Internal.Host";

    private volatile bool isSilent;

    public void Silence() => isSilent = true;

    public void Filter(ILoggingBuilder logging) =>
        logging.AddFilter(HostCategory, level => level >= LogLevel.Information && !isSilent);
}
