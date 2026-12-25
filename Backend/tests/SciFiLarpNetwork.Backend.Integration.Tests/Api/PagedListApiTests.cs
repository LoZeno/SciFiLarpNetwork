using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Api;

[Collection("Api database")]
public sealed class PagedListApiTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Theory]
    [InlineData("characters")]
    [InlineData("datapads")]
    [InlineData("events")]
    [InlineData("items")]
    [InlineData("messages")]
    [InlineData("news")]
    [InlineData("players")]
    [InlineData("substances")]
    [InlineData("workbench-products")]
    public async Task PageAfterTheLastOneLinksToThePageItShows(string list)
    {
        using var client = CreateClient(factory);
        var token = await AdministratorTokenAsync(factory, client);

        var expected = await SelfHrefAsync(client, token, $"/local/api/v1/{list}?page=1");

        Assert.Equal(expected, await SelfHrefAsync(client, token, $"/local/api/v1/{list}?page=4"));
    }

    private static async Task<string> SelfHrefAsync(HttpClient client, string token, string path)
    {
        using var response = await SendAsync(client, HttpMethod.Get, path, token);
        return (await ReadAsync(response)).LinkHref("self")!;
    }
}
