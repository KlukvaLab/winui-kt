using Avalonia.Controls;

namespace Wcl.Controls;

/// <summary>Avalonia ItemsControl retaining the platform's item presentation template.</summary>
public sealed class WclItemsControl : ItemsControl
{
    protected override Type StyleKeyOverride => typeof(ItemsControl);
}
