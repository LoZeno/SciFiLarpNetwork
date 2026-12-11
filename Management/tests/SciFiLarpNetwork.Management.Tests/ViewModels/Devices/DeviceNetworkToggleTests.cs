using Avalonia.Media;
using SciFiLarpNetwork.Management.ViewModels.Devices;
using SciFiLarpNetwork.Management.ViewModels.Networks;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.Devices;

public sealed class DeviceNetworkToggleTests
{
    private static readonly NetworkThemeChoice Red = new("red", "Red");

    [Fact]
    public void AnUnselectedNetworkShowsItsThemeColourWithWhiteText()
    {
        var toggle = new DeviceNetworkToggle(Guid.NewGuid(), "Alpha Group", Red.Look, isSelected: false);

        Assert.Equal((Red.Look.Base, Colors.White), (toggle.Fill, toggle.TextColor));
    }

    [Fact]
    public void ASelectedNetworkShowsTheBrighterVersionOfItsThemeColourWithDarkText()
    {
        var toggle = new DeviceNetworkToggle(Guid.NewGuid(), "Alpha Group", Red.Look, isSelected: true);

        Assert.Equal((Red.Look.Light, Color.Parse("#0B0F14")), (toggle.Fill, toggle.TextColor));
    }

    [Fact]
    public void SelectingANetworkAnnouncesTheNewColours()
    {
        var toggle = new DeviceNetworkToggle(Guid.NewGuid(), "Alpha Group", Red.Look, isSelected: false);
        var changed = new List<string?>();
        toggle.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        toggle.IsSelected = true;

        Assert.Equal(
            [nameof(DeviceNetworkToggle.IsSelected), nameof(DeviceNetworkToggle.Fill), nameof(DeviceNetworkToggle.TextColor)],
            changed);
    }
}
