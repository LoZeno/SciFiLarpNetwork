using SciFiLarpNetwork.Backend.Domain.Inboxes;

namespace SciFiLarpNetwork.Backend.Tests.Domain.Inboxes;

public sealed class InboxAddressesTests
{
    [Theory]
    [InlineData("#vex-tarn@core-republic", "vex-tarn", "core-republic")]
    [InlineData("  #Vex-Tarn@Core-Republic  ", "vex-tarn", "core-republic")]
    [InlineData("#dr.kel_ra9@rim7", "dr.kel_ra9", "rim7")]
    public void WellFormedAddressIsParsedAndNormalized(string text, string name, string code) =>
        Assert.Equal(new InboxAddress(name, code), Parse(text));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("vex-tarn@core")]
    [InlineData("#vex-tarn")]
    [InlineData("#@core")]
    [InlineData("#vex-tarn@")]
    [InlineData("##vex-tarn@core")]
    [InlineData("#vex tarn@core")]
    [InlineData("#vex-tarn @core")]
    [InlineData("#vex-tarn@co re")]
    [InlineData("#vex@tarn@core")]
    [InlineData("#vx@core")]
    [InlineData("#vex!@core")]
    [InlineData("#vex@-core")]
    [InlineData("#vex@core.net")]
    public void MalformedAddressIsRefused(string? text) => Assert.False(InboxAddresses.TryParse(text, out _));

    [Fact]
    public void AddressIsWrittenWithTheHashAndTheAt() =>
        Assert.Equal("#vex-tarn@core-republic", new InboxAddress("vex-tarn", "core-republic").ToString());

    private static InboxAddress? Parse(string text) => InboxAddresses.TryParse(text, out var address) ? address : null;
}
