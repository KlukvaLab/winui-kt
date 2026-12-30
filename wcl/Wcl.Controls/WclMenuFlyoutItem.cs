using Avalonia.Controls;

namespace Wcl.Controls;

/// <summary>Native menu entry used by the initial WCL Button.Flyout subset.</summary>
public sealed class WclMenuFlyoutItem : MenuItem
{
    public WclMenuFlyoutItem() => Classes.Add("wcl-menu-flyout-item");

    protected override Type StyleKeyOverride => typeof(MenuItem);
}
