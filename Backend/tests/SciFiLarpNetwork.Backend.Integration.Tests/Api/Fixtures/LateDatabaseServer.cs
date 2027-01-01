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
        _ = AcceptAsync(listener);
    }

    public ValueTask DisposeAsync()
    {
        stopping.Cancel();
        listener?.Dispose();
        return ValueTask.CompletedTask;
    }

    private async Task AcceptAsync(TcpListener accepting)
    {
        while (!stopping.IsCancellationRequested)
        {
            _ = ForwardAsync(await accepting.AcceptTcpClientAsync(stopping.Token));
        }
    }

    private async Task ForwardAsync(TcpClient client)
    {
        using var incoming = client;
        using var outgoing = new TcpClient();
        await outgoing.ConnectAsync(server.Host!, server.Port, stopping.Token);
        await Task.WhenAny(
            incoming.GetStream().CopyToAsync(outgoing.GetStream(), stopping.Token),
            outgoing.GetStream().CopyToAsync(incoming.GetStream(), stopping.Token));
    }
}
