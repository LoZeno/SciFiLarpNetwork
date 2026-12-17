using SciFiLarpNetwork.Backend.Api.NetworkSignIn;
using SciFiLarpNetwork.Backend.Application.NetworkSignIn;
using SciFiLarpNetwork.Backend.Domain.NetworkSignIn;

namespace SciFiLarpNetwork.Backend.Tests.Host;

public sealed class NetworkSignInErrorsTests
{
    [Theory]
    [InlineData(SignInCredentialsOutcome.InvalidUserName, 400, "errors.invalidSignInUserName")]
    [InlineData(SignInCredentialsOutcome.InvalidPassword, 400, "errors.invalidSignInPassword")]
    [InlineData(SignInCredentialsOutcome.AccessCodeNotRecognised, 401, "errors.signInNotRecognised")]
    [InlineData(SignInCredentialsOutcome.UserNameAlreadyUsed, 409, "errors.signInUserNameAlreadyUsed")]
    [InlineData(SignInCredentialsOutcome.ConcurrentChange, 409, "errors.concurrentChange")]
    [InlineData(SignInCredentialsOutcome.NotSaved, 503, "errors.signInCredentialsNotSaved")]
    public void OutcomeHasItsStableCode(SignInCredentialsOutcome outcome, int statusCode, string code)
    {
        var error = NetworkSignInErrors.ToApiException(outcome);

        Assert.Equal((statusCode, code), (error.StatusCode, error.Code));
    }

    [Theory]
    [InlineData(SignInRefusal.NotRecognised, 401, "errors.signInPasswordNotRecognised")]
    [InlineData(SignInRefusal.NotActive, 403, "errors.signInNotActive")]
    [InlineData(SignInRefusal.NotRegisteredToday, 403, "errors.signInNotRegisteredToday")]
    [InlineData(SignInRefusal.NetworkNotAllowed, 403, "errors.signInNetworkNotAllowed")]
    public void PasswordRefusalHasItsStableCode(SignInRefusal refusal, int statusCode, string code)
    {
        var error = NetworkSignInErrors.ToPasswordApiException(refusal);

        Assert.Equal((statusCode, code), (error.StatusCode, error.Code));
    }
}
