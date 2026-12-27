using SciFiLarpNetwork.Backend.Api.HackingChallenges;
using SciFiLarpNetwork.Backend.Application.HackingChallenges;
using SciFiLarpNetwork.Backend.Domain.HackingPlugs;

namespace SciFiLarpNetwork.Backend.Tests.Host;

public sealed class HackingChallengeErrorsTests
{
    [Theory]
    [InlineData(ChallengeRefusal.InvalidRequestId, 400, "errors.validation")]
    [InlineData(ChallengeRefusal.RequestIdInUse, 409, "errors.requestIdInUse")]
    [InlineData(ChallengeRefusal.RequestCancelled, 409, "errors.requestCancelled")]
    [InlineData(ChallengeRefusal.HackingNotAllowed, 403, "errors.hackingNotAllowed")]
    [InlineData(ChallengeRefusal.TrackingNotAllowed, 403, "errors.characterSkillRequired")]
    [InlineData(ChallengeRefusal.TargetNotFound, 404, "errors.notFound")]
    [InlineData(ChallengeRefusal.AlreadyRunning, 409, "errors.challengeRunning")]
    [InlineData(ChallengeRefusal.Cooldown, 409, "errors.challengeCooldown")]
    [InlineData(ChallengeRefusal.PlugRefused, 409, "errors.plugExhausted")]
    [InlineData(ChallengeRefusal.TooManyStarts, 429, "errors.tooManyChallenges")]
    [InlineData(ChallengeRefusal.TargetChanged, 409, "errors.challengeTargetChanged")]
    [InlineData(ChallengeRefusal.ChallengeNotFound, 404, "errors.notFound")]
    [InlineData(ChallengeRefusal.InvalidKeys, 400, "errors.validation")]
    [InlineData(ChallengeRefusal.KeysMissing, 409, "errors.challengeKeysMissing")]
    [InlineData(ChallengeRefusal.ConcurrentChange, 409, "errors.concurrentChange")]
    public void RefusalHasItsStableCode(ChallengeRefusal refusal, int statusCode, string code)
    {
        var exception = HackingChallengeErrors.ToApiException(
            new ChallengeAnswer(refusal, PlugRefusal: PlugUseRefusal.PlugExhausted, RetryAfter: TimeSpan.FromSeconds(5)));

        Assert.Equal(new { StatusCode = statusCode, Code = code }, new { exception.StatusCode, exception.Code });
    }

    [Fact]
    public void CooldownTellsTheSecondsRoundedUp()
    {
        var exception = HackingChallengeErrors.ToApiException(
            new ChallengeAnswer(ChallengeRefusal.Cooldown, RetryAfter: TimeSpan.FromSeconds(4.2)));

        Assert.Equal(["5"], exception.MessageArguments);
    }

    [Fact]
    public void AnswerWithoutARefusalIsNotAnError() =>
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            HackingChallengeErrors.ToApiException(ChallengeAnswer.OpenedWithoutChallenge));
}
