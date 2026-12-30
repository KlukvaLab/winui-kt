using Avalonia.Controls;

namespace Wcl.Controls;

/// <summary>Themeable separator used inside a WCL menu flyout.</summary>
public sealed class WclMenuFlyoutSeparator : Separator
{
    public WclMenuFlyoutSeparator() => Classes.Add("wcl-menu-flyout-separator");

    protected override Type StyleKeyOverride => typeof(Separator);
}
