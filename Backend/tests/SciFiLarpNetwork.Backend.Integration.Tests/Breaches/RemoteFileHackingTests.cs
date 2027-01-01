using SciFiLarpNetwork.Backend.Tests.Integration.Api;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Breaches;

/// <summary>Hacking the folders and files of a Storage through a bridge (SPEC-50).</summary>
[Collection("Breaches database")]
public sealed class RemoteFileHackingTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private readonly BreachFileTestData _files = new(factory);
    private RemoteHackingTestData _data = null!;

    public async ValueTask InitializeAsync()
    {
        await factory.ResetAsync();
        _data = new RemoteHackingTestData(factory, _files.Nodes.Breaches);
        await _files.StartAsync(_data.BreachedAsync);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task WonFileIsReadable()
    {
        var file = await _files.FileAsync(level: 1);
        await _files.OpenStorageAsync();
        await _files.HackFileAsync(file);

        Assert.True(await _files.IsReadableAsync(file));
    }
}
