using Avalonia.Controls;

namespace Wcl.Controls;

/// <summary>Avalonia ListBox retaining native list selection, keyboard and item visuals.</summary>
public sealed class WclListView : ListBox
{
    protected override Type StyleKeyOverride => typeof(ListBox);
}
