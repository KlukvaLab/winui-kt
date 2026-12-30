using Avalonia.Controls;

namespace Wcl.Controls;

/// <summary>Native list item container used by WCL's static ListView subset.</summary>
public sealed class WclListViewItem : ListBoxItem
{
    public WclListViewItem() => Classes.Add("wcl-list-view-item");

    protected override Type StyleKeyOverride => typeof(ListBoxItem);
}
