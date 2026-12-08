using SciFiLarpNetwork.Backend.Domain.Inboxes;

namespace SciFiLarpNetwork.Backend.Tests.Domain.Inboxes;

public sealed class InboxNamesTests
{
    [Theory]
    [InlineData("vex")]
    [InlineData("vex-tarn")]
    [InlineData("dr.kel_ra9")]
    [InlineData(" Vex-Tarn ")]
    [InlineData("abcdefghijklmnopqrstuvwxyz012345")]
    public void AcceptedNamesAreValid(string name) => Assert.True(InboxNames.IsValid(name));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("ab")]
    [InlineData("   ab   ")]
    [InlineData("abcdefghijklmnopqrstuvwxyz0123456")]
    [InlineData("vex tarn")]
    [InlineData("vex!")]
    [InlineData("zoë")]
    public void RejectedNamesAreInvalid(string? name) => Assert.False(InboxNames.IsValid(name));

    [Fact]
    public void NormalizingTrimsAndLowerCases() => Assert.Equal("vex-tarn", InboxNames.Normalize("  Vex-Tarn "));
}
