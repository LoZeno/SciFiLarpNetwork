using SciFiLarpNetwork.Backend.Api.Media;
using SciFiLarpNetwork.Backend.Application.Media;

namespace SciFiLarpNetwork.Backend.Tests.Host;

public sealed class MediaErrorsTests
{
    [Theory]
    [InlineData(MediaOutcome.NotFound, 404, "errors.notFound")]
    [InlineData(MediaOutcome.InvalidName, 400, "errors.invalidMediaName")]
    [InlineData(MediaOutcome.InvalidOrigin, 400, "errors.invalidMediaOrigin")]
    [InlineData(MediaOutcome.InvalidFile, 400, "errors.invalidMediaFile")]
    [InlineData(MediaOutcome.TooLarge, 400, "errors.mediaTooLarge")]
    [InlineData(MediaOutcome.DimensionsTooLarge, 400, "errors.mediaDimensionsTooLarge")]
    [InlineData(MediaOutcome.InUse, 409, "errors.mediaInUse")]
    [InlineData(MediaOutcome.ConcurrentChange, 409, "errors.concurrentChange")]
    public void OutcomeHasItsStableCode(MediaOutcome outcome, int statusCode, string code)
    {
        var exception = MediaErrors.ToApiException(outcome);

        Assert.Equal(new { StatusCode = statusCode, Code = code }, new { exception.StatusCode, exception.Code });
    }

    [Fact]
    public void SuccessIsNotAnError() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => MediaErrors.ToApiException(MediaOutcome.Succeeded));

    [Fact]
    public void UnwrapReturnsTheValueOfASuccess() =>
        Assert.Equal("saved", MediaErrors.Unwrap(new MediaResult<string>(MediaOutcome.Succeeded, "saved")));

    [Fact]
    public void UnwrapThrowsTheErrorOfAFailure() =>
        Assert.Equal("errors.mediaInUse",
            Assert.Throws<SciFiLarpNetwork.Backend.Api.ApiException>(() =>
                MediaErrors.Unwrap(new MediaResult<string>(MediaOutcome.InUse, null))).Code);
}
