using Avalonia.Controls;

namespace Wcl.Controls;

/// <summary>Avalonia ListBox retaining native list selection, keyboard and item visuals.</summary>
public sealed class WclListView : ListBox
{
    public WclListView() => Classes.Add("wcl-list-view");

    protected override Type StyleKeyOverride => typeof(ListBox);
}
