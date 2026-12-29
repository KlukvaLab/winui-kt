using Avalonia.Controls;

namespace Wcl.Controls;

/// <summary>A WCL button with a WCL-owned control theme and template.</summary>
public sealed class WclButton : Button
{
    protected override Type StyleKeyOverride => typeof(WclButton);
}
