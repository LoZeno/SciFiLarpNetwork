using Avalonia;
using Avalonia.Controls;

namespace SciFiLarpNetwork.Management.Views.Devices;

public partial class DeviceScreenView : UserControl
{
    public DeviceScreenView()
    {
        InitializeComponent();
        KeepHeadingsOverTheirColumns(DeviceScroller, DeviceHeadings);
        KeepHeadingsOverTheirColumns(CodeScroller, CodeHeadings);
    }

    /// <summary>
    /// The headings sit outside the list's scroll viewer, so a vertical scroll bar narrows only the rows; the headings
    /// give up the same width to keep each heading over its column.
    /// </summary>
    private static void KeepHeadingsOverTheirColumns(ScrollViewer scroller, Grid headings)
    {
        var margin = headings.Margin;
        scroller.PropertyChanged += (_, change) =>
        {
            if (change.Property == ScrollViewer.ViewportProperty || change.Property == BoundsProperty)
            {
                var scrollBarWidth = Math.Max(0, scroller.Bounds.Width - scroller.Viewport.Width);
                headings.Margin = new Thickness(margin.Left, margin.Top, margin.Right + scrollBarWidth, margin.Bottom);
            }
        };
    }
}
