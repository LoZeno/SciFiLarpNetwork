using System.Security.Cryptography;
using System.Text;
using Marten;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.Devices;
using SciFiLarpNetwork.Backend.Application.Networks;
using SciFiLarpNetwork.Backend.Domain.Events.RegistrationCodeEvents;
using SciFiLarpNetwork.Backend.Domain.Networks;
using SciFiLarpNetwork.Backend.Infrastructure.Devices.DeviceDocuments;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Devices;

[Collection("Backend database integration")]
public sealed class RegistrationCodeServiceTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private IRegistrationCodeService Codes => factory.Services.GetRequiredService<IRegistrationCodeService>();

    private IDeviceRegistrationService Registrations => factory.Services.GetRequiredService<IDeviceRegistrationService>();

    private IDeviceListService DeviceList => factory.Services.GetRequiredService<IDeviceListService>();

    private INetworkService Networks => factory.Services.GetRequiredService<INetworkService>();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task IssuingWithARepeatedNetworkIsRejected()
    {
        var rim = await CreateNetworkAsync("rim", "Outer Rim");

        var result = await Codes.IssueAsync([rim, rim], Token);

        Assert.Equal(DeviceOutcome.DuplicateNetwork, result.Outcome);
    }

    [Fact]
    public async Task IssuingWithAnUnknownNetworkIsRejected()
    {
        var rim = await CreateNetworkAsync("rim", "Outer Rim");

        var result = await Codes.IssueAsync([rim, Guid.NewGuid()], Token);

        Assert.Equal(DeviceOutcome.NetworkUnavailable, result.Outcome);
    }

    [Fact]
    public async Task RejectedIssueStoresNothing()
    {
        await Codes.IssueAsync([], Token);

        Assert.Equal(0, await CountAsync<RegistrationCodeDocument>() + await CountAsync<RegistrationCodeSecretDocument>());
    }

    [Fact]
    public async Task OnlyTheSha256HashOfTheCodeIsStored()
    {
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var issue = (await Codes.IssueAsync([rim], Token)).Value!;

        await using var query = factory.Services.GetRequiredService<IDocumentStore>().QuerySession();
        var stored = await query.LoadAsync<RegistrationCodeSecretDocument>(issue.CodeId, Token);

        Assert.Equal(new RegistrationCodeSecretDocument(issue.CodeId, Sha256(issue.Code.Replace("-", string.Empty,
            StringComparison.Ordinal))), stored);
    }

    [Fact]
    public async Task EveryChangeOfACodeIsRecordedAsAnEvent()
    {
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var used = (await Codes.IssueAsync([rim], Token)).Value!;
        await Registrations.RegisterAsync(used.Code, "Lab terminal", Token);
        var cancelled = (await Codes.IssueAsync([rim], Token)).Value!;
        await Codes.CancelAsync(cancelled.CodeId, Token);

        var events = (await factory.LoadStreamEventsAsync(used.CodeId))
            .Concat(await factory.LoadStreamEventsAsync(cancelled.CodeId));

        Assert.Equal(
            [typeof(RegistrationCodeIssued), typeof(RegistrationCodeUsed), typeof(RegistrationCodeIssued), typeof(RegistrationCodeCancelled)],
            events.Select(item => item.EventType));
    }

    [Fact]
    public async Task UnusedCodesAreListedSoonestToExpireFirst()
    {
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var first = (await Codes.IssueAsync([rim], Token)).Value!;
        factory.Clock.Advance(TimeSpan.FromMinutes(1));
        var second = (await Codes.IssueAsync([rim], Token)).Value!;

        var codes = await Codes.GetUnusedCodesAsync(Token);

        Assert.Equal([first.CodeId, second.CodeId], codes.Select(code => code.CodeId));
    }

    [Fact]
    public async Task ACodeIsListedAsExpiringTenMinutesAfterItWasIssued()
    {
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        await Codes.IssueAsync([rim], Token);

        var code = (await Codes.GetUnusedCodesAsync(Token)).Single();

        Assert.Equal(TimeSpan.FromMinutes(10), code.ExpiresAtUtc - code.IssuedAtUtc);
    }

    [Fact]
    public async Task CancellingAnUnknownCodeReportsItUnknown()
    {
        Assert.Equal(DeviceOutcome.CodeUnknown, await Codes.CancelAsync(Guid.NewGuid(), Token));
    }

    [Fact]
    public async Task CancellingAnExpiredCodeReportsItExpired()
    {
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var issue = (await Codes.IssueAsync([rim], Token)).Value!;
        factory.Clock.Advance(RegistrationCodeRules.Lifetime);

        Assert.Equal(DeviceOutcome.CodeExpired, await Codes.CancelAsync(issue.CodeId, Token));
    }

    [Fact]
    public async Task CancellingAUsedCodeReportsItUsed()
    {
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var issue = (await Codes.IssueAsync([rim], Token)).Value!;
        await Registrations.RegisterAsync(issue.Code, "Lab terminal", Token);

        Assert.Equal(DeviceOutcome.CodeUsed, await Codes.CancelAsync(issue.CodeId, Token));
    }

    [Fact]
    public async Task CancellingWhileTheCodeIsUsedLetsOnlyOneSucceed()
    {
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var issue = (await Codes.IssueAsync([rim], Token)).Value!;

        var cancel = Codes.CancelAsync(issue.CodeId, Token);
        var register = Registrations.RegisterAsync(issue.Code, "Lab terminal", Token);
        await Task.WhenAll(cancel, register);

        Assert.Equal([DeviceOutcome.Succeeded, DeviceOutcome.CodeUsed],
            new[] { await cancel, (await register).Outcome }.Order());
    }

    [Fact]
    public async Task DevicesAreListedInNameOrder()
    {
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        await RegisterAsync("Zeta terminal", rim);
        await RegisterAsync("alpha terminal", rim);

        var devices = await DeviceList.GetDevicesAsync(Token);

        Assert.Equal(["alpha terminal", "Zeta terminal"], devices.Select(device => device.Name));
    }

    [Fact]
    public async Task ADeviceIsListedWithWhenItWasRegistered()
    {
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var before = factory.Clock.GetUtcNow().AddMilliseconds(-1);
        await RegisterAsync("Lab terminal", rim);
        var after = factory.Clock.GetUtcNow();

        var device = (await DeviceList.GetDevicesAsync(Token)).Single();

        Assert.InRange(device.RegisteredAtUtc, before, after);
    }

    private async Task RegisterAsync(string name, params Guid[] networkIds)
    {
        var issue = (await Codes.IssueAsync(networkIds, Token)).Value!;
        await Registrations.RegisterAsync(issue.Code, name, Token);
    }

    private async Task<Guid> CreateNetworkAsync(string code, string name) =>
        (await Networks.CreateNetworkAsync(code, new NetworkDefinition(name, null, NetworkTheme.Blue), Token)).Value!.NetworkId;

    private async Task<int> CountAsync<T>() where T : notnull
    {
        await using var query = factory.Services.GetRequiredService<IDocumentStore>().QuerySession();
        return await query.Query<T>().CountAsync(Token);
    }

    private static string Sha256(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
}
