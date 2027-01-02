using System.Net;
using System.Net.Sockets;
using Npgsql;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Api.Fixtures;

/// <summary>A PostgreSQL address where nothing answers until <see cref="Start"/>, like a server that is still starting.</summary>
public sealed class LateDatabaseServer : IAsyncDisposable
{
    private readonly CancellationTokenSource stopping = new();
    private readonly NpgsqlConnectionStringBuilder server;
    private readonly int port;
    private TcpListener? listener;
    private Task accepted = Task.CompletedTask;

    public LateDatabaseServer(string connectionString)
    {
        server = new NpgsqlConnectionStringBuilder(connectionString);
        port = UnusedPort();
        ConnectionString = new NpgsqlConnectionStringBuilder(connectionString) { Host = "127.0.0.1", Port = port }.ConnectionString;
    }

    public string ConnectionString { get; }

    public static int UnusedPort()
    {
        using var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        return ((IPEndPoint)probe.LocalEndpoint).Port;
    }

    public void Start()
    {
        listener = new TcpListener(IPAddress.Loopback, port);
        listener.Start();
        accepted = AcceptAsync(listener);
    }

    public async ValueTask DisposeAsync()
    {
        await stopping.CancelAsync();
        await accepted.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        listener?.Dispose();
        stopping.Dispose();
    }

    private async Task AcceptAsync(TcpListener accepting)
    {
        var stop = stopping.Token;
        while (!stop.IsCancellationRequested)
        {
            _ = ForwardAsync(await accepting.AcceptTcpClientAsync(stop), stop);
        }
    }

    private async Task ForwardAsync(TcpClient client, CancellationToken stop)
    {
        using var incoming = client;
        using var outgoing = new TcpClient();
        await outgoing.ConnectAsync(server.Host!, server.Port, stop);
        await Task.WhenAny(
            incoming.GetStream().CopyToAsync(outgoing.GetStream(), stop),
            outgoing.GetStream().CopyToAsync(incoming.GetStream(), stop));
    }
}
