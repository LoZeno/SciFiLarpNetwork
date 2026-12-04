using System.Net;
using System.Text.Json;
using SciFiLarpNetwork.Common.Siren;
using SciFiLarpNetwork.Management.Api;
using SciFiLarpNetwork.Management.Tests.ViewModels.Skills;
using SciFiLarpNetwork.Management.ViewModels.AdministratorAccounts;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.AdministratorAccounts;

/// <summary>
/// An in-memory administrator account directory that answers with the same Siren shape, links and actions as the
/// backend, including the last-administrator rule.
/// </summary>
internal sealed class FakeAdministratorAccountApi : IManagementApiClient
{
    public const string AccountsHref = "/api/v1/admin/accounts";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    /// <summary>Whether the signed-in account is an administrator; readers get no actions.</summary>
    public bool IsAdministrator { get; set; } = true;

    public List<FakeAccount> Accounts { get; } = [];

    /// <summary>The signed-in account; demoting it to reader takes its actions away, as on the server.</summary>
    public FakeAccount? SignedInAccount { get; set; }

    public List<Submission> Submissions { get; } = [];

    /// <summary>One-shot failures for the next submission of the named action.</summary>
    public Dictionary<string, Exception> SubmitFailures { get; } = [];

    /// <summary>Runs before a failing submission is answered, for example to demote the signed-in account.</summary>
    public Action? OnSubmitFailure { get; set; }

    public FakeAccount AddAccount(string userName, string role, DateTimeOffset? createdAtUtc = null)
    {
        var account = new FakeAccount(Guid.NewGuid(), userName, createdAtUtc ?? new DateTimeOffset(2026, 12, 4, 10, 0, 0, TimeSpan.Zero))
        {
            Role = role
        };
        Accounts.Add(account);
        return account;
    }

    public Task<SirenEntity> GetResourceAsync(string apiBaseUrl, string href, string locale, CancellationToken cancellationToken = default)
    {
        var segments = href.Split('/', StringSplitOptions.RemoveEmptyEntries);
        return Task.FromResult(segments switch
        {
            ["api", "v1", "admin", "accounts"] => Directory(),
            ["api", "v1", "admin", "accounts", var id] => Entity(Find(id)),
            _ => throw new ManagementApiException("errors.notFound", HttpStatusCode.NotFound)
        });
    }

    public Task<SirenEntity> SubmitActionAsync(
        string apiBaseUrl,
        SirenAction action,
        JsonElement? body,
        string locale,
        CancellationToken cancellationToken = default)
    {
        Submissions.Add(new Submission(action.Name, body?.GetRawText()));
        if (SubmitFailures.Remove(action.Name, out var failure))
        {
            OnSubmitFailure?.Invoke();
            return Task.FromException<SirenEntity>(failure);
        }

        try
        {
            return Task.FromResult(Apply(action, body!.Value));
        }
        catch (ManagementApiException refusal)
        {
            return Task.FromException<SirenEntity>(refusal);
        }
    }

    public Task<byte[]> GetImageAsync(string apiBaseUrl, string href, string locale, CancellationToken cancellationToken = default) =>
        Task.FromException<byte[]>(new NotSupportedException("This fake serves no images."));

    public Task<byte[]> GetFileAsync(string apiBaseUrl, string href, string mediaType, string locale,
        CancellationToken cancellationToken = default) =>
        Task.FromException<byte[]>(new NotSupportedException("This fake serves no files."));

    public Task<byte[]> DownloadActionAsync(
        string apiBaseUrl,
        SirenAction action,
        JsonElement body,
        string mediaType,
        string locale,
        CancellationToken cancellationToken = default) =>
        Task.FromException<byte[]>(new NotSupportedException("This fake prints no files."));

    public Task<ManagementSession> SignInAsync(
        string apiBaseUrl,
        string userName,
        string password,
        string locale,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(new ManagementSession(userName, "administrator", DateTimeOffset.UtcNow.AddHours(1)));

    public Task SignOutAsync(string apiBaseUrl, string locale, CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task<ManagementSession> RenewSessionAsync(string apiBaseUrl, string locale, CancellationToken cancellationToken = default) =>
        Task.FromResult(new ManagementSession("operator", "administrator", DateTimeOffset.UtcNow.AddHours(1)));

    public Task<ApiDiscovery> DiscoverAsync(string apiBaseUrl, string locale, CancellationToken cancellationToken = default) =>
        Task.FromResult(new ApiDiscovery(
            new SirenEntity { Class = ["api"], Properties = Json(new { title = "Administration" }) },
            [
                new SirenLink
                {
                    Rel = [SirenRelations.Navigation, SirenRelations.AdministratorAccounts],
                    Href = AccountsHref,
                    Title = "Administrator accounts"
                }
            ]));

    private SirenEntity Apply(SirenAction action, JsonElement body)
    {
        switch (action.Name)
        {
            case "create-administrator":
                var userName = body.GetProperty("userName").GetString()!;
                if (Accounts.Any(account => string.Equals(account.UserName, userName, StringComparison.OrdinalIgnoreCase)))
                {
                    throw new ManagementApiException("errors.nameAlreadyUsed", HttpStatusCode.Conflict);
                }

                return Entity(AddAccount(userName, body.GetProperty("role").GetString()!));
            case "change-administrator-role":
                var target = Find(action.Href.Split('/', StringSplitOptions.RemoveEmptyEntries)[4]);
                var role = body.GetProperty("role").GetString()!;
                if (target.Role == AdministratorRoles.Administrator && role == AdministratorRoles.Reader &&
                    Accounts.Count(account => account.Role == AdministratorRoles.Administrator) == 1)
                {
                    throw new ManagementApiException("errors.lastAdministrator", HttpStatusCode.Conflict);
                }

                target.Role = role;
                if (target == SignedInAccount && role == AdministratorRoles.Reader)
                {
                    IsAdministrator = false;
                }

                return Entity(target);
            default:
                throw new ManagementApiException("errors.notFound", HttpStatusCode.NotFound);
        }
    }

    private FakeAccount Find(string id) =>
        Accounts.SingleOrDefault(account => account.Id == Guid.Parse(id))
        ?? throw new ManagementApiException("errors.notFound", HttpStatusCode.NotFound);

    private SirenEntity Directory() =>
        new()
        {
            Class = ["administrator-directory"],
            Properties = Json(new { title = "Administrator accounts", description = "Accounts" }),
            Entities = Accounts
                .OrderBy(account => account.UserName, StringComparer.OrdinalIgnoreCase)
                .Select(account => new SirenSubEntity
                {
                    Rel = ["item"],
                    Class = ["administrator-account"],
                    Href = Href(account),
                    Properties = Properties(account)
                })
                .ToArray(),
            Links = [new SirenLink { Rel = ["self"], Href = AccountsHref }],
            Actions = IsAdministrator ? [Action("create-administrator", AccountsHref, "POST")] : null
        };

    private SirenEntity Entity(FakeAccount account) =>
        new()
        {
            Class = ["administrator-account"],
            Properties = Properties(account),
            Links = [new SirenLink { Rel = ["self"], Href = Href(account) }],
            Actions = IsAdministrator ? [Action("change-administrator-role", $"{Href(account)}/role", "PUT")] : null
        };

    private static SirenAction Action(string name, string href, string method) =>
        new() { Name = name, Href = href, Method = method, Type = "application/json" };

    private static string Href(FakeAccount account) => $"{AccountsHref}/{account.Id:D}";

    private static JsonElement Properties(FakeAccount account) =>
        Json(new { accountId = account.Id, userName = account.UserName, role = account.Role, createdAtUtc = account.CreatedAtUtc });

    private static JsonElement Json(object value) => JsonSerializer.SerializeToElement(value, JsonOptions);
}

internal sealed class FakeAccount(Guid id, string userName, DateTimeOffset createdAtUtc)
{
    public Guid Id { get; } = id;

    public string UserName { get; } = userName;

    public DateTimeOffset CreatedAtUtc { get; } = createdAtUtc;

    public string Role { get; set; } = AdministratorRoles.Reader;
}
