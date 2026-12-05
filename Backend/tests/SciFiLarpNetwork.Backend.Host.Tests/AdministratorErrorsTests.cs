using SciFiLarpNetwork.Backend.Api;
using SciFiLarpNetwork.Backend.Application.Administration;

namespace SciFiLarpNetwork.Backend.Tests.Host;

public sealed class AdministratorErrorsTests
{
    [Theory]
    [InlineData(AdministratorOperationResult.InvalidUserName, 400, "errors.invalidUserName")]
    [InlineData(AdministratorOperationResult.InvalidPassword, 400, "errors.invalidPassword")]
    [InlineData(AdministratorOperationResult.InvalidRole, 400, "errors.invalidRole")]
    [InlineData(AdministratorOperationResult.InvalidGrant, 400, "errors.validation")]
    [InlineData(AdministratorOperationResult.AccountNameAlreadyUsed, 409, "errors.nameAlreadyUsed")]
    [InlineData(AdministratorOperationResult.LastAdministrator, 409, "errors.lastAdministrator")]
    [InlineData(AdministratorOperationResult.ConcurrentChange, 409, "errors.concurrentChange")]
    [InlineData(AdministratorOperationResult.AlreadyInitialized, 409, "errors.conflict")]
    [InlineData(AdministratorOperationResult.AccountNotFound, 404, "errors.notFound")]
    [InlineData(AdministratorOperationResult.ActorNoLongerAuthorized, 403, "errors.forbidden")]
    public void ResultHasItsStableCode(AdministratorOperationResult result, int statusCode, string code)
    {
        var exception = AdministratorErrors.ToApiException(result);

        Assert.Equal(new { StatusCode = statusCode, Code = code }, new { exception.StatusCode, exception.Code });
    }

    [Fact]
    public void SuccessIsNotAnError() =>
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            AdministratorErrors.ToApiException(AdministratorOperationResult.Succeeded));
}
