using Avalonia.Controls;

namespace Wcl.Controls;

/// <summary>Avalonia ScrollViewer that retains the platform's scrolling template and behavior.</summary>
public sealed class WclScrollViewer : ScrollViewer
{
    public WclScrollViewer() => Classes.Add("wcl-scroll-viewer");

    protected override Type StyleKeyOverride => typeof(ScrollViewer);
}
