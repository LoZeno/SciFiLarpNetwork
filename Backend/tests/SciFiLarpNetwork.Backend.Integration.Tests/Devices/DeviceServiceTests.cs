using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Marten;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.Devices;
using SciFiLarpNetwork.Backend.Application.Networks;
using SciFiLarpNetwork.Backend.Domain.Events.DeviceEvents;
using SciFiLarpNetwork.Backend.Domain.Networks;
using SciFiLarpNetwork.Backend.Infrastructure.Devices.DeviceDocuments;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Devices;

[Collection("Backend database integration")]
public sealed class DeviceServiceTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private IDeviceRegistrationService Registrations => factory.Services.GetRequiredService<IDeviceRegistrationService>();

    private IDeviceAccessService Access => factory.Services.GetRequiredService<IDeviceAccessService>();

    private IRegistrationCodeService Codes => factory.Services.GetRequiredService<IRegistrationCodeService>();

    private INetworkService Networks => factory.Services.GetRequiredService<INetworkService>();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task RegisteredDeviceKeepsItsTrimmedNameAndTheCodesNetworks()
    {
        var rim = await CreateNetworkAsync("rim", "Outer Rim");

        var result = await Registrations.RegisterAsync(await IssueAsync(rim), "  LOZENO-LAPTOP Edge  ", Token);

        Assert.Equivalent(new DeviceSummary(result.Value!.Device.DeviceId, "LOZENO-LAPTOP Edge", [rim], 1),
            result.Value.Device, strict: true);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Lab\u0007Terminal")]
    public async Task InvalidNameIsRejected(string name)
    {
        var rim = await CreateNetworkAsync("rim", "Outer Rim");

        var result = await Registrations.RegisterAsync(await IssueAsync(rim), name, Token);

        Assert.Equal(DeviceOutcome.InvalidName, result.Outcome);
    }

    [Fact]
    public async Task NameLongerThan64CharactersIsRejected()
    {
        var rim = await CreateNetworkAsync("rim", "Outer Rim");

        var result = await Registrations.RegisterAsync(await IssueAsync(rim), new string('a', 65), Token);

        Assert.Equal(DeviceOutcome.InvalidName, result.Outcome);
    }

    [Fact]
    public async Task NameOf64CharactersAfterTrimmingIsAccepted()
    {
        var rim = await CreateNetworkAsync("rim", "Outer Rim");

        var result = await Registrations.RegisterAsync(await IssueAsync(rim), $"  {new string('a', 64)}  ", Token);

        Assert.Equal(DeviceOutcome.Succeeded, result.Outcome);
    }

    [Theory]
    [InlineData("LAB TERMINAL")]
    [InlineData("ｌａｂ ｔｅｒｍｉｎａｌ")]
    public async Task NameAlreadyUsedIsRejectedIgnoringCaseAndUnicodeForm(string name)
    {
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        await RegisterAsync("Lab terminal", rim);

        var result = await Registrations.RegisterAsync(await IssueAsync(rim), name, Token);

        Assert.Equal(DeviceOutcome.NameAlreadyUsed, result.Outcome);
    }

    [Fact]
    public async Task ParallelRegistrationsWithTheSameNameLetOnlyOneSucceed()
    {
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var first = await IssueAsync(rim);
        var second = await IssueAsync(rim);

        var results = await Task.WhenAll(
            Registrations.RegisterAsync(first, "Lab terminal", Token),
            Registrations.RegisterAsync(second, "LAB TERMINAL", Token));

        Assert.Equal([DeviceOutcome.Succeeded, DeviceOutcome.NameAlreadyUsed],
            results.Select(result => result.Outcome).Order());
    }

    [Fact]
    public async Task ParallelRegistrationsWithOneCodeLetOnlyOneSucceed()
    {
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var code = await IssueAsync(rim);

        var results = await Task.WhenAll(
            Registrations.RegisterAsync(code, "First terminal", Token),
            Registrations.RegisterAsync(code, "Second terminal", Token));

        Assert.Equal([DeviceOutcome.Succeeded, DeviceOutcome.CodeUsed], results.Select(result => result.Outcome).Order());
    }

    [Fact]
    public async Task LowerCaseAndASpaceInTheCodeAreIgnored()
    {
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var code = (await IssueAsync(rim)).ToLowerInvariant().Replace('-', ' ');

        var result = await Registrations.RegisterAsync(code, "Lab terminal", Token);

        Assert.Equal(DeviceOutcome.Succeeded, result.Outcome);
    }

    [Fact]
    public async Task ExtraDashesAndSpacesInTheCodeAreIgnored()
    {
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var code = (await IssueAsync(rim)).Replace("-", string.Empty, StringComparison.Ordinal);

        var result = await Registrations.RegisterAsync($" {string.Join('-', code.ToCharArray())} ", "Lab terminal", Token);

        Assert.Equal(DeviceOutcome.Succeeded, result.Outcome);
    }

    [Theory]
    [InlineData("")]
    [InlineData("ABCD-EFG")]
    [InlineData("ABCD-EFGHJ")]
    [InlineData("ABCD-EFG0")]
    [InlineData("ABCD-EFGI")]
    public async Task AMalformedCodeIsUnknown(string code)
    {
        await CreateNetworkAsync("rim", "Outer Rim");

        var result = await Registrations.RegisterAsync(code, "Lab terminal", Token);

        Assert.Equal(DeviceOutcome.CodeUnknown, result.Outcome);
    }

    [Fact]
    public async Task AVeryLongCodeIsUnknown()
    {
        var result = await Registrations.RegisterAsync(new string('-', 65), "Lab terminal", Token);

        Assert.Equal(DeviceOutcome.CodeUnknown, result.Outcome);
    }

    [Fact]
    public async Task ANetworkDisabledSinceTheCodeWasIssuedIsLeftOut()
    {
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var gate = await CreateNetworkAsync("gate", "Gate");
        var code = await IssueAsync(rim, gate);
        await Networks.DisableNetworkAsync(gate, Token);

        var result = await Registrations.RegisterAsync(code, "Lab terminal", Token);

        Assert.Equal([rim], result.Value!.Device.NetworkIds);
    }

    [Fact]
    public async Task ACodeWhoseNetworksWereAllDisabledIsRefused()
    {
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var code = await IssueAsync(rim);
        await Networks.DisableNetworkAsync(rim, Token);

        var result = await Registrations.RegisterAsync(code, "Lab terminal", Token);

        Assert.Equal(DeviceOutcome.CodeNetworksUnavailable, result.Outcome);
    }

    [Fact]
    public async Task ARefusedRegistrationLeavesTheCodeUsable()
    {
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        await RegisterAsync("Lab terminal", rim);
        var code = await IssueAsync(rim);
        await Registrations.RegisterAsync(code, "Lab terminal", Token);

        var result = await Registrations.RegisterAsync(code, "Second terminal", Token);

        Assert.Equal(DeviceOutcome.Succeeded, result.Outcome);
    }

    [Fact]
    public async Task ACodeAtItsExpiryIsRefused()
    {
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var code = await IssueAsync(rim);
        factory.Clock.Advance(RegistrationCodeRules.Lifetime);

        var result = await Registrations.RegisterAsync(code, "Lab terminal", Token);

        Assert.Equal(DeviceOutcome.CodeExpired, result.Outcome);
    }

    [Fact]
    public async Task ACodeJustBeforeItsExpiryStillWorks()
    {
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var code = await IssueAsync(rim);
        factory.Clock.Advance(RegistrationCodeRules.Lifetime - TimeSpan.FromSeconds(1));

        var result = await Registrations.RegisterAsync(code, "Lab terminal", Token);

        Assert.Equal(DeviceOutcome.Succeeded, result.Outcome);
    }

    [Fact]
    public async Task RejectedRegistrationStoresNothing()
    {
        await Registrations.RegisterAsync("ABCD-EFGH", "Lab terminal", Token);

        Assert.Equal(0, await CountAsync<DeviceDocument>() + await CountAsync<DeviceSecretDocument>());
    }

    [Fact]
    public async Task TheSecretFindsTheDevice()
    {
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var registration = await RegisterAsync("Lab terminal", rim);

        var found = await Access.FindDeviceAsync(registration.Secret, Token);

        Assert.Equal(registration.Device.DeviceId, found?.DeviceId);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-a-device-secret")]
    public async Task AMissingOrUnknownSecretFindsNoDevice(string? secret)
    {
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        await RegisterAsync("Lab terminal", rim);

        Assert.Null(await Access.FindDeviceAsync(secret, Token));
    }

    [Fact]
    public async Task OnlyTheSha256HashOfTheSecretIsStored()
    {
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var registration = await RegisterAsync("Lab terminal", rim);

        await using var query = factory.Services.GetRequiredService<IDocumentStore>().QuerySession();
        var stored = await query.LoadAsync<DeviceSecretDocument>(registration.Device.DeviceId, Token);

        Assert.Equal(new DeviceSecretDocument(registration.Device.DeviceId, Sha256(registration.Secret)), stored);
    }

    [Fact]
    public async Task EventsHoldNeitherTheSecretNorItsHash()
    {
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var gate = await CreateNetworkAsync("gate", "Gate");
        var registration = await RegisterAsync("Lab terminal", rim);
        await Registrations.ChangeNetworksAsync(registration.Device.DeviceId, 1, [gate], Token);
        await Registrations.UnregisterAsync(registration.Device.DeviceId, Token);

        var payloads = string.Join('\n', (await factory.LoadStreamEventsAsync(registration.Device.DeviceId))
            .Select(item => JsonSerializer.Serialize(item.Data, item.EventType)));

        Assert.False(payloads.Contains(registration.Secret, StringComparison.OrdinalIgnoreCase) ||
                     payloads.Contains(Sha256(registration.Secret), StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task EveryChangeIsRecordedAsAnEvent()
    {
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var gate = await CreateNetworkAsync("gate", "Gate");
        var registration = await RegisterAsync("Lab terminal", rim);
        await Registrations.ChangeNetworksAsync(registration.Device.DeviceId, 1, [gate], Token);
        await Registrations.UnregisterAsync(registration.Device.DeviceId, Token);

        var events = await factory.LoadStreamEventsAsync(registration.Device.DeviceId);

        Assert.Equal([typeof(DeviceRegistered), typeof(DeviceNetworksChanged), typeof(DeviceUnregistered)],
            events.Select(item => item.EventType));
    }

    [Fact]
    public async Task ChangingNetworksReplacesTheEnabledOnes()
    {
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var gate = await CreateNetworkAsync("gate", "Gate");
        var core = await CreateNetworkAsync("core", "Core");
        var registration = await RegisterAsync("Lab terminal", rim);

        var result = await Registrations.ChangeNetworksAsync(registration.Device.DeviceId, 1, [gate, core], Token);

        Assert.Equivalent(new { Version = 2L, NetworkIds = new[] { gate, core } },
            new { result.Value!.Version, result.Value.NetworkIds }, strict: true);
    }

    [Fact]
    public async Task ChangingNetworksKeepsTheDisabledOnes()
    {
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var gate = await CreateNetworkAsync("gate", "Gate");
        var registration = await RegisterAsync("Lab terminal", rim, gate);
        await Networks.DisableNetworkAsync(gate, Token);

        var result = await Registrations.ChangeNetworksAsync(registration.Device.DeviceId, 1, [rim], Token);

        Assert.Equivalent(new[] { rim, gate }, result.Value!.NetworkIds, strict: true);
    }

    [Fact]
    public async Task ChangingToTheSameNetworksAppendsNothing()
    {
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var registration = await RegisterAsync("Lab terminal", rim);

        var result = await Registrations.ChangeNetworksAsync(registration.Device.DeviceId, 1, [rim], Token);

        Assert.Equal(1, result.Value!.Version);
    }

    [Fact]
    public async Task ChangingNetworksKeepsTheNameAndSecret()
    {
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var gate = await CreateNetworkAsync("gate", "Gate");
        var registration = await RegisterAsync("Lab terminal", rim);
        await Registrations.ChangeNetworksAsync(registration.Device.DeviceId, 1, [gate], Token);

        var found = await Access.FindDeviceAsync(registration.Secret, Token);

        Assert.Equal("Lab terminal", found?.Name);
    }

    [Fact]
    public async Task ChangingNetworksWithoutNetworksIsRejected()
    {
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var registration = await RegisterAsync("Lab terminal", rim);

        var result = await Registrations.ChangeNetworksAsync(registration.Device.DeviceId, 1, [], Token);

        Assert.Equal(DeviceOutcome.NoNetworkSelected, result.Outcome);
    }

    [Fact]
    public async Task ChangingNetworksToADisabledNetworkIsRejected()
    {
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var gate = await CreateNetworkAsync("gate", "Gate");
        var registration = await RegisterAsync("Lab terminal", rim);
        await Networks.DisableNetworkAsync(gate, Token);

        var result = await Registrations.ChangeNetworksAsync(registration.Device.DeviceId, 1, [gate], Token);

        Assert.Equal(DeviceOutcome.NetworkUnavailable, result.Outcome);
    }

    [Fact]
    public async Task ChangingNetworksFromAStaleVersionIsRejected()
    {
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var gate = await CreateNetworkAsync("gate", "Gate");
        var registration = await RegisterAsync("Lab terminal", rim);
        await Registrations.ChangeNetworksAsync(registration.Device.DeviceId, 1, [gate], Token);

        var result = await Registrations.ChangeNetworksAsync(registration.Device.DeviceId, 1, [rim], Token);

        Assert.Equal(DeviceOutcome.StaleVersion, result.Outcome);
    }

    [Fact]
    public async Task ParallelNetworkChangesLetOnlyOneSucceed()
    {
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var gate = await CreateNetworkAsync("gate", "Gate");
        var core = await CreateNetworkAsync("core", "Core");
        var registration = await RegisterAsync("Lab terminal", rim);

        var results = await Task.WhenAll(
            Registrations.ChangeNetworksAsync(registration.Device.DeviceId, 1, [gate], Token),
            Registrations.ChangeNetworksAsync(registration.Device.DeviceId, 1, [core], Token));

        Assert.Equal([DeviceOutcome.Succeeded, DeviceOutcome.StaleVersion],
            results.Select(result => result.Outcome).Order());
    }

    [Fact]
    public async Task ChangingNetworksOfAnUnregisteredDeviceReportsNotFound()
    {
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var registration = await RegisterAsync("Lab terminal", rim);
        await Registrations.UnregisterAsync(registration.Device.DeviceId, Token);

        var result = await Registrations.ChangeNetworksAsync(registration.Device.DeviceId, 1, [rim], Token);

        Assert.Equal(DeviceOutcome.NotFound, result.Outcome);
    }

    [Fact]
    public async Task UnregisteringStopsTheSecretAtOnce()
    {
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var registration = await RegisterAsync("Lab terminal", rim);

        await Registrations.UnregisterAsync(registration.Device.DeviceId, Token);

        Assert.Null(await Access.FindDeviceAsync(registration.Secret, Token));
    }

    [Fact]
    public async Task UnregisteringDeletesTheSecretHash()
    {
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var registration = await RegisterAsync("Lab terminal", rim);

        await Registrations.UnregisterAsync(registration.Device.DeviceId, Token);

        Assert.Equal(0, await CountAsync<DeviceSecretDocument>());
    }

    [Fact]
    public async Task UnregisteringFreesTheName()
    {
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var registration = await RegisterAsync("Lab terminal", rim);
        await Registrations.UnregisterAsync(registration.Device.DeviceId, Token);

        var result = await Registrations.RegisterAsync(await IssueAsync(rim), "Lab terminal", Token);

        Assert.Equal(DeviceOutcome.Succeeded, result.Outcome);
    }

    [Fact]
    public async Task UnregisteringAnUnknownDeviceReportsNotFound()
    {
        Assert.Equal(DeviceOutcome.NotFound, await Registrations.UnregisterAsync(Guid.NewGuid(), Token));
    }

    [Fact]
    public async Task UnregisteringTwiceReportsNotFound()
    {
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var registration = await RegisterAsync("Lab terminal", rim);
        await Registrations.UnregisterAsync(registration.Device.DeviceId, Token);

        Assert.Equal(DeviceOutcome.NotFound, await Registrations.UnregisterAsync(registration.Device.DeviceId, Token));
    }

    [Fact]
    public async Task ParallelUnregistersLetOnlyOneSucceed()
    {
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var registration = await RegisterAsync("Lab terminal", rim);

        var results = await Task.WhenAll(
            Registrations.UnregisterAsync(registration.Device.DeviceId, Token),
            Registrations.UnregisterAsync(registration.Device.DeviceId, Token));

        Assert.Equal([DeviceOutcome.Succeeded, DeviceOutcome.NotFound], results.Order());
    }

    [Fact]
    public async Task TheDeviceOpensAnEnabledNetworkOnItsList()
    {
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var registration = await RegisterAsync("Lab terminal", rim);

        var access = await Access.OpenNetworkAsync(registration.Secret, rim, Token);

        Assert.Equal(new { Status = DeviceNetworkStatus.Allowed, NetworkId = (Guid?)rim },
            new { access.Status, access.Network?.NetworkId });
    }

    [Fact]
    public async Task TheDeviceCannotOpenANetworkMissingFromItsList()
    {
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var gate = await CreateNetworkAsync("gate", "Gate");
        var registration = await RegisterAsync("Lab terminal", rim);

        var access = await Access.OpenNetworkAsync(registration.Secret, gate, Token);

        Assert.Equal(DeviceNetworkStatus.NetworkNotAllowed, access.Status);
    }

    [Fact]
    public async Task TheDeviceCannotOpenADisabledNetworkOnItsList()
    {
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var gate = await CreateNetworkAsync("gate", "Gate");
        var registration = await RegisterAsync("Lab terminal", rim, gate);
        await Networks.DisableNetworkAsync(gate, Token);

        var access = await Access.OpenNetworkAsync(registration.Secret, gate, Token);

        Assert.Equal(DeviceNetworkStatus.NetworkNotAllowed, access.Status);
    }

    [Fact]
    public async Task AReEnabledNetworkOpensAgain()
    {
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var gate = await CreateNetworkAsync("gate", "Gate");
        var registration = await RegisterAsync("Lab terminal", rim, gate);
        await Networks.DisableNetworkAsync(gate, Token);
        await Networks.EnableNetworkAsync(gate, Token);

        var access = await Access.OpenNetworkAsync(registration.Secret, gate, Token);

        Assert.Equal(DeviceNetworkStatus.Allowed, access.Status);
    }

    [Fact]
    public async Task AnUnregisteredDeviceOpensNoNetwork()
    {
        var rim = await CreateNetworkAsync("rim", "Outer Rim");

        var access = await Access.OpenNetworkAsync("not-a-device-secret", rim, Token);

        Assert.Equal(DeviceNetworkStatus.DeviceNotRegistered, access.Status);
    }

    private async Task<Guid> CreateNetworkAsync(string code, string name)
    {
        var result = await Networks.CreateNetworkAsync(code, new NetworkDefinition(name, null, NetworkTheme.Blue), Token);
        return result.Value!.NetworkId;
    }

    private async Task<string> IssueAsync(params Guid[] networkIds)
    {
        var result = await Codes.IssueAsync(networkIds, Token);
        return result.Value?.Code ?? throw new InvalidOperationException($"Issuing a code failed: {result.Outcome}");
    }

    private async Task<DeviceRegistration> RegisterAsync(string name, params Guid[] networkIds)
    {
        var result = await Registrations.RegisterAsync(await IssueAsync(networkIds), name, Token);
        return result.Value ?? throw new InvalidOperationException($"Registration failed: {result.Outcome}");
    }

    private async Task<int> CountAsync<T>() where T : notnull
    {
        await using var query = factory.Services.GetRequiredService<IDocumentStore>().QuerySession();
        return await query.Query<T>().CountAsync(Token);
    }

    private static string Sha256(string secret) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(secret)));
}
