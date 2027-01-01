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
    public async Task FolderIsHarderByTheBonus()
    {
        var folder = await _files.FolderAsync(level: 1);
        await _files.OpenStorageAsync();

        Assert.Equal(3, await _data.DifficultyAsync(_files.Hacker, folder, "personalFolder"));
    }

    [Fact]
    public async Task FileIsHarderByTheBonus()
    {
        var file = await _files.FileAsync(level: 1);
        await _files.OpenStorageAsync();

        Assert.Equal(3, await _data.DifficultyAsync(_files.Hacker, file, "personalFile"));
    }

    [Fact]
    public async Task WonFolderOpensItsFiles()
    {
        var (folder, file) = await _files.EncryptedFolderAsync(level: 1);
        await _files.OpenStorageAsync();
        await _files.HackFolderAsync(folder);

        Assert.True(await _files.IsReadableAsync(file));
    }

    [Fact]
    public async Task WonFileIsReadable()
    {
        var file = await _files.FileAsync(level: 1);
        await _files.OpenStorageAsync();
        await _files.HackFileAsync(file);

        Assert.True(await _files.IsReadableAsync(file));
    }
}
