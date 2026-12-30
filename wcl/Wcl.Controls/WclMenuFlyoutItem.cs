using Avalonia.Controls;

namespace Wcl.Controls;

/// <summary>Native menu entry used by the initial WCL Button.Flyout subset.</summary>
public sealed class WclMenuFlyoutItem : MenuItem
{
    public WclMenuFlyoutItem() => Classes.Add("wcl-menu-flyout-item");

    protected override Type StyleKeyOverride => typeof(MenuItem);
}

/// <summary>Checkable native menu entry used by the WCL Button.Flyout subset.</summary>
public sealed class WclToggleMenuFlyoutItem : MenuItem
{
    public WclToggleMenuFlyoutItem()
    {
        Classes.Add("wcl-toggle-menu-flyout-item");
        ToggleType = MenuItemToggleType.CheckBox;
    }

    protected override Type StyleKeyOverride => typeof(MenuItem);
}

/// <summary>Native submenu entry used by the WCL Button.Flyout subset.</summary>
public sealed class WclMenuFlyoutSubItem : MenuItem
{
    public WclMenuFlyoutSubItem() => Classes.Add("wcl-menu-flyout-sub-item");

    protected override Type StyleKeyOverride => typeof(MenuItem);
}


/// <summary>Radio menu entry with native Avalonia group semantics.</summary>
public sealed class WclRadioMenuFlyoutItem : MenuItem
{
    public WclRadioMenuFlyoutItem()
    {
        Classes.Add("wcl-radio-menu-flyout-item");
        ToggleType = MenuItemToggleType.Radio;
    }

    protected override Type StyleKeyOverride => typeof(MenuItem);
}
