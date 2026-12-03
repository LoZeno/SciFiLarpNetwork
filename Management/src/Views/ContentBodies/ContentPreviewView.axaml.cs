using Avalonia.Controls;

namespace SciFiLarpNetwork.Management.Views.ContentBodies;

/// <summary>Draws a story as players will see it, from the preview blocks it lists.</summary>
public partial class ContentPreviewView : ItemsControl
{
    public ContentPreviewView()
    {
        InitializeComponent();
    }

    protected override Type StyleKeyOverride => typeof(ItemsControl);
}
