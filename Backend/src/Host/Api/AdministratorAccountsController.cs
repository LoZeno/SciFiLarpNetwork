using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SciFiLarpNetwork.Backend.Application.Administration;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api;

[ApiController]
[Route("api/v1/admin/accounts")]
[Produces(SirenMediaTypes.Json)]
public sealed class AdministratorAccountsController(
    IAdministratorAccountService accountService,
    IApplicationText text) : ControllerBase
{
    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPost]
    public async Task<ActionResult<SirenEntity<AdministratorSummary>>> Create(
        [FromBody] AdministratorAccountCreateRequest request,
        CancellationToken cancellationToken)
    {
        var result = await accountService.CreateAccountAsync(
            ActorAccountId(),
            request.UserName,
            request.Password,
            request.Role,
            cancellationToken);
        if (result.Result != AdministratorOperationResult.Succeeded || result.Account is null)
        {
            throw AdministratorErrors.ToApiException(result.Result);
        }

        return StatusCode(StatusCodes.Status201Created, CreateAccountResource(result.Account));
    }

    [Authorize(Policy = AdministratorAuthorizationPolicies.Read)]
    [HttpGet]
    public async Task<ActionResult<SirenEntity<AdministratorDirectoryProperties>>> Get(
        CancellationToken cancellationToken)
    {
        var accounts = await accountService.GetAdministratorsAsync(cancellationToken);
        return Ok(new SirenEntity<AdministratorDirectoryProperties>
        {
            Class = ["administrator-directory"],
            Properties = new AdministratorDirectoryProperties(
                text.GetLocalizedText("api.administratorAccounts"),
                text.GetLocalizedText("api.administratorAccountsDescription")),
            Entities = accounts.Select(account => new SirenSubEntity
            {
                Rel = ["item"],
                Class = ["administrator-account"],
                Href = AccountPath(account.AccountId),
                Properties = SirenJson.ToElement(account)
            }).ToArray(),
            Links = [new SirenLink { Rel = ["self"], Href = AccountsPath }],
            Actions = User.IsInRole(AdministratorRoles.Administrator)
                ?
                [
                    new SirenAction
                    {
                        Name = "create-administrator",
                        Href = AccountsPath,
                        Method = "POST",
                        Type = "application/json",
                        Title = text.GetLocalizedText("api.createAdministrator"),
                        Fields =
                        [
                            new SirenField { Name = "userName", Title = text.GetLocalizedText("management.userName") },
                            new SirenField { Name = "password", Type = "password", Title = text.GetLocalizedText("management.password") },
                            new SirenField { Name = "role", Title = text.GetLocalizedText("api.administratorRole") }
                        ]
                    }
                ]
                : null
        });
    }

    [Authorize(Policy = AdministratorAuthorizationPolicies.Read)]
    [HttpGet("{accountId:guid}")]
    public async Task<ActionResult<SirenEntity<AdministratorSummary>>> GetAccount(
        Guid accountId,
        CancellationToken cancellationToken) =>
        Ok(CreateAccountResource(await FindAccountAsync(accountId, cancellationToken)));

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPut("{accountId:guid}/role")]
    public async Task<ActionResult<SirenEntity<AdministratorSummary>>> ChangeRole(
        Guid accountId,
        [FromBody] AdministratorRoleChangeRequest request,
        CancellationToken cancellationToken)
    {
        var result = await accountService.ChangeRoleAsync(
            ActorAccountId(),
            accountId,
            request.Role,
            cancellationToken);
        if (result != AdministratorOperationResult.Succeeded)
        {
            throw AdministratorErrors.ToApiException(result);
        }

        return Ok(CreateAccountResource(await FindAccountAsync(accountId, cancellationToken)));
    }

    private string AccountsPath => ApiPath("/api/v1/admin/accounts");

    private string AccountPath(Guid accountId) => $"{AccountsPath}/{accountId:D}";

    private Guid ActorAccountId() =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var actorAccountId)
            ? actorAccountId
            : throw new ApiException(
                StatusCodes.Status401Unauthorized,
                ApiErrorCodes.Unauthorized,
                ApiErrorCodes.Unauthorized);

    private async Task<AdministratorSummary> FindAccountAsync(Guid accountId, CancellationToken cancellationToken) =>
        (await accountService.GetAdministratorsAsync(cancellationToken))
        .FirstOrDefault(account => account.AccountId == accountId)
        ?? throw new ApiException(StatusCodes.Status404NotFound, ApiErrorCodes.NotFound, ApiErrorCodes.NotFound);

    private SirenEntity<AdministratorSummary> CreateAccountResource(AdministratorSummary account)
    {
        var accountPath = AccountPath(account.AccountId);
        return new SirenEntity<AdministratorSummary>
        {
            Class = ["administrator-account"],
            Properties = account,
            Links =
            [
                new SirenLink { Rel = ["self"], Href = accountPath },
                new SirenLink { Rel = ["collection"], Href = AccountsPath }
            ],
            Actions = CanChangeRole(account)
                ?
                [
                    new SirenAction
                    {
                        Name = "change-administrator-role",
                        Href = $"{accountPath}/role",
                        Method = "PUT",
                        Type = "application/json",
                        Title = text.GetLocalizedText("api.changeAdministratorRole"),
                        Fields = [new SirenField { Name = "role", Title = text.GetLocalizedText("api.administratorRole") }]
                    }
                ]
                : null
        };
    }

    /// <remarks>
    /// The role claim is read when the request is authenticated, so in the answer to a self-demotion it still says
    /// administrator although the account is now a reader; the stored role decides for the caller's own account.
    /// </remarks>
    private bool CanChangeRole(AdministratorSummary account) =>
        User.IsInRole(AdministratorRoles.Administrator) &&
        !(account.AccountId == ActorAccountId() && account.Role != AdministratorRoles.Administrator);

    private string ApiPath(string path) => $"{Request.PathBase}{path}";
}
