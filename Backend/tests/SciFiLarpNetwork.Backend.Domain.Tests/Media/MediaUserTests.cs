using SciFiLarpNetwork.Backend.Domain.Media;

namespace SciFiLarpNetwork.Backend.Tests.Domain.Media;

/// <summary>
/// MediaReferenced events written before WEBFORM-08 recorded a <see cref="MediaOrigin"/>. They read as a
/// <see cref="MediaUser"/> only while every origin has a user of the same name and number.
/// </summary>
public sealed class MediaUserTests
{
    [Fact]
    public void EveryOriginIsAUserWithTheSameNameAndNumber()
    {
        var origins = Enum.GetValues<MediaOrigin>().Select(origin => (origin.ToString(), (int)origin));

        var users = Enum.GetValues<MediaOrigin>()
            .Select(origin => Enum.Parse<MediaUser>(origin.ToString()))
            .Select(user => (user.ToString(), (int)user));

        Assert.Equal(origins, users);
    }
}
