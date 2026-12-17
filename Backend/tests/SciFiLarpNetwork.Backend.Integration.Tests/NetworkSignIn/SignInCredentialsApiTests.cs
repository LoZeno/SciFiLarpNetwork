using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Domain.Characters;
using SciFiLarpNetwork.Backend.Domain.Events.CharacterEvents;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;

namespace SciFiLarpNetwork.Backend.Tests.Integration.NetworkSignIn;

/// <summary>Creating, using, and removing sign-in credentials through the API (SPEC-45).</summary>
[Collection("NetworkSignIn database")]
public sealed class SignInCredentialsApiTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private const string Password = "stardust-7"; // NOSONAR S2068: made-up password of a test character
    private const string SessionCookiePrefix = "character-session=";

    private readonly NetworkSignInTestData data = new(factory);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task NetworkResourceOffersCreatingCredentials()
    {
        var setup = await SetUpAsync();

        using var response = await SendAsync(setup.Client, HttpMethod.Get, NetworkPath(setup.Network), null, setup.Secret);
        var action = (await ReadAsync(response)).Root.GetProperty("actions").EnumerateArray()
            .Single(item => item.GetProperty("name").GetString() == "create-credentials");

        Assert.Equal(
            $"POST:{NetworkPath(setup.Network)}/credentials:accessCode,userName,password",
            $"{action.GetProperty("method").GetString()}:{action.GetProperty("href").GetString()}:" +
            string.Join(',', action.GetProperty("fields").EnumerateArray().Select(field => field.GetProperty("name").GetString())));
    }

    [Fact]
    public async Task CreatingCredentialsOpensASession()
    {
        var setup = await SetUpAsync();

        using var response = await CreateAsync(setup);

        Assert.Equal((HttpStatusCode.Created, true), (response.StatusCode, SessionTokenOf(response) is { Length: > 0 }));
    }

    [Fact]
    public async Task CreatingCredentialsWhenSignInIsRefusedReturnsTheReason()
    {
        var setup = await SetUpAsync();
        await data.ChangeAsync(setup.Kira.Character, definition => definition with { Status = CharacterStatus.Retired });

        using var response = await CreateAsync(setup);

        Assert.Equal((HttpStatusCode.Created, "errors.signInNotActive", true),
            (response.StatusCode, (await ReadAsync(response)).Property("signInRefusal").GetString(),
                string.IsNullOrEmpty(SessionTokenOf(response))));
    }

    [Theory]
    [InlineData("ABCD-EFGH-JKMN", "kira", Password, HttpStatusCode.Unauthorized, "errors.signInNotRecognised")]
    [InlineData(null, "ki", Password, HttpStatusCode.BadRequest, "errors.invalidSignInUserName")]
    [InlineData(null, "", Password, HttpStatusCode.BadRequest, "errors.invalidSignInUserName")]
    [InlineData(null, "kira", "short-7", HttpStatusCode.BadRequest, "errors.invalidSignInPassword")]
    public async Task InvalidCreationHasItsStableCode(
        string? code, string userName, string password, HttpStatusCode status, string error)
    {
        var setup = await SetUpAsync();

        using var response = await CreateAsync(setup, code, userName, password);

        Assert.Equal(new ErrorSnapshot(status, error), await ErrorAsync(response));
    }

    [Fact]
    public async Task UserNameAlreadyUsedIsAConflict()
    {
        var setup = await SetUpAsync();
        (await CreateAsync(setup)).Dispose();
        var vos = await data.Cards.RegisteredAsync(setup.Kira.Event, "Vos");
        var vosCode = await data.Cards.PrintCodeAsync(setup.Kira.Event, vos);

        using var response = await CreateAsync(setup, vosCode);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.signInUserNameAlreadyUsed"), await ErrorAsync(response));
    }

    [Fact]
    public async Task FailedSaveIsServiceUnavailable()
    {
        var setup = await SetUpAsync();
        factory.NextCommit.FailNextSaveOf<CharacterCredentialsCreated>(new NpgsqlException("The test made the database fail."));

        using var response = await CreateAsync(setup);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.ServiceUnavailable, "errors.signInCredentialsNotSaved"), await ErrorAsync(response));
    }

    [Fact]
    public async Task UnregisteredDeviceCannotCreateCredentials()
    {
        var setup = await SetUpAsync();

        using var response = await CreateAsync(setup with { Secret = null });

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Forbidden, "errors.deviceNotRegistered"), await ErrorAsync(response));
    }

    [Fact]
    public async Task UserNameAndPasswordSignIn()
    {
        var setup = await SetUpAsync();
        (await CreateAsync(setup)).Dispose();

        using var response = await SignInAsync(setup, new { userName = "KIRA", password = Password });

        Assert.Equal("Kira", (await ReadAsync(response)).Property("name").GetString());
    }

    [Fact]
    public async Task WrongPasswordHasItsStableCode()
    {
        var setup = await SetUpAsync();
        (await CreateAsync(setup)).Dispose();

        using var response = await SignInAsync(setup, new { userName = "kira", password = "stardust-8" });

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Unauthorized, "errors.signInPasswordNotRecognised"), await ErrorAsync(response));
    }

    [Theory]
    [InlineData(null, null, null)]
    [InlineData(null, "kira", null)]
    [InlineData(null, null, Password)]
    [InlineData("ABCD-EFGH-JKMN", "kira", Password)]
    public async Task SignInTakesEitherACodeOrAUserNameAndPassword(string? accessCode, string? userName, string? password)
    {
        var setup = await SetUpAsync();

        using var response = await SignInAsync(setup, new { accessCode, userName, password });

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.BadRequest, "errors.validation"), await ErrorAsync(response));
    }

    [Fact]
    public async Task CreatingAndSigningInShareTheLimit()
    {
        var setup = await SetUpAsync();
        factory.LimitTo("NetworkSignIn:RateLimit", 1);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        var limited = setup with { Client = client };
        (await CreateAsync(limited)).Dispose();

        using var response = await SignInAsync(limited, new { userName = "kira", password = Password });

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.TooManyRequests, "errors.tooManySignInAttempts"), await ErrorAsync(response));
    }

    [Fact]
    public async Task ResponsesHoldNoSecret()
    {
        var setup = await SetUpAsync();
        using var created = await CreateAsync(setup);
        using var character = await SendAsync(setup.Client, HttpMethod.Get, CharacterPath(setup), setup.AdministratorToken);

        var bodies = await created.Content.ReadAsStringAsync(Token) + await character.Content.ReadAsStringAsync(Token);

        Assert.DoesNotContain([Password, setup.Kira.Code, "passwordHash", SessionTokenOf(created)!],
            secret => bodies.Contains(secret, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task CharacterWithoutCredentialsOffersNoRemoval()
    {
        var setup = await SetUpAsync();

        using var response = await SendAsync(setup.Client, HttpMethod.Get, CharacterPath(setup), setup.AdministratorToken);

        Assert.DoesNotContain("remove-credentials", (await ReadAsync(response)).ActionNames());
    }

    [Fact]
    public async Task AdministratorIsOfferedTheRemoval()
    {
        var setup = await SetUpAsync();
        (await CreateAsync(setup)).Dispose();

        using var response = await SendAsync(setup.Client, HttpMethod.Get, CharacterPath(setup), setup.AdministratorToken);

        Assert.Contains("remove-credentials", (await ReadAsync(response)).ActionNames());
    }

    [Fact]
    public async Task AdministratorRemovesCredentials()
    {
        var setup = await SetUpAsync();
        (await CreateAsync(setup)).Dispose();

        (await RemoveAsync(setup, setup.AdministratorToken)).Dispose();

        Assert.Null((await factory.Services.GetRequiredService<ICharacterService>()
            .GetCharacterAsync(setup.Kira.Character.CharacterId, Token))!.SignInUserName);
    }

    [Fact]
    public async Task ReaderSeesTheUserNameWithoutActions()
    {
        var setup = await SetUpAsync(withReader: true);
        (await CreateAsync(setup)).Dispose();

        using var response = await SendAsync(setup.Client, HttpMethod.Get, CharacterPath(setup), setup.ReaderToken);
        var document = await ReadAsync(response);

        Assert.Equal(("kira", 0), (document.Property("signInUserName").GetString(), document.ActionNames().Length));
    }

    [Fact]
    public async Task ReaderCannotRemoveCredentials()
    {
        var setup = await SetUpAsync(withReader: true);
        (await CreateAsync(setup)).Dispose();

        using var response = await RemoveAsync(setup, setup.ReaderToken);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    private async Task<Setup> SetUpAsync(bool withReader = false)
    {
        var client = CreateClient(factory);
        var (administrator, reader) = withReader
            ? await AdministratorAndReaderTokensAsync(factory, client)
            : (await AdministratorTokenAsync(factory, client), null);
        var network = await data.DefaultNetworkAsync();
        var secret = await RegisterAsync(client, administrator, "Lab terminal", network);
        return new Setup(client, administrator, reader, secret, network, await data.SignedUpAsync());
    }

    private static string NetworkPath(Guid networkId) => $"{DevicePath}/networks/{networkId:D}";

    private static string CharacterPath(Setup setup) => $"/local/api/v1/characters/{setup.Kira.Character.CharacterId:D}";

    private static Task<HttpResponseMessage> CreateAsync(
        Setup setup, string? code = null, string userName = "kira", string password = Password) =>
        SendAsync(setup.Client, HttpMethod.Post, $"{NetworkPath(setup.Network)}/credentials", null, setup.Secret,
            new { accessCode = code ?? setup.Kira.Code, userName, password });

    private static Task<HttpResponseMessage> SignInAsync(Setup setup, object payload) =>
        SendAsync(setup.Client, HttpMethod.Post, $"{NetworkPath(setup.Network)}/sign-in", null, setup.Secret, payload);

    private static Task<HttpResponseMessage> RemoveAsync(Setup setup, string? token) =>
        SendAsync(setup.Client, HttpMethod.Delete, $"{CharacterPath(setup)}/credentials", token);

    private static string? SessionTokenOf(HttpResponseMessage response) =>
        response.Headers.TryGetValues("Set-Cookie", out var values)
            ? values.SingleOrDefault(value => value.StartsWith(SessionCookiePrefix, StringComparison.Ordinal))
                ?.Split(';')[0][SessionCookiePrefix.Length..]
            : null;

    private sealed record Setup(
        HttpClient Client,
        string AdministratorToken,
        string? ReaderToken,
        string? Secret,
        Guid Network,
        SignedUpCharacter Kira);
}
