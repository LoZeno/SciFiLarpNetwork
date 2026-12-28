using System.Net;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.Datapads;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Contacts;
using SciFiLarpNetwork.Backend.Tests.Integration.Datapads;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using SciFiLarpNetwork.Common.Siren;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;

namespace SciFiLarpNetwork.Backend.Tests.Integration.HackingLog;

[Collection("HackingLog database")]
public sealed class HackingLogApiTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private const string LogPath = "/local/api/v1/hacking-log";

    private readonly HackingLogTestData _log = new(factory);
    private readonly HttpClient _client = factory.CreateClient();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await factory.ResetAsync();
        _log.SetNoonOf(0);
    }

    public ValueTask DisposeAsync()
    {
        _client.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task ReadersFindTheLogFromTheRoot()
    {
        using var response = await SendAsync(_client, HttpMethod.Get, "/local/api/v1", await ReaderTokenAsync(factory, _client));

        Assert.Equal(LogPath, (await ReadAsync(response)).LinkHref(SirenRelations.HackingLog));
    }

    [Fact]
    public async Task ReadersSeeTheSameAsAdministrators()
    {
        await _log.StoreAsync(_log.Entry("Vault"));
        var (administrator, reader) = await AdministratorAndReaderTokensAsync(factory, _client);

        Assert.Equal(await BodyAsync(administrator), await BodyAsync(reader));
    }

    [Fact]
    public async Task CharacterSessionIsRefused()
    {
        var characters = new ContactsTestData(factory);

        using var response = await characters.SendAsync(await characters.SignedInAsync(), HttpMethod.Get, LogPath);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("POST")]
    [InlineData("PUT")]
    [InlineData("DELETE")]
    public async Task NobodyCanChangeTheLog(string method)
    {
        var token = await AdministratorTokenAsync(factory, _client);

        using var response = await SendAsync(_client, new HttpMethod(method), LogPath, token);

        Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
    }

    [Fact]
    public async Task OnlyActionIsTheFilter()
    {
        var log = await LogAsync(LogPath);

        Assert.Equal(["filter-hacking-log"], log.ActionNames());
    }

    [Fact]
    public async Task PageLinksKeepEveryFilter()
    {
        var larpEvent = await _log.EventOnAsync("Today", 0);
        var id = Guid.NewGuid();
        var filters = $"eventId={larpEvent.EventId:D}&day=2026-05-01&characterId={id:D}&gameMasters=true&networkId={id:D}"
            + $"&kind=challengeFailed&search=a%20%26%20b&datapadId={id:D}&breachId={id:D}";

        var log = await LogAsync($"{LogPath}?{filters}");

        Assert.Equal($"{LogPath}?{filters}", log.LinkHref("self"));
    }

    [Fact]
    public async Task LinksNameTheEventThatWasChosenByDefault()
    {
        var larpEvent = await _log.EventOnAsync("Today", 0);

        var log = await LogAsync(LogPath);

        Assert.Equal($"{LogPath}?eventId={larpEvent.EventId:D}", log.LinkHref("self"));
    }

    [Theory]
    [InlineData("kind=nothing")]
    [InlineData("day=soon")]
    [InlineData("page=0")]
    public async Task FilterThatMakesNoSenseIsRefused(string filter)
    {
        var token = await AdministratorTokenAsync(factory, _client);

        using var response = await SendAsync(_client, HttpMethod.Get, $"{LogPath}?{filter}", token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task DatapadLinksToItsEntries()
    {
        var token = await AdministratorTokenAsync(factory, _client);
        var datapadId = Guid.NewGuid();
        await factory.Services.GetRequiredService<IDatapadService>()
            .CreateDatapadAsync(datapadId, DatapadTestData.Definition("Diary"), Token);

        using var response = await SendAsync(_client, HttpMethod.Get, $"/local/api/v1/datapads/{datapadId:D}", token);

        Assert.Equal($"{LogPath}?allEvents=true&datapadId={datapadId:D}",
            (await ReadAsync(response)).LinkHref(SirenRelations.HackingLog));
    }

    private async Task<SirenDocument> LogAsync(string path)
    {
        using var response = await SendAsync(_client, HttpMethod.Get, path, await AdministratorTokenAsync(factory, _client));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ReadAsync(response);
    }

    private async Task<string> BodyAsync(string token)
    {
        using var response = await SendAsync(_client, HttpMethod.Get, LogPath, token);
        return await response.Content.ReadAsStringAsync(Token);
    }
}
