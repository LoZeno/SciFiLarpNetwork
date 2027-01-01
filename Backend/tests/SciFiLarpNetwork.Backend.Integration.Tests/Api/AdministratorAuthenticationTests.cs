using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using JasperFx;
using JasperFx.Events;
using Marten;
using Marten.Events;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SciFiLarpNetwork.Backend.Api;
using SciFiLarpNetwork.Backend.Application.Administration;
using SciFiLarpNetwork.Backend.Application.BreachAlerts;
using SciFiLarpNetwork.Backend.Domain.Events.AdministratorEvents;
using SciFiLarpNetwork.Backend.Infrastructure.Administration.AdministratorDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.CharacterCards;
using SciFiLarpNetwork.Backend.Tests.Integration.Api.Fixtures;
using SciFiLarpNetwork.Backend.Tests.Integration.TestDoubles;
using SciFiLarpNetwork.Backend.Tests.Integration.NetworkSignIn;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Api;

[Collection("Api database")]
public sealed class AdministratorAuthenticationTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task BootstrapCreatesFirstAdministratorAccount()
    {
        var service = factory.Services.GetRequiredService<IAdministratorProvisioningService>();
        var credential = await service.IssueBootstrapCredentialAsync(TestContext.Current.CancellationToken);

        var result = await service.BootstrapAsync(credential, "local-admin", "local-admin-password-1", TestContext.Current.CancellationToken);

        Assert.Equal(AdministratorOperationResult.Succeeded, result);
    }

    [Fact]
    public async Task BootstrapRejectsShortPassword()
    {
        var service = factory.Services.GetRequiredService<IAdministratorProvisioningService>();
        var credential = await service.IssueBootstrapCredentialAsync(TestContext.Current.CancellationToken);

        var result = await service.BootstrapAsync(credential, "local-admin", "short", TestContext.Current.CancellationToken);

        Assert.Equal(AdministratorOperationResult.InvalidGrant, result);
    }

    [Fact]
    public async Task BootstrapCredentialIsStoredAsHash()
    {
        var service = factory.Services.GetRequiredService<IAdministratorProvisioningService>();
        var credential = await service.IssueBootstrapCredentialAsync(TestContext.Current.CancellationToken);

        var grant = await factory.LoadGrantDocumentAsync();

        Assert.Equal(
            new { IsStored = true, IsPlaintext = false },
            new { IsStored = grant is not null, IsPlaintext = grant?.TokenHash == credential });
    }

    [Fact]
    public async Task ExpiredBootstrapCredentialIsRejected()
    {
        var service = factory.Services.GetRequiredService<IAdministratorProvisioningService>();
        var credential = await service.IssueBootstrapCredentialAsync(TestContext.Current.CancellationToken);

        factory.ExpireCurrentGrant();

        var result = await service.BootstrapAsync(credential, "local-admin", "local-admin-password-1", TestContext.Current.CancellationToken);

        Assert.Equal(AdministratorOperationResult.InvalidGrant, result);
    }

    [Fact]
    public async Task ConcurrentBootstrapConsumesCredentialExactlyOnce()
    {
        var service = factory.Services.GetRequiredService<IAdministratorProvisioningService>();
        var credential = await service.IssueBootstrapCredentialAsync(TestContext.Current.CancellationToken);

        var results = await Task.WhenAll(
            service.BootstrapAsync(credential, "local-admin", "local-admin-password-1", TestContext.Current.CancellationToken),
            service.BootstrapAsync(credential, "local-admin", "local-admin-password-1", TestContext.Current.CancellationToken));

        Assert.Equal(["Rejected", "Succeeded"], results.Select(Outcome).Order());
    }

    /// <summary>
    /// The losing call reports InvalidGrant when it reads the grant after the winner used it, or AlreadyInitialized
    /// when it read the grant before and the winner's account is stored by the time it checks for accounts.
    /// </summary>
    private static string Outcome(AdministratorOperationResult result) =>
        result switch
        {
            AdministratorOperationResult.Succeeded => "Succeeded",
            AdministratorOperationResult.InvalidGrant or AdministratorOperationResult.AlreadyInitialized => "Rejected",
            _ => result.ToString()
        };

    [Fact]
    public async Task SignInReturnsSessionToken()
    {
        using var client = factory.CreateClient();
        await factory.BootstrapAdministratorAsync();

        using var response = await client.PostAsync("/local/api/v1/admin/session",
            new StringContent(JsonSerializer.Serialize(new { userName = "local-admin", password = "local-admin-password-1" }),
                Encoding.UTF8, "application/json"), TestContext.Current.CancellationToken);

        Assert.Equal(
            new { Status = HttpStatusCode.OK, HasBearerToken = true },
            new
            {
                Status = response.StatusCode,
                HasBearerToken = response.Headers.TryGetValues("Authorization", out var values) &&
                                 values.Single().StartsWith("Bearer ", StringComparison.Ordinal)
            });
    }

    [Fact]
    public async Task SignInWithWrongPasswordReturnsUnauthorized()
    {
        using var client = factory.CreateClient();
        await factory.BootstrapAdministratorAsync();

        using var response = await client.PostAsync("/local/api/v1/admin/session",
            new StringContent(JsonSerializer.Serialize(new { userName = "local-admin", password = "wrong-password" }),
                Encoding.UTF8, "application/json"), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task SessionTokenIsStoredAsHash()
    {
        using var client = factory.CreateClient();
        await factory.BootstrapAdministratorAsync();

        using var response = await client.PostAsync("/local/api/v1/admin/session",
            new StringContent(JsonSerializer.Serialize(new { userName = "local-admin", password = "local-admin-password-1" }),
                Encoding.UTF8, "application/json"), TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();
        var token = AuthenticationHeaderValue.Parse(response.Headers.GetValues("Authorization").Single()).Parameter!;

        var sessions = await factory.LoadSessionDocumentsAsync();

        Assert.Equal(
            new { SessionCount = 1, IsPlaintext = false },
            new { SessionCount = sessions.Count, IsPlaintext = sessions.Any(s => s.TokenHash == token) });
    }

    [Fact]
    public async Task RecoverySucceedsWithValidCredential()
    {
        await factory.BootstrapAdministratorAsync();
        var service = factory.Services.GetRequiredService<IAdministratorProvisioningService>();
        var credential = await service.IssueRecoveryCredentialAsync(TestContext.Current.CancellationToken);

        var result = await service.RecoverAsync(credential, "local-admin", "replacement-password-1", TestContext.Current.CancellationToken);

        Assert.Equal(AdministratorOperationResult.Succeeded, result);
    }

    [Fact]
    public async Task ExpiredRecoveryCredentialIsRejected()
    {
        await factory.BootstrapAdministratorAsync();
        var service = factory.Services.GetRequiredService<IAdministratorProvisioningService>();
        var credential = await service.IssueRecoveryCredentialAsync(TestContext.Current.CancellationToken);

        factory.ExpireCurrentGrant();

        var result = await service.RecoverAsync(credential, "local-admin", "replacement-password-1", TestContext.Current.CancellationToken);

        Assert.Equal(AdministratorOperationResult.InvalidGrant, result);
    }

    [Fact]
    public async Task RecoveryRevokesExistingSessions()
    {
        using var client = factory.CreateClient();
        await factory.BootstrapAdministratorAsync();
        var token = await AdministratorAuthenticationFactory.SignInAsync(client, "local-admin-password-1");
        await factory.RecoverAdministratorAsync();

        using var response = await AdministratorAuthenticationFactory.SendAuthorizedAsync(client, HttpMethod.Get, "/local/api/v1/admin/accounts", token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task RecoveryReplacesPassword()
    {
        using var client = factory.CreateClient();
        await factory.BootstrapAdministratorAsync();
        await factory.RecoverAdministratorAsync();

        using var response = await client.PostAsync("/local/api/v1/admin/session",
            new StringContent(JsonSerializer.Serialize(new { userName = "local-admin", password = "replacement-password-1" }),
                Encoding.UTF8, "application/json"), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task RecoveryCredentialCannotBeReplayed()
    {
        await factory.BootstrapAdministratorAsync();
        var credential = await factory.RecoverAdministratorAsync();
        var service = factory.Services.GetRequiredService<IAdministratorProvisioningService>();

        var result = await service.RecoverAsync(credential, "local-admin", "another-replacement-password-1", TestContext.Current.CancellationToken);

        Assert.Equal(AdministratorOperationResult.InvalidGrant, result);
    }

    [Fact]
    public async Task LogoutRevokesSession()
    {
        using var client = factory.CreateClient();
        await factory.BootstrapAdministratorAsync();
        await factory.RecoverAdministratorAsync();
        var token = await AdministratorAuthenticationFactory.SignInAsync(client, "replacement-password-1");

        using var logout = await AdministratorAuthenticationFactory.SendAuthorizedAsync(client, HttpMethod.Delete, "/local/api/v1/admin/session", token);
        logout.EnsureSuccessStatusCode();

        using var response = await AdministratorAuthenticationFactory.SendAuthorizedAsync(client, HttpMethod.Get, "/local/api/v1/admin/accounts", token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task RenewalReturnsNewToken()
    {
        using var client = factory.CreateClient();
        await factory.BootstrapAdministratorAsync();
        var token = await AdministratorAuthenticationFactory.SignInAsync(client, "local-admin-password-1");

        using var response = await AdministratorAuthenticationFactory.SendAuthorizedAsync(client, HttpMethod.Post, "/local/api/v1/admin/session/renew", token);
        response.EnsureSuccessStatusCode();
        var newToken = AuthenticationHeaderValue.Parse(response.Headers.GetValues("Authorization").Single()).Parameter!;

        Assert.NotEqual(token, newToken);
    }

    [Fact]
    public async Task RenewalRevokesPreviousSession()
    {
        using var client = factory.CreateClient();
        await factory.BootstrapAdministratorAsync();
        var token = await AdministratorAuthenticationFactory.SignInAsync(client, "local-admin-password-1");
        await AdministratorAuthenticationFactory.RenewSessionAsync(client, token);

        using var response = await AdministratorAuthenticationFactory.SendAuthorizedAsync(client, HttpMethod.Get, "/local/api/v1/admin/accounts", token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task ReaderCanViewAccounts()
    {
        using var client = factory.CreateClient();
        await factory.CreateReaderAccountAsync(client);
        var readerToken = await AdministratorAuthenticationFactory.SignInReaderAsync(client);

        using var response = await AdministratorAuthenticationFactory.SendAuthorizedAsync(client, HttpMethod.Get, "/local/api/v1/admin/accounts", readerToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task ReaderCannotCreateAccounts()
    {
        using var client = factory.CreateClient();
        await factory.CreateReaderAccountAsync(client);
        var readerToken = await AdministratorAuthenticationFactory.SignInReaderAsync(client);

        using var response = await AdministratorAuthenticationFactory.SendAuthorizedJsonAsync(client, HttpMethod.Post, "/local/api/v1/admin/accounts", readerToken,
            new { userName = "denied-user", password = "denied-user-password", role = AdministratorRoles.Reader });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task ReaderCannotChangeRoles()
    {
        using var client = factory.CreateClient();
        var readerId = await factory.CreateReaderAccountAsync(client);
        var readerToken = await AdministratorAuthenticationFactory.SignInReaderAsync(client);

        using var response = await AdministratorAuthenticationFactory.SendAuthorizedJsonAsync(client, HttpMethod.Put,
            $"/local/api/v1/admin/accounts/{readerId:D}/role", readerToken, new { role = AdministratorRoles.Administrator });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task LastAdministratorCannotBeDemoted()
    {
        using var client = factory.CreateClient();
        await factory.BootstrapAdministratorAsync();
        var token = await AdministratorAuthenticationFactory.SignInAsync(client, "local-admin-password-1");

        var accounts = await factory.LoadAccountDocumentsAsync();
        var adminId = accounts[0].Id;

        using var response = await AdministratorAuthenticationFactory.SendAuthorizedJsonAsync(client, HttpMethod.Put,
            $"/local/api/v1/admin/accounts/{adminId:D}/role", token, new { role = AdministratorRoles.Reader });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task AnonymousRequestsAreUnauthorized()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/local/api/v1/admin/accounts", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task RemoteAuthenticationRequiresHttps()
    {
        using var client = factory.CreateClient();
        await factory.BootstrapAdministratorAsync();
        var token = await AdministratorAuthenticationFactory.SignInAsync(client, "local-admin-password-1");

        using var request = new HttpRequestMessage(HttpMethod.Get, "http://localhost/local/api/v1/admin/accounts");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.Add("X-Test-Remote", "true");

        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task PasswordIsStoredAsVerifiableHash()
    {
        await factory.BootstrapAdministratorAsync();

        var accounts = await factory.LoadAccountDocumentsAsync();

        Assert.Equal(
            new { AccountCount = 1, ContainsPlaintextPassword = false },
            new
            {
                AccountCount = accounts.Count,
                ContainsPlaintextPassword = accounts.Any(a => a.PasswordHash.Contains("local-admin-password-1", StringComparison.Ordinal))
            });
    }

    [Fact]
    public async Task AuditEventRecordsActor()
    {
        using var client = factory.CreateClient();
        var (token, readerId) = await factory.PrepareReaderWithTokenAsync(client);

        var adminAccounts = await factory.LoadAccountDocumentsAsync();
        var adminId = adminAccounts.FirstOrDefault(a => a.Role == AdministratorRoles.Administrator)?.Id
            ?? throw new InvalidOperationException("No admin account found");

        using var response = await AdministratorAuthenticationFactory.SendAuthorizedJsonAsync(client, HttpMethod.Put,
            $"/local/api/v1/admin/accounts/{readerId:D}/role", token, new { role = AdministratorRoles.Administrator });
        response.EnsureSuccessStatusCode();

        var audits = await factory.LoadAuditDocumentsAsync();
        var roleChangeAudit = audits.FirstOrDefault(a => a.TargetAccountId == readerId && a.EventType == "AdministratorRoleChanged");

        Assert.Equal(adminId, roleChangeAudit?.ActorAccountId);
    }

    [Fact]
    public async Task RoleChangeEventIsAttributedToAuthenticatedAdministrator()
    {
        using var client = factory.CreateClient();
        var (token, readerId) = await factory.PrepareReaderWithTokenAsync(client);
        var adminAccounts = await factory.LoadAccountDocumentsAsync();
        var adminId = adminAccounts.Single(a => a.Role == AdministratorRoles.Administrator).Id;

        using var response = await AdministratorAuthenticationFactory.SendAuthorizedJsonAsync(client, HttpMethod.Put,
            $"/local/api/v1/admin/accounts/{readerId:D}/role", token, new { role = AdministratorRoles.Administrator });
        response.EnsureSuccessStatusCode();

        var readerEvents = await factory.LoadStreamEventsAsync(readerId);

        Assert.Equal(adminId.ToString("D"), readerEvents[^1].UserName);
    }

    [Fact]
    public async Task StoreRejectsSecondAccountWithSameNormalizedUserName()
    {
        await factory.BootstrapAdministratorAsync();
        var existing = (await factory.LoadAccountDocumentsAsync()).Single();

        var exception = await Record.ExceptionAsync(() => factory.AppendAccountCreatedAsync(existing.NormalizedUserName));

        Assert.IsType<DocumentAlreadyExistsException>(exception);
    }

    [Fact]
    public async Task CurrentSessionReturnsSignedInAccountName()
    {
        using var client = factory.CreateClient();
        await factory.BootstrapAdministratorAsync();
        var token = await AdministratorAuthenticationFactory.SignInAsync(client, "local-admin-password-1");

        using var response = await AdministratorAuthenticationFactory.SendAuthorizedAsync(client, HttpMethod.Get, "/local/api/v1/admin/session", token);

        Assert.Equal(
            new { Status = HttpStatusCode.OK, UserName = "local-admin" },
            new { Status = response.StatusCode, UserName = await ReadPropertyAsync(response, "userName") });
    }

    [Fact]
    public async Task RemoteSignInWithoutHttpsIsForbidden()
    {
        using var client = factory.CreateClient();
        await factory.BootstrapAdministratorAsync();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/local/api/v1/admin/session")
        {
            Content = new StringContent(JsonSerializer.Serialize(new { userName = "local-admin", password = "local-admin-password-1" }),
                Encoding.UTF8, "application/json")
        };
        request.Headers.Add("X-Test-Remote", "true");

        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task SignInWithUnknownAccountReturnsUnauthorized()
    {
        using var client = factory.CreateClient();
        await factory.BootstrapAdministratorAsync();

        using var response = await client.PostAsync("/local/api/v1/admin/session",
            new StringContent(JsonSerializer.Serialize(new { userName = "unknown-admin", password = "local-admin-password-1" }),
                Encoding.UTF8, "application/json"), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task SignInWithLegacyPasswordHashUpgradesTheStoredHash()
    {
        using var client = factory.CreateClient();
        var legacyHash = new PasswordHasher<object>(Options.Create(new PasswordHasherOptions
        {
            CompatibilityMode = PasswordHasherCompatibilityMode.IdentityV2 // NOSONAR S5344: builds a legacy hash on purpose to prove sign-in upgrades it
        })).HashPassword(new object(), "legacy-password-123");
        await factory.AppendAccountCreatedAsync("LEGACY-ADMIN", "legacy-admin", legacyHash, AdministratorRoles.Administrator);

        await AdministratorAuthenticationFactory.SignInAsync(client, "legacy-admin", "legacy-password-123");

        var account = (await factory.LoadAccountDocumentsAsync()).Single();
        Assert.NotEqual(legacyHash, account.PasswordHash);
    }

    [Fact]
    public async Task ExpiredSessionIsRevokedWhenItIsPresented()
    {
        using var client = factory.CreateClient();
        await factory.BootstrapAdministratorAsync();
        var token = await AdministratorAuthenticationFactory.SignInAsync(client, "local-admin-password-1");
        factory.Clock.Advance(TimeSpan.FromHours(9));

        using var response = await AdministratorAuthenticationFactory.SendAuthorizedAsync(client, HttpMethod.Get, "/local/api/v1/admin/accounts", token);

        Assert.Empty(await factory.LoadSessionDocumentsAsync());
    }

    [Fact]
    public async Task CreatingAccountWithUsedNameReturnsConflict()
    {
        using var client = factory.CreateClient();
        var (token, _) = await factory.PrepareReaderWithTokenAsync(client);

        using var response = await AdministratorAuthenticationFactory.SendAuthorizedJsonAsync(client, HttpMethod.Post, "/local/api/v1/admin/accounts", token,
            new { userName = "Auditor", password = "another-reader-password-1", role = AdministratorRoles.Reader });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task CreatingAccountWithInvalidNameReturnsBadRequest()
    {
        using var client = factory.CreateClient();
        await factory.BootstrapAdministratorAsync();
        var token = await AdministratorAuthenticationFactory.SignInAsync(client, "local-admin-password-1");

        using var response = await AdministratorAuthenticationFactory.SendAuthorizedJsonAsync(client, HttpMethod.Post, "/local/api/v1/admin/accounts", token,
            new { userName = "-invalid", password = "valid-length-password", role = AdministratorRoles.Reader });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task AccountCanBeReadById()
    {
        using var client = factory.CreateClient();
        var (token, readerId) = await factory.PrepareReaderWithTokenAsync(client);

        using var response = await AdministratorAuthenticationFactory.SendAuthorizedAsync(client, HttpMethod.Get, $"/local/api/v1/admin/accounts/{readerId:D}", token);

        Assert.Equal(
            new { Status = HttpStatusCode.OK, UserName = "auditor" },
            new { Status = response.StatusCode, UserName = await ReadPropertyAsync(response, "userName") });
    }

    [Fact]
    public async Task ChangingRoleOfUnknownAccountReturnsNotFound()
    {
        using var client = factory.CreateClient();
        await factory.BootstrapAdministratorAsync();
        var token = await AdministratorAuthenticationFactory.SignInAsync(client, "local-admin-password-1");

        using var response = await AdministratorAuthenticationFactory.SendAuthorizedJsonAsync(client, HttpMethod.Put,
            $"/local/api/v1/admin/accounts/{Guid.NewGuid():D}/role", token, new { role = AdministratorRoles.Reader });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task ChangingRoleToTheCurrentRoleSucceeds()
    {
        using var client = factory.CreateClient();
        var (token, readerId) = await factory.PrepareReaderWithTokenAsync(client);

        using var response = await AdministratorAuthenticationFactory.SendAuthorizedJsonAsync(client, HttpMethod.Put,
            $"/local/api/v1/admin/accounts/{readerId:D}/role", token, new { role = AdministratorRoles.Reader });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task VersionRootAdvertisesAccountsNavigationToAdministrators()
    {
        using var client = factory.CreateClient();
        await factory.BootstrapAdministratorAsync();
        var token = await AdministratorAuthenticationFactory.SignInAsync(client, "local-admin-password-1");

        using var response = await AdministratorAuthenticationFactory.SendAuthorizedAsync(client, HttpMethod.Get, "/local/api/v1", token);

        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Contains("/local/api/v1/admin/accounts", body.RootElement.GetProperty("links").EnumerateArray()
            .Select(link => link.GetProperty("href").GetString()));
    }

    [Fact]
    public async Task BootstrapIsRejectedWhenAnAccountAlreadyExists()
    {
        var service = factory.Services.GetRequiredService<IAdministratorProvisioningService>();
        var credential = await service.IssueBootstrapCredentialAsync(TestContext.Current.CancellationToken);
        await factory.AppendAccountCreatedAsync("EXISTING-ADMIN", "existing-admin", "not-a-real-hash", AdministratorRoles.Administrator);

        var result = await service.BootstrapAsync(credential, "local-admin", "local-admin-password-1", TestContext.Current.CancellationToken);

        Assert.Equal(AdministratorOperationResult.AlreadyInitialized, result);
    }

    [Fact]
    public async Task BootstrapRejectsNonHexadecimalCredential()
    {
        var service = factory.Services.GetRequiredService<IAdministratorProvisioningService>();
        await service.IssueBootstrapCredentialAsync(TestContext.Current.CancellationToken);

        var result = await service.BootstrapAsync("not-a-hex-credential", "local-admin", "local-admin-password-1", TestContext.Current.CancellationToken);

        Assert.Equal(AdministratorOperationResult.InvalidGrant, result);
    }

    [Fact]
    public async Task BootstrapRejectsBlankUserName()
    {
        var service = factory.Services.GetRequiredService<IAdministratorProvisioningService>();
        var credential = await service.IssueBootstrapCredentialAsync(TestContext.Current.CancellationToken);

        var result = await service.BootstrapAsync(credential, "   ", "local-admin-password-1", TestContext.Current.CancellationToken);

        Assert.Equal(AdministratorOperationResult.InvalidGrant, result);
    }

    [Fact]
    public async Task RecoveryRejectsShortPassword()
    {
        await factory.BootstrapAdministratorAsync();
        var service = factory.Services.GetRequiredService<IAdministratorProvisioningService>();
        var credential = await service.IssueRecoveryCredentialAsync(TestContext.Current.CancellationToken);

        var result = await service.RecoverAsync(credential, "local-admin", "short", TestContext.Current.CancellationToken);

        Assert.Equal(AdministratorOperationResult.InvalidGrant, result);
    }

    [Fact]
    public async Task RecoveryOfUnknownAccountReturnsAccountNotFound()
    {
        await factory.BootstrapAdministratorAsync();
        var service = factory.Services.GetRequiredService<IAdministratorProvisioningService>();
        var credential = await service.IssueRecoveryCredentialAsync(TestContext.Current.CancellationToken);

        var result = await service.RecoverAsync(credential, "unknown-admin", "replacement-password-1", TestContext.Current.CancellationToken);

        Assert.Equal(AdministratorOperationResult.AccountNotFound, result);
    }

    [Fact]
    public async Task RecoveryCredentialCannotBeIssuedWithoutAccounts()
    {
        var service = factory.Services.GetRequiredService<IAdministratorProvisioningService>();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.IssueRecoveryCredentialAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ReaderCannotCreateAccountsThroughTheService()
    {
        using var client = factory.CreateClient();
        var readerId = await factory.CreateReaderAccountAsync(client);
        var service = factory.Services.GetRequiredService<IAdministratorAccountService>();

        var result = await service.CreateAccountAsync(readerId, "new-reader", "new-reader-password-1", AdministratorRoles.Reader, TestContext.Current.CancellationToken);

        Assert.Equal(AdministratorOperationResult.ActorNoLongerAuthorized, result.Result);
    }

    [Fact]
    public async Task ReaderCannotChangeRolesThroughTheService()
    {
        using var client = factory.CreateClient();
        var readerId = await factory.CreateReaderAccountAsync(client);
        var service = factory.Services.GetRequiredService<IAdministratorAccountService>();

        var result = await service.ChangeRoleAsync(readerId, readerId, AdministratorRoles.Administrator, TestContext.Current.CancellationToken);

        Assert.Equal(AdministratorOperationResult.ActorNoLongerAuthorized, result);
    }

    [Fact]
    public async Task ChangingToAnUnknownRoleIsRejected()
    {
        await factory.BootstrapAdministratorAsync();
        var adminId = (await factory.LoadAccountDocumentsAsync()).Single().Id;
        var service = factory.Services.GetRequiredService<IAdministratorAccountService>();

        var result = await service.ChangeRoleAsync(adminId, adminId, "superuser", TestContext.Current.CancellationToken);

        Assert.Equal(AdministratorOperationResult.InvalidRole, result);
    }

    private static async Task<string> ReadPropertyAsync(HttpResponseMessage response, string name)
    {
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        return body.RootElement.GetProperty("properties").GetProperty(name).GetString() ?? string.Empty;
    }
}

public sealed class AdministratorAuthenticationFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly TestDatabase database = TestDatabase.Next();

    public CapturingLoggerProvider LogMessages { get; } = new();

    public async ValueTask InitializeAsync()
    {
        await database.CreateOrEmptyAsync();
        await database.ResetAsync(Services);
    }

    // Every host that takes a TestDatabase empties it in InitializeAsync, so nothing is cleaned here. Cleaning here
    // raced the still-running async daemon and deadlocked (40P01).
    public new async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        if (Directory.Exists(MediaRootPath))
        {
            Directory.Delete(MediaRootPath, recursive: true);
        }
    }

    /// <summary>The media folder of this test host, separate from any real deployment's folder.</summary>
    public string MediaRootPath { get; } = Path.Combine(Path.GetTempPath(), "scifilarnetwork-tests", $"media-{Guid.NewGuid():N}");

    /// <summary>
    /// Runs <paramref name="act"/> while a file stands where the media folder should be, so <paramref name="subfolder"/>
    /// cannot be created. Returns the error creating that subfolder raises on this operating system, and the error
    /// <paramref name="act"/> threw, each as its type and message.
    /// </summary>
    public async Task<(string Expected, string? Actual)> WithUnusableMediaFolderAsync(string subfolder, Func<Task> act)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(MediaRootPath)!);
        await File.WriteAllBytesAsync(MediaRootPath, []);
        try
        {
            var expected = Record.Exception(() => Directory.CreateDirectory(Path.Combine(MediaRootPath, subfolder)));
            var actual = await Record.ExceptionAsync(act);
            return (Describe(expected!), actual is null ? null : Describe(actual));
        }
        finally
        {
            File.Delete(MediaRootPath);
        }

        static string Describe(Exception exception) => $"{exception.GetType().Name}: {exception.Message}";
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("PathBase", "/local");
        database.Configure(builder);
        builder.UseSetting("Media:RootPath", MediaRootPath);
        // A test may sign in and register devices more often than the production limits allow.
        foreach (var section in RateLimitSections)
        {
            builder.UseSetting($"{section}:PermitLimit", UnlimitedAttempts.ToString(CultureInfo.InvariantCulture));
        }

        builder.ConfigureLogging(logging =>
        {
            logging.ClearProviders();
            logging.AddProvider(LogMessages);
        });
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<IStartupFilter>(new LoopbackAddressStartupFilter(this));
            services.AddSingleton<TimeProvider>(Clock);
            services.ConfigureMarten(options =>
            {
                options.Listeners.Add(NextCommit);
                options.Logger(NextRead);
            });
            services.AddControllers().PartManager.ApplicationParts.Add(new AssemblyPart(typeof(AdministratorAuthenticationFactory).Assembly));
            services.AddSingleton(SampleCharacterFeatures.OpenToEveryone);
            services.AddSingleton(SampleCharacterFeatures.NeedsASkill);
            DeviceLookups.Decorate(services);
            PasswordChecks.Decorate(services);

            // Nearly every test signs an administrator in, and a hash at full strength takes 50 ms.
            services.Configure<PasswordHasherOptions>(options => options.IterationCount = 1); // NOSONAR S5344: only test passwords
            AccessCardRenderer.Decorate(services);
            PlugCardRenderer.Decorate(services);
            HackingTargets.Register(services);
            StolenSources.Register(services);
            services.AddSingleton<IAlertDice>(AlertDice);
        });
    }

    public Fixtures.NextCommitHook NextCommit { get; } = new();

    public Fixtures.NextReadHook NextRead { get; } = new();

    public AdjustableTimeProvider Clock { get; } = new();

    public CountingDeviceAccess DeviceLookups { get; } = new();

    public CountingPasswordHasher PasswordChecks { get; } = new();

    public RecordingAccessCardRenderer AccessCardRenderer { get; } = new();

    public RecordingPlugCardRenderer PlugCardRenderer { get; } = new();

    public ChallengeTargets HackingTargets { get; } = new();

    public StolenSources StolenSources { get; } = new();

    public FixedAlertDice AlertDice { get; } = new();

    private const int UnlimitedAttempts = 1_000_000;

    private static readonly string[] RateLimitSections =
        ["AdministratorSignIn:RateLimit", "DeviceRegistration:RateLimit", "NetworkSignIn:RateLimit", "HackingChallenge:RateLimit"];

    private string? configuredTypstPath;

    /// <summary>
    /// Allows <paramref name="permitLimit"/> attempts per window under a <c>RateLimit</c> section, such as
    /// <c>AdministratorSignIn:RateLimit</c>, until the next test. Production reads the limit once at start-up; the test
    /// adjusts that same object, as it would an options value.
    /// </summary>
    /// <remarks>
    /// The limiter keeps each partition's limit from its first request, so later requests come from new client
    /// addresses, whose partitions take the new limit. A network sign-in partition keyed by a device cookie the test
    /// already used keeps its old limit: limit before signing in with that device.
    /// </remarks>
    public void LimitTo(string section, int permitLimit)
    {
        RateLimit(section).PermitLimit = permitLimit;
        UseNextClientAddresses();
    }

    /// <summary>Points card printing at a Typst that does not exist, until the next test.</summary>
    public void UseMissingTypst()
    {
        var options = CardPrinting;
        configuredTypstPath ??= options.TypstPath ?? string.Empty;
        options.TypstPath = Path.Combine(Path.GetTempPath(), $"missing-{Guid.NewGuid():N}", "typst");
    }

    private CardPrintingOptions CardPrinting => Services.GetRequiredService<IOptions<CardPrintingOptions>>().Value;

    private RateLimitOptions RateLimit(string section) => Services.GetRequiredService<RateLimits>().For(section);

    private void RestoreSettings()
    {
        foreach (var section in RateLimitSections)
        {
            RateLimit(section).PermitLimit = UnlimitedAttempts;
        }

        if (configuredTypstPath is not null)
        {
            CardPrinting.TypstPath = configuredTypstPath.Length == 0 ? null : configuredTypstPath;
        }
    }

    /// <summary>
    /// The loopback address requests come from in this test. Each test gets its own, so a rate limit one test fills
    /// never refuses the next.
    /// </summary>
    public IPAddress ClientAddress { get; private set; } = IPAddress.Loopback;

    /// <summary>The non-loopback address requests marked <c>X-Test-Remote</c> come from in this test.</summary>
    public IPAddress RemoteAddress { get; private set; } = IPAddress.Parse("192.0.2.1");

    private int addressNumber;

    public async Task ResetAsync()
    {
        Clock.Reset();
        NextCommit.Disarm();
        NextRead.Disarm();
        LogMessages.Messages.Clear();
        HackingTargets.Clear();
        StolenSources.Clear();
        AlertDice.Reset();
        RestoreSettings();
        UseNextClientAddresses();
        // Async projections are running, so the daemon must restart along with the data reset.
        await database.ResetAsync(Services);
        if (Directory.Exists(MediaRootPath))
        {
            Directory.Delete(MediaRootPath, recursive: true);
        }
    }

    public Task RebuildProjectionAsync<TProjection>(CancellationToken cancellationToken) =>
        database.RebuildAsync<TProjection>(Services, cancellationToken);

    private void UseNextClientAddresses()
    {
        var number = Interlocked.Increment(ref addressNumber);
        byte[] host = [(byte)(number >> 16), (byte)(number >> 8), (byte)number];
        ClientAddress = new IPAddress([127, .. host]);
        RemoteAddress = new IPAddress([10, .. host]);
    }

    // Only the grant and audit documents come from async projections; every other document is inline.
    private async Task WaitForAsyncProjectionsAsync()
    {
        var store = Services.GetRequiredService<IDocumentStore>();
        await store.WaitForNonStaleProjectionDataAsync(TimeSpan.FromSeconds(30));
    }

    public async Task<IReadOnlyList<AdministratorAccountDocument>> LoadAccountDocumentsAsync()
    {
        await using var session = Services.GetRequiredService<IDocumentStore>().QuerySession();
        return await session.Query<AdministratorAccountDocument>().ToListAsync();
    }

    public async Task<IReadOnlyList<AdministratorSessionDocument>> LoadSessionDocumentsAsync()
    {
        await using var session = Services.GetRequiredService<IDocumentStore>().QuerySession();
        return await session.Query<AdministratorSessionDocument>().ToListAsync();
    }

    public async Task<AdministratorGrantDocument?> LoadGrantDocumentAsync()
    {
        await WaitForAsyncProjectionsAsync();
        await using var session = Services.GetRequiredService<IDocumentStore>().QuerySession();
        return await session.Query<AdministratorGrantDocument>().FirstOrDefaultAsync();
    }

    public async Task<IReadOnlyList<AdministratorAuditDocument>> LoadAuditDocumentsAsync()
    {
        await WaitForAsyncProjectionsAsync();
        await using var session = Services.GetRequiredService<IDocumentStore>().QuerySession();
        return await session.Query<AdministratorAuditDocument>().ToListAsync();
    }

    public async Task<IReadOnlyList<IEvent>> LoadStreamEventsAsync(Guid streamId)
    {
        await using var session = Services.GetRequiredService<IDocumentStore>().QuerySession();
        return await session.Events.FetchStreamAsync(streamId);
    }

    public Task AppendAccountCreatedAsync(string normalizedUserName) =>
        AppendAccountCreatedAsync(normalizedUserName, normalizedUserName, "not-a-real-hash", AdministratorRoles.Reader);

    public async Task AppendAccountCreatedAsync(string normalizedUserName, string userName, string passwordHash, string role)
    {
        var accountId = Guid.NewGuid();
        await using var session = Services.GetRequiredService<IDocumentStore>().LightweightSession();
        session.Events.StartStream<AdministratorAccountDocument>(
            accountId,
            new AccountCreated(accountId, userName, normalizedUserName, passwordHash, role, DateTimeOffset.UtcNow));
        await session.SaveChangesAsync();
    }

    // Events are immutable history, so expiry is simulated by moving the application clock
    // past the 15-minute credential lifetime instead of rewriting stored events.
    public void ExpireCurrentGrant() => Clock.Advance(TimeSpan.FromMinutes(16));

    public async Task BootstrapAdministratorAsync()
    {
        var service = Services.GetRequiredService<IAdministratorProvisioningService>();
        var credential = await service.IssueBootstrapCredentialAsync(TestContext.Current.CancellationToken);
        var result = await service.BootstrapAsync(credential, "local-admin", "local-admin-password-1", TestContext.Current.CancellationToken);
        if (result != AdministratorOperationResult.Succeeded)
        {
            throw new InvalidOperationException($"Failed to bootstrap administrator: {result}");
        }
    }

    public async Task<string> RecoverAdministratorAsync()
    {
        var service = Services.GetRequiredService<IAdministratorProvisioningService>();
        var credential = await service.IssueRecoveryCredentialAsync(TestContext.Current.CancellationToken);
        var result = await service.RecoverAsync(credential, "local-admin", "replacement-password-1", TestContext.Current.CancellationToken);
        if (result != AdministratorOperationResult.Succeeded)
        {
            throw new InvalidOperationException($"Failed to recover administrator: {result}");
        }
        return credential;
    }

    public static Task<string> SignInAsync(HttpClient client, string password) =>
        SignInAsync(client, "local-admin", password);

    public static async Task<string> SignInAsync(HttpClient client, string userName, string password)
    {
        using var response = await client.PostAsync("/local/api/v1/admin/session",
            new StringContent(JsonSerializer.Serialize(new { userName, password }),
                Encoding.UTF8, "application/json"), TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();
        return AuthenticationHeaderValue.Parse(response.Headers.GetValues("Authorization").Single()).Parameter!;
    }

    public static async Task<string> RenewSessionAsync(HttpClient client, string token)
    {
        using var response = await SendAuthorizedAsync(client, HttpMethod.Post, "/local/api/v1/admin/session/renew", token);
        response.EnsureSuccessStatusCode();
        return AuthenticationHeaderValue.Parse(response.Headers.GetValues("Authorization").Single()).Parameter!;
    }

    public async Task<Guid> CreateReaderAccountAsync(HttpClient client)
    {
        await BootstrapAdministratorAsync();
        return await CreateReaderAccountAsync(client, await SignInAsync(client, "local-admin-password-1"));
    }

    public async Task<(string Token, Guid ReaderId)> PrepareReaderWithTokenAsync(HttpClient client)
    {
        await BootstrapAdministratorAsync();
        var token = await SignInAsync(client, "local-admin-password-1");
        var readerId = await CreateReaderAccountAsync(client, token);
        return (token, readerId);
    }

    /// <param name="token">The session of an administrator who already exists.</param>
    public static async Task<Guid> CreateReaderAccountAsync(HttpClient client, string token)
    {
        using var response = await SendAuthorizedJsonAsync(client, HttpMethod.Post, "/local/api/v1/admin/accounts", token,
            new { userName = "auditor", password = "reader-account-password-1", role = AdministratorRoles.Reader });
        response.EnsureSuccessStatusCode();
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        return body.RootElement.GetProperty("properties").GetProperty("accountId").GetGuid();
    }

    public static async Task<string> SignInReaderAsync(HttpClient client)
    {
        using var response = await client.PostAsync("/local/api/v1/admin/session",
            new StringContent(JsonSerializer.Serialize(new { userName = "auditor", password = "reader-account-password-1" }),
                Encoding.UTF8, "application/json"), TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();
        return AuthenticationHeaderValue.Parse(response.Headers.GetValues("Authorization").Single()).Parameter!;
    }

    public static async Task<HttpResponseMessage> SendAuthorizedJsonAsync(
        HttpClient client, HttpMethod method, string path, string token, object payload)
    {
        using var request = new HttpRequestMessage(method, path)
        {
            Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json")
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.Accept.ParseAdd("application/vnd.siren+json");
        return await client.SendAsync(request);
    }

    public static async Task<HttpResponseMessage> SendAuthorizedAsync(
        HttpClient client, HttpMethod method, string path, string token, string? language = null)
    {
        using var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.Accept.ParseAdd("application/vnd.siren+json");
        if (language is not null)
        {
            request.Headers.AcceptLanguage.ParseAdd(language);
        }

        return await client.SendAsync(request);
    }
}

internal sealed class LoopbackAddressStartupFilter(AdministratorAuthenticationFactory factory) : IStartupFilter
{
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => application =>
    {
        application.Use(async (context, nextRequest) =>
        {
            context.Connection.RemoteIpAddress = context.Request.Headers.ContainsKey("X-Test-Remote")
                ? factory.RemoteAddress
                : factory.ClientAddress;
            await nextRequest();
        });
        next(application);
    };
}
