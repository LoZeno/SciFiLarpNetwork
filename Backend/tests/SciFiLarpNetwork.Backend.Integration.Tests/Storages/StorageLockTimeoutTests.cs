using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.Networks;
using SciFiLarpNetwork.Backend.Application.Storages;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Storages;

/// <summary>A Storage change that waits too long for a lock gives up and asks to save again (WEBFORM-08).</summary>
[Collection("Storages database")]
public sealed class StorageLockTimeoutTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private readonly StorageTestData data = new(factory);

    private static CancellationToken Token => StorageTestData.Token;

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    /// <summary>
    /// Make default holds the network-default lock at its clock read, and a second host on the same database, with a
    /// short lock wait, adds a first file, which needs that lock.
    /// </summary>
    [Fact]
    public async Task FirstItemThatWaitsTooLongForTheLockAsksToSaveAgain()
    {
        var owner = await data.OwnerAsync();
        var other = await data.Roster.CreateNetworkAsync("deck");
        await using var impatient = factory.WithWebHostBuilder(builder =>
            builder.UseSetting("EventStore:LockTimeoutMilliseconds", "100"));
        var commands = impatient.Services.GetRequiredService<IStorageCommandService>();
        var making = await factory.Clock.HoldAtFirstReadAsync(
            () => data.Roster.Networks.MakeDefaultNetworkAsync(other.NetworkId, Token), Token);

        StorageResult<SavedStorageItem> result;
        try
        {
            result = await commands.AddFileAsync(owner, Guid.NewGuid(), new NewStorageItem(null, "Memo", "Run."), Token);
        }
        finally
        {
            factory.Clock.ReleaseHeldReader();
            Assert.Equal(NetworkOutcome.Succeeded, (await making).Outcome);
        }

        Assert.Equal(StorageOutcome.ConcurrentChange, result.Outcome);
    }

    [Fact]
    public async Task LockWaitThatIsNotAPositiveNumberStopsTheServer()
    {
        await using var misconfigured = factory.WithWebHostBuilder(builder =>
            builder.UseSetting("EventStore:LockTimeoutMilliseconds", "0"));

        var exception = Assert.Throws<InvalidOperationException>(() => misconfigured.Services);

        Assert.Contains("EventStore:LockTimeoutMilliseconds", exception.Message);
    }
}
